using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Foundation;
using Windows.Storage.Streams;

sealed class GarminReader
{
    static readonly Guid Service = new Guid("0000180d-0000-1000-8000-00805f9b34fb");
    static readonly Guid Measurement = new Guid("00002a37-0000-1000-8000-00805f9b34fb");
    static readonly SemaphoreSlim Radio = new SemaphoreSlim(1);
    readonly Session state;
    readonly int owner;

    public GarminReader(Session state, int owner)
    {
        this.state = state;
        this.owner = owner;
    }

    public async Task RunAsync(CancellationToken token)
    {
        await Radio.WaitAsync(token);
        try
        {
            while (true)
            {
                state.SetStatus(owner, state.Read().min.HasValue ? "reconnecting" : "searching");
                var candidates = await ScanAsync(token);
                foreach (var candidate in candidates)
                {
                    state.SetStatus(owner, "connecting");
                    for (var attempt = 0; attempt < 2; attempt++)
                    {
                        token.ThrowIfCancellationRequested();
                        try
                        {
                            await CaptureAsync(candidate, token);
                        }
                        catch (OperationCanceledException)
                        {
                            token.ThrowIfCancellationRequested();
                        }
                        catch (Exception error)
                        {
                            Debug.WriteLine(error);
                        }

                        state.SetStatus(owner, "reconnecting");
                        await Task.Delay(750, token);
                    }
                }
                await Task.Delay(850, token);
            }
        }
        finally { Radio.Release(); }
    }

    async Task<Sensor[]> ScanAsync(CancellationToken token)
    {
        var seen = new ConcurrentDictionary<string, Sensor>();
        var haveGarmin = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = new TaskCompletionSource<BluetoothError>(TaskCreationOptions.RunContinuationsAsynchronously);
        var watcher = new BluetoothLEAdvertisementWatcher { ScanningMode = BluetoothLEScanningMode.Active };
        watcher.Received += (_, packet) =>
        {
            var key = packet.BluetoothAddress.ToString("X12") + "/" + packet.BluetoothAddressType;
            var advertisement = packet.Advertisement;
            var sensor = new Sensor(packet.BluetoothAddress, packet.BluetoothAddressType,
                advertisement.LocalName, packet.IsConnectable,
                advertisement.ServiceUuids.Contains(Service), packet.RawSignalStrengthInDBm);
            var combined = seen.AddOrUpdate(key, sensor, (address, previous) => previous.Merge(sensor));
            if (combined.Eligible && combined.HasHeartRate && IsGarmin(combined.Name))
                haveGarmin.TrySetResult(true);
        };
        watcher.Stopped += (_, args) => stopped.TrySetResult(args.Error);
        watcher.Start();
        try
        {
            var delay = Task.Delay(10000, token);
            var finished = await Task.WhenAny(delay, haveGarmin.Task, stopped.Task);
            token.ThrowIfCancellationRequested();
            if (finished == stopped.Task && await stopped.Task != BluetoothError.Success)
            {
                state.SetStatus(owner, "unavailable");
                await Task.Delay(4000, token);
            }
        }
        finally
        {
            if (watcher.Status == BluetoothLEAdvertisementWatcherStatus.Started)
                watcher.Stop();
        }
        await Task.WhenAny(stopped.Task, Task.Delay(700, token));
        token.ThrowIfCancellationRequested();
        return seen.Values.Where(sensor => sensor.Eligible)
            .OrderByDescending(sensor => IsGarmin(sensor.Name) && sensor.HasHeartRate)
            .ThenByDescending(sensor => sensor.HasHeartRate)
            .ThenByDescending(sensor => sensor.Signal).ToArray();
    }

    async Task CaptureAsync(Sensor sensor, CancellationToken lifetime)
    {
        using (var setup = CancellationTokenSource.CreateLinkedTokenSource(lifetime))
        {
            setup.CancelAfter(22000);
            using (var device = await AwaitAsync(
                BluetoothLEDevice.FromBluetoothAddressAsync(sensor.Address, sensor.Type), setup.Token))
            {
                if (device == null)
                    return;

                using (var session = await AwaitAsync(GattSession.FromDeviceIdAsync(device.BluetoothDeviceId), setup.Token))
                {
                    if (session != null && session.CanMaintainConnection)
                        session.MaintainConnection = true;

                    var services = await AwaitAsync(device.GetGattServicesAsync(BluetoothCacheMode.Uncached), setup.Token);
                    if (services.Status != GattCommunicationStatus.Success)
                        return;

                    try
                    {
                        var heartRate = services.Services.FirstOrDefault(service => service.Uuid == Service);
                        if (heartRate != null)
                            await CaptureNotificationsAsync(heartRate, String.IsNullOrWhiteSpace(sensor.Name) ? "Garmin BLE" : sensor.Name, setup.Token, lifetime);
                    }
                    finally
                    {
                        foreach (var service in services.Services)
                            service.Dispose();
                    }
                }
            }
        }
    }

    async Task CaptureNotificationsAsync(GattDeviceService service, string deviceName, CancellationToken setup, CancellationToken lifetime)
    {
        var result = await AwaitAsync(service.GetCharacteristicsForUuidAsync(Measurement, BluetoothCacheMode.Uncached), setup);
        if (result.Status != GattCommunicationStatus.Success || result.Characteristics.Count == 0)
            return;

        var characteristic = result.Characteristics[0];
        var clock = Stopwatch.StartNew();
        long lastPacket = 0;
        TypedEventHandler<GattCharacteristic, GattValueChangedEventArgs> receive = (_, args) =>
        {
            if (lifetime.IsCancellationRequested)
                return;
            using (var reader = DataReader.FromBuffer(args.CharacteristicValue))
            {
                reader.ByteOrder = ByteOrder.LittleEndian;
                if (reader.UnconsumedBufferLength < 2)
                    return;
                bool wide = (reader.ReadByte() & 1) != 0;
                if (wide && reader.UnconsumedBufferLength < 2)
                    return;

                var bpm = wide ? reader.ReadUInt16() : reader.ReadByte();
                if (bpm == 0)
                    return;
                Interlocked.Exchange(ref lastPacket, clock.ElapsedMilliseconds);
                state.Record(owner, bpm, deviceName);
            }
        };

        characteristic.ValueChanged += receive;
        try
        {
            var status = await AwaitAsync(characteristic.WriteClientCharacteristicConfigurationDescriptorAsync(
                GattClientCharacteristicConfigurationDescriptorValue.Notify), setup);
            if (status != GattCommunicationStatus.Success)
                return;

            Interlocked.CompareExchange(ref lastPacket, clock.ElapsedMilliseconds, 0);
            while (clock.ElapsedMilliseconds - Interlocked.Read(ref lastPacket) < 7500)
                await Task.Delay(600, lifetime);
        }
        finally { characteristic.ValueChanged -= receive; }
    }

    static async Task<T> AwaitAsync<T>(IAsyncOperation<T> operation, CancellationToken token)
    {
        var completed = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        operation.Completed = (source, status) =>
        {
            try
            {
                var result = source.GetResults();
                if (!completed.TrySetResult(result))
                {
                    var disposable = result as IDisposable;
                    if (disposable != null)
                        disposable.Dispose();
                }
            }
            catch (Exception error) { completed.TrySetException(error); }
        };
        using (token.Register(() => completed.TrySetCanceled()))
            return await completed.Task;
    }

    static bool IsGarmin(string name)
    {
        return !String.IsNullOrEmpty(name) &&
            (name.IndexOf("Garmin", StringComparison.OrdinalIgnoreCase) >= 0 ||
             name.IndexOf("Forerunner", StringComparison.OrdinalIgnoreCase) >= 0 ||
             name.StartsWith("FR165", StringComparison.OrdinalIgnoreCase) ||
             name.StartsWith("FR 165", StringComparison.OrdinalIgnoreCase));
    }

    sealed class Sensor
    {
        public readonly ulong Address;
        public readonly BluetoothAddressType Type;
        public readonly string Name;
        public readonly bool Connectable, HasHeartRate;
        public readonly short Signal;

        public Sensor(ulong address, BluetoothAddressType type, string name, bool connectable, bool hasHeartRate, short signal)
        {
            Address = address;
            Type = type;
            Name = name;
            Connectable = connectable;
            HasHeartRate = hasHeartRate;
            Signal = signal;
        }

        public bool Eligible
        {
            get { return Connectable && (IsGarmin(Name) || (String.IsNullOrEmpty(Name) && HasHeartRate)); }
        }

        public Sensor Merge(Sensor other)
        {
            return new Sensor(Address, Type, String.IsNullOrEmpty(other.Name) ? Name : other.Name,
                Connectable || other.Connectable, HasHeartRate || other.HasHeartRate,
                other.Signal == 0 ? Signal : other.Signal);
        }
    }
}




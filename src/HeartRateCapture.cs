using System;
using System.Threading;
using System.Threading.Tasks;

sealed class HeartRateCapture
{
    readonly Session state;
    CancellationTokenSource capture;

    public HeartRateCapture(Session state)
    {
        this.state = state;
    }

    public void Start(bool demoMode)
    {
        var owner = state.Begin(demoMode);
        var cancellation = new CancellationTokenSource();
        capture = cancellation;
        var token = cancellation.Token;
        var worker = Task.Run(async () =>
        {
            try
            {
                if (demoMode)
                    await new DemoHeartRateSource(state, owner).RunAsync(token);
                else
                    await new GarminReader(state, owner).RunAsync(token);
            }
            catch (OperationCanceledException) { }
            catch (Exception)
            {
                state.SetStatus(owner, "error");
            }
        });
        worker.ContinueWith(_ => cancellation.Dispose(), TaskScheduler.Default);
    }

    public void Stop()
    {
        var previous = capture;
        capture = null;
        if (previous != null)
        {
            try { previous.Cancel(); }
            catch (ObjectDisposedException) { }
        }
        state.Stop();
    }
}

using System;
using System.Diagnostics;

sealed class Session
{
    readonly object gate = new object();
    readonly Stopwatch clock = Stopwatch.StartNew();
    int generation, count, minimum, maximum, current, totalSeconds;
    long sum, startedAt = -1, lastReading, nextSample;
    bool running, demo;
    string status = "idle";
    string historyId;
    public HistoryStore History { get; set; }

    public int Begin(bool demoMode)
    {
        lock (gate)
        {
            generation++;
            running = true;
            demo = demoMode;
            status = demo ? "demo" : "searching";
            count = minimum = maximum = current = totalSeconds = 0;
            sum = lastReading = nextSample = 0;
            startedAt = -1;
            historyId = !demo && History != null ? Guid.NewGuid().ToString("N") : null;
            return generation;
        }
    }

    public void SetStatus(int owner, string value)
    {
        lock (gate)
        {
            if (owner == generation && running)
                status = value;
        }
    }

    public void Record(int owner, int bpm, string device = "Garmin BLE")
    {
        if (bpm <= 0)
            return;

        lock (gate)
        {
            if (owner != generation || !running)
                return;

            var now = clock.ElapsedMilliseconds;
            var first = startedAt < 0;
            if (first)
            {
                startedAt = now;
                minimum = maximum = bpm;
            }

            current = bpm;
            lastReading = now;
            minimum = Math.Min(minimum, bpm);
            maximum = Math.Max(maximum, bpm);
            var inAverage = now >= nextSample;
            if (inAverage)
            {
                count++;
                sum += bpm;
                nextSample = now + 1000;
            }
            if (historyId != null) History.Append(historyId, device, DateTimeOffset.Now, now - startedAt, bpm, inAverage, first);
            status = demo ? "demo" : "live";
        }
    }

    public void Stop()
    {
        lock (gate)
        {
            if (running)
            {
                var now = clock.ElapsedMilliseconds;
                totalSeconds = Seconds(now);
                if (historyId != null && startedAt >= 0)
                    History.End(historyId, DateTimeOffset.Now, now - startedAt);
                running = false;
                generation++;
                status = "idle";
            }
        }
    }

    int Seconds(long now)
    {
        return startedAt < 0 ? 0 : (int)((now - startedAt) / 1000);
    }

    public Snapshot Read()
    {
        lock (gate)
        {
            var now = clock.ElapsedMilliseconds;
            var fresh = running && (status == "live" || status == "demo") &&
                count > 0 && now - lastReading < 6500;
            return new Snapshot
            {
                bpm = fresh ? (int?)current : null,
                min = count > 0 ? (int?)minimum : null,
                avg = count > 0 ? (int?)Math.Round((double)sum / count, MidpointRounding.AwayFromZero) : null,
                max = count > 0 ? (int?)maximum : null,
                seconds = running ? Seconds(now) : totalSeconds,
                demo = demo,
                status = !fresh && status == "live" ? "reconnecting" : status
            };
        }
    }
}

sealed class Snapshot
{
    public int? bpm { get; set; }
    public int? min { get; set; }
    public int? avg { get; set; }
    public int? max { get; set; }
    public int seconds { get; set; }
    public bool demo { get; set; }
    public string status { get; set; }
}

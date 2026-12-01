using System;
using System.Threading;
using System.Threading.Tasks;

sealed class DemoHeartRateSource
{
    readonly Session state;
    readonly int owner;

    public DemoHeartRateSource(Session state, int owner)
    {
        this.state = state;
        this.owner = owner;
    }

    public async Task RunAsync(CancellationToken token)
    {
        var step = 0;
        while (!token.IsCancellationRequested)
        {
            state.Record(owner, 94 + (int)Math.Round(32 * Math.Sin(step++ / 13.0)));
            await Task.Delay(1000, token);
        }
    }
}

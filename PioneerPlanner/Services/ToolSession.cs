namespace PioneerPlanner.Services;

// All transitions run on the UI dispatcher. Workers receive only the token.
// Cancellation does not release the slot until the awaiting handler finishes.
internal enum Calculation { Optimizer, Planner }

internal sealed class ToolSession
{
    private CancellationTokenSource? active;
    internal Calculation? Running { get; private set; }
    internal event Action? Changed;

    internal CancellationTokenSource? Begin(Calculation kind)
    {
        if (active != null) return null;
        active = new CancellationTokenSource();
        Running = kind;
        Changed?.Invoke();
        return active;
    }

    internal void Cancel() => active?.Cancel();

    internal void Finish(CancellationTokenSource operation)
    {
        if (!ReferenceEquals(active, operation)) return;
        active = null;
        Running = null;
        operation.Dispose();
        Changed?.Invoke();
    }
}

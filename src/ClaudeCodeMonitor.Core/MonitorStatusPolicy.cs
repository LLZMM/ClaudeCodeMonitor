namespace ClaudeCodeMonitor.Core;

public sealed class MonitorStatusPolicy
{
    private static readonly TimeSpan DefaultFutureTolerance = TimeSpan.FromSeconds(5);

    private readonly TimeSpan staleAfter;
    private readonly TimeSpan futureTolerance;

    public MonitorStatusPolicy(TimeSpan staleAfter)
        : this(staleAfter, DefaultFutureTolerance)
    {
    }

    internal MonitorStatusPolicy(TimeSpan staleAfter, TimeSpan futureTolerance)
    {
        this.staleAfter = staleAfter;
        this.futureTolerance = futureTolerance;
    }

    public MonitorStatusKind Resolve(MonitorStatusSnapshot? snapshot, DateTimeOffset nowUtc)
    {
        if (snapshot is null)
        {
            return MonitorStatusKind.Error;
        }

        if (snapshot.UpdatedAtUtc - nowUtc > futureTolerance)
        {
            return MonitorStatusKind.Error;
        }

        if (snapshot.Kind == MonitorStatusKind.WaitingPermission)
        {
            return MonitorStatusKind.WaitingPermission;
        }

        if (nowUtc - snapshot.UpdatedAtUtc > staleAfter)
        {
            return snapshot.Kind == MonitorStatusKind.Error
                ? MonitorStatusKind.Error
                : MonitorStatusKind.Idle;
        }

        return snapshot.Kind;
    }
}

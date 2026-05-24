using ClaudeCodeMonitor.Core;
using Xunit;

namespace ClaudeCodeMonitor.Core.Tests;

public sealed class MonitorStatusPolicyTests
{
    [Fact]
    public void NullSnapshotReturnsError()
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");
        var policy = new MonitorStatusPolicy(TimeSpan.FromSeconds(30));

        var resolved = policy.Resolve(snapshot: null, now);

        Assert.Equal(MonitorStatusKind.Error, resolved);
    }

    [Fact]
    public void FreshWaitingPermissionWinsOverOtherStates()
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");
        var snapshot = CreateSnapshot(MonitorStatusKind.WaitingPermission, now.AddSeconds(-5));
        var policy = new MonitorStatusPolicy(TimeSpan.FromSeconds(30));

        var resolved = policy.Resolve(snapshot, now);

        Assert.Equal(MonitorStatusKind.WaitingPermission, resolved);
    }

    [Fact]
    public void StaleWaitingPermissionRemainsWaitingPermission()
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");
        var snapshot = CreateSnapshot(MonitorStatusKind.WaitingPermission, now.AddMinutes(-2));
        var policy = new MonitorStatusPolicy(TimeSpan.FromMinutes(1));

        var resolved = policy.Resolve(snapshot, now);

        Assert.Equal(MonitorStatusKind.WaitingPermission, resolved);
    }

    [Fact]
    public void FutureTimestampBeyondToleranceBecomesError()
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");
        var snapshot = CreateSnapshot(MonitorStatusKind.Running, now.AddSeconds(6));
        var policy = new MonitorStatusPolicy(TimeSpan.FromMinutes(1));

        var resolved = policy.Resolve(snapshot, now);

        Assert.Equal(MonitorStatusKind.Error, resolved);
    }

    [Fact]
    public void StaleRunningSnapshotBecomesIdle()
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");
        var snapshot = CreateSnapshot(MonitorStatusKind.Running, now.AddMinutes(-2));
        var policy = new MonitorStatusPolicy(TimeSpan.FromMinutes(1));

        var resolved = policy.Resolve(snapshot, now);

        Assert.Equal(MonitorStatusKind.Idle, resolved);
    }

    [Fact]
    public void StaleErrorSnapshotRemainsError()
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");
        var snapshot = CreateSnapshot(MonitorStatusKind.Error, now.AddMinutes(-2));
        var policy = new MonitorStatusPolicy(TimeSpan.FromMinutes(1));

        var resolved = policy.Resolve(snapshot, now);

        Assert.Equal(MonitorStatusKind.Error, resolved);
    }

    private static MonitorStatusSnapshot CreateSnapshot(MonitorStatusKind kind, DateTimeOffset updatedAtUtc)
        => new(
            SchemaVersion: 1,
            SessionId: "session-1",
            Kind: kind,
            UpdatedAtUtc: updatedAtUtc,
            ProjectPath: @"D:\\Work",
            Detail: null);
}

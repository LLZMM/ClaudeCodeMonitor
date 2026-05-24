namespace ClaudeCodeMonitor.Core;

public sealed record MonitorStatusSnapshot(
    int SchemaVersion,
    string SessionId,
    MonitorStatusKind Kind,
    DateTimeOffset UpdatedAtUtc,
    string? ProjectPath,
    string? Detail);

namespace ClaudeCodeMonitor.Core;

public static class DisplayTextBuilder
{
    private const int MaxTooltipLength = 63;

    public static string Build(MonitorStatusKind kind, MonitorStatusSnapshot? snapshot)
    {
        var text = kind switch
        {
            MonitorStatusKind.Running => "Claude Code：运行中",
            MonitorStatusKind.WaitingPermission => "Claude Code：等待权限确认",
            MonitorStatusKind.Idle => "Claude Code：空闲",
            MonitorStatusKind.Error => BuildErrorText(snapshot),
            _ => "Claude Code：状态异常"
        };

        return text.Length <= MaxTooltipLength ? text : text[..MaxTooltipLength];
    }

    private static string BuildErrorText(MonitorStatusSnapshot? snapshot)
        => string.IsNullOrWhiteSpace(snapshot?.Detail)
            ? "Claude Code：状态异常"
            : $"Claude Code：状态异常 - {snapshot.Detail}";
}

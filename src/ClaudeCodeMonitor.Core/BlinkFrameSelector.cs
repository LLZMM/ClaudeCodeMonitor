namespace ClaudeCodeMonitor.Core;

public static class BlinkFrameSelector
{
    public static int SelectFrame(MonitorStatusKind kind, int tick)
        => kind == MonitorStatusKind.WaitingPermission ? tick % 2 : 0;
}

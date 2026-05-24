using ClaudeCodeMonitor.Core;
using Xunit;

namespace ClaudeCodeMonitor.Core.Tests;

public sealed class BlinkFrameSelectorTests
{
    [Fact]
    public void WaitingPermissionAlternatesFrames()
    {
        Assert.Equal(0, BlinkFrameSelector.SelectFrame(MonitorStatusKind.WaitingPermission, tick: 0));
        Assert.Equal(1, BlinkFrameSelector.SelectFrame(MonitorStatusKind.WaitingPermission, tick: 1));
        Assert.Equal(0, BlinkFrameSelector.SelectFrame(MonitorStatusKind.WaitingPermission, tick: 2));
    }

    [Theory]
    [InlineData(MonitorStatusKind.Running)]
    [InlineData(MonitorStatusKind.Idle)]
    [InlineData(MonitorStatusKind.Error)]
    public void OtherStatesAlwaysUseFirstFrame(MonitorStatusKind kind)
    {
        Assert.Equal(0, BlinkFrameSelector.SelectFrame(kind, tick: 0));
        Assert.Equal(0, BlinkFrameSelector.SelectFrame(kind, tick: 1));
    }
}

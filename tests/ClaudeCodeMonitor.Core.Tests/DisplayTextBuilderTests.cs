using ClaudeCodeMonitor.Core;
using Xunit;

namespace ClaudeCodeMonitor.Core.Tests;

public sealed class DisplayTextBuilderTests
{
    [Theory]
    [InlineData(MonitorStatusKind.Running, "Claude Code：运行中")]
    [InlineData(MonitorStatusKind.WaitingPermission, "Claude Code：等待权限确认")]
    [InlineData(MonitorStatusKind.Idle, "Claude Code：空闲")]
    public void BuildsChineseTooltipText(MonitorStatusKind kind, string expected)
    {
        var text = DisplayTextBuilder.Build(kind, snapshot: null);

        Assert.Equal(expected, text);
        Assert.True(text.Length <= 63);
    }

    [Fact]
    public void BuildsGenericErrorTextWhenSnapshotIsMissing()
    {
        var text = DisplayTextBuilder.Build(MonitorStatusKind.Error, snapshot: null);

        Assert.Equal("Claude Code：状态异常", text);
        Assert.True(text.Length <= 63);
    }

    [Fact]
    public void BuildsErrorTextWithSnapshotDetail()
    {
        var snapshot = new MonitorStatusSnapshot(
            SchemaVersion: 1,
            SessionId: "session-1",
            Kind: MonitorStatusKind.Error,
            UpdatedAtUtc: DateTimeOffset.Parse("2026-05-23T10:00:00Z"),
            ProjectPath: @"D:\\Work",
            Detail: "解析失败");

        var text = DisplayTextBuilder.Build(MonitorStatusKind.Error, snapshot);

        Assert.Equal("Claude Code：状态异常 - 解析失败", text);
        Assert.True(text.Length <= 63);
    }

    [Fact]
    public void BuildsErrorTextWithDetailAndTruncatesToTooltipLimit()
    {
        var snapshot = new MonitorStatusSnapshot(
            SchemaVersion: 1,
            SessionId: "session-1",
            Kind: MonitorStatusKind.Error,
            UpdatedAtUtc: DateTimeOffset.Parse("2026-05-23T10:00:00Z"),
            ProjectPath: @"D:\\Work",
            Detail: "这是一个很长的错误详情，用来确认托盘提示文本不会超过 Windows NotifyIcon 的限制长度");

        var text = DisplayTextBuilder.Build(MonitorStatusKind.Error, snapshot);

        Assert.StartsWith("Claude Code：状态异常 - ", text);
        Assert.True(text.Length <= 63);
    }
}

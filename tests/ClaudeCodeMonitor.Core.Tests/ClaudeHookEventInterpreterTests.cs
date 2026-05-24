using ClaudeCodeMonitor.Core;
using Xunit;

namespace ClaudeCodeMonitor.Core.Tests;

public sealed class ClaudeHookEventInterpreterTests
{
    [Theory]
    [InlineData("start", MonitorStatusKind.Running)]
    [InlineData("tool_use", MonitorStatusKind.Running)]
    [InlineData("session_end", MonitorStatusKind.Idle)]
    [InlineData("stop", MonitorStatusKind.Idle)]
    [InlineData("START", MonitorStatusKind.Running)]
    public void TypeMapsSyntheticEventsCaseInsensitively(string type, MonitorStatusKind expected)
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");
        var rawJson = $$"""
            {
              "type": "{{type}}",
              "session_id": "session-1"
            }
            """;

        var snapshot = ClaudeHookEventInterpreter.TryMap(rawJson, now);

        Assert.NotNull(snapshot);
        Assert.Equal(expected, snapshot.Kind);
    }

    [Theory]
    [InlineData("SessionStart", MonitorStatusKind.Running)]
    [InlineData("UserPromptSubmit", MonitorStatusKind.Running)]
    [InlineData("Stop", MonitorStatusKind.Idle)]
    public void HookEventNameMapsOfficialEvents(string hookEventName, MonitorStatusKind expected)
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");
        var rawJson = $$"""
            {
              "hook_event_name": "{{hookEventName}}",
              "session_id": "session-1"
            }
            """;

        var snapshot = ClaudeHookEventInterpreter.TryMap(rawJson, now);

        Assert.NotNull(snapshot);
        Assert.Equal(expected, snapshot.Kind);
    }

    [Fact]
    public void UnknownNonNotificationEventMapsToRunning()
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");
        var rawJson = """
            {
              "hook_event_name": "UserPromptSubmit",
              "session_id": "session-1"
            }
            """;

        var snapshot = ClaudeHookEventInterpreter.TryMap(rawJson, now);

        Assert.NotNull(snapshot);
        Assert.Equal(MonitorStatusKind.Running, snapshot.Kind);
    }

    [Fact]
    public void MissingSessionIdUsesUnknown()
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");
        var rawJson = """
            {
              "type": "start"
            }
            """;

        var snapshot = ClaudeHookEventInterpreter.TryMap(rawJson, now);

        Assert.NotNull(snapshot);
        Assert.Equal("unknown", snapshot.SessionId);
    }

    [Theory]
    [InlineData("can_use_tool")]
    [InlineData("CAN_USE_TOOL")]
    public void RequestSubtypeCanUseToolMapsToWaitingPermissionCaseInsensitively(string subtype)
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");
        var rawJson = $$"""
            {
              "hook_event_name": "PreToolUse",
              "session_id": "session-1",
              "request": {
                "subtype": "{{subtype}}"
              }
            }
            """;

        var snapshot = ClaudeHookEventInterpreter.TryMap(rawJson, now);

        Assert.NotNull(snapshot);
        Assert.Equal(MonitorStatusKind.WaitingPermission, snapshot.Kind);
    }

    [Fact]
    public void PermissionLikeNotificationMapsToWaitingPermission()
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");
        var rawJson = """
            {
              "hook_event_name": "Notification",
              "session_id": "session-1",
              "cwd": "D:/Work/Project",
              "message": "Waiting for permission approval"
            }
            """;

        var snapshot = ClaudeHookEventInterpreter.TryMap(rawJson, now);

        Assert.NotNull(snapshot);
        Assert.Equal(MonitorStatusKind.WaitingPermission, snapshot.Kind);
        Assert.Equal("session-1", snapshot.SessionId);
        Assert.Equal("D:/Work/Project", snapshot.ProjectPath);
        Assert.Equal("Waiting for permission approval", snapshot.Detail);
    }

    [Fact]
    public void NonPermissionNotificationMapsToIdle()
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");
        var rawJson = """
            {
              "hook_event_name": "Notification",
              "session_id": "session-1",
              "message": "Claude is ready"
            }
            """;

        var snapshot = ClaudeHookEventInterpreter.TryMap(rawJson, now);

        Assert.NotNull(snapshot);
        Assert.Equal(MonitorStatusKind.Idle, snapshot.Kind);
    }

    [Fact]
    public void ChinesePermissionLikeNotificationMapsToWaitingPermission()
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");
        var rawJson = """
            {
              "hook_event_name": "Notification",
              "session_id": "session-1",
              "message": "等待用户授权确认"
            }
            """;

        var snapshot = ClaudeHookEventInterpreter.TryMap(rawJson, now);

        Assert.NotNull(snapshot);
        Assert.Equal(MonitorStatusKind.WaitingPermission, snapshot.Kind);
    }

    [Fact]
    public void NonObjectJsonReturnsNull()
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");

        var snapshot = ClaudeHookEventInterpreter.TryMap("[]", now);

        Assert.Null(snapshot);
    }

    [Fact]
    public void InvalidJsonReturnsNull()
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");

        var snapshot = ClaudeHookEventInterpreter.TryMap("{ not json }", now);

        Assert.Null(snapshot);
    }

    [Fact]
    public void BlankInputReturnsNull()
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");

        var snapshot = ClaudeHookEventInterpreter.TryMap("   ", now);

        Assert.Null(snapshot);
    }

    [Fact]
    public void PermissionPromptToolCanUseToolMapsToWaitingPermissionAndSessionId()
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");
        var rawJson = """
            {
              "type": "permissionPromptTool",
              "session_id": "session-1",
              "cwd": "D:/Work/Project",
              "message": "Allow tool?",
              "request": {
                "subtype": "can_use_tool"
              }
            }
            """;

        var snapshot = ClaudeHookEventInterpreter.TryMap(rawJson, now);

        Assert.NotNull(snapshot);
        Assert.Equal(1, snapshot.SchemaVersion);
        Assert.Equal("session-1", snapshot.SessionId);
        Assert.Equal(MonitorStatusKind.WaitingPermission, snapshot.Kind);
        Assert.Equal(now, snapshot.UpdatedAtUtc);
        Assert.Equal("D:/Work/Project", snapshot.ProjectPath);
        Assert.Equal("Allow tool?", snapshot.Detail);
    }

    [Fact]
    public void SessionStartMapsToRunning()
    {
        var now = DateTimeOffset.Parse("2026-05-23T10:00:00Z");
        var rawJson = """
            {
              "type": "session_start",
              "sessionId": "session-2",
              "projectPath": "D:/Work/Other",
              "text": "Started"
            }
            """;

        var snapshot = ClaudeHookEventInterpreter.TryMap(rawJson, now);

        Assert.NotNull(snapshot);
        Assert.Equal("session-2", snapshot.SessionId);
        Assert.Equal(MonitorStatusKind.Running, snapshot.Kind);
        Assert.Equal(now, snapshot.UpdatedAtUtc);
        Assert.Equal("D:/Work/Other", snapshot.ProjectPath);
        Assert.Equal("Started", snapshot.Detail);
    }
}

using System.Text;
using ClaudeCodeMonitor.Core;
using Xunit;

namespace ClaudeCodeMonitor.Core.Tests;

public sealed class HookModeRunnerTests
{
    [Fact]
    public void PermissionPromptPayloadWritesWaitingPermissionSnapshot()
    {
        var root = CreateTempDirectory();
        var paths = new PortablePaths(root);
        var input = new StringReader("""
            {
              "hook_event_name": "PreToolUse",
              "session_id": "session-1",
              "cwd": "D:/Work/Project",
              "message": "Allow Bash?",
              "request": {
                "subtype": "can_use_tool"
              }
            }
            """);
        var error = new StringWriter();

        try
        {
            var exitCode = HookModeRunner.Run(input, error, paths);

            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(paths.StatusFilePath));
            Assert.True(MonitorStatusSerializer.TryRead(paths.StatusFilePath, out var snapshot));
            Assert.NotNull(snapshot);
            Assert.Equal(MonitorStatusKind.WaitingPermission, snapshot.Kind);
            Assert.Equal("session-1", snapshot.SessionId);
            Assert.Equal("D:/Work/Project", snapshot.ProjectPath);
            Assert.Equal("Allow Bash?", snapshot.Detail);
            Assert.Equal(string.Empty, error.ToString());
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public void BlankInputReturnsZeroAndDoesNotCreateStatus()
    {
        var root = CreateTempDirectory();
        var paths = new PortablePaths(root);
        var error = new StringWriter();

        try
        {
            var exitCode = HookModeRunner.Run(new StringReader("   "), error, paths);

            Assert.Equal(0, exitCode);
            Assert.False(File.Exists(paths.StatusFilePath));
            Assert.Equal(string.Empty, error.ToString());
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public void Utf8PayloadStreamWithChineseTextWritesSnapshot()
    {
        var root = CreateTempDirectory();
        var paths = new PortablePaths(root);
        using var input = new MemoryStream(Encoding.UTF8.GetBytes("""
            {
              "hook_event_name": "UserPromptSubmit",
              "session_id": "session-utf8",
              "cwd": "D:/Work/Project",
              "prompt": "为什么退出？"
            }
            """));
        var error = new StringWriter();

        try
        {
            var exitCode = HookModeRunner.Run(input, error, paths);

            Assert.Equal(0, exitCode);
            Assert.True(MonitorStatusSerializer.TryRead(paths.StatusFilePath, out var snapshot));
            Assert.NotNull(snapshot);
            Assert.Equal(MonitorStatusKind.Running, snapshot.Kind);
            Assert.Equal("session-utf8", snapshot.SessionId);
            Assert.Equal(string.Empty, error.ToString());
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public void NotificationPermissionPayloadWritesWaitingPermissionSnapshot()
    {
        var root = CreateTempDirectory();
        var paths = new PortablePaths(root);
        var input = new StringReader("""
            {
              "hook_event_name": "Notification",
              "session_id": "session-1",
              "cwd": "D:/Work/Project",
              "message": "需要确认权限后继续"
            }
            """);
        var error = new StringWriter();

        try
        {
            var exitCode = HookModeRunner.Run(input, error, paths);

            Assert.Equal(0, exitCode);
            Assert.True(File.Exists(paths.StatusFilePath));
            Assert.True(MonitorStatusSerializer.TryRead(paths.StatusFilePath, out var snapshot));
            Assert.NotNull(snapshot);
            Assert.Equal(MonitorStatusKind.WaitingPermission, snapshot.Kind);
            Assert.Equal("session-1", snapshot.SessionId);
            Assert.Equal("D:/Work/Project", snapshot.ProjectPath);
            Assert.Equal("需要确认权限后继续", snapshot.Detail);
            Assert.Equal(string.Empty, error.ToString());
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public void InvalidJsonReturnsZeroAndDoesNotCreateStatus()
    {
        var root = CreateTempDirectory();
        var paths = new PortablePaths(root);
        var error = new StringWriter();

        try
        {
            var exitCode = HookModeRunner.Run(new StringReader("{ not json }"), error, paths);

            Assert.Equal(0, exitCode);
            Assert.False(File.Exists(paths.StatusFilePath));
            Assert.True(Directory.Exists(paths.LogsDirectory));
            Assert.True(File.Exists(paths.HookLogPath));
            Assert.Contains("No status snapshot", File.ReadAllText(paths.HookLogPath));
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public void StopFromOlderSessionDoesNotOverwriteActiveSessionStatus()
    {
        var root = CreateTempDirectory();
        var paths = new PortablePaths(root);
        var error = new StringWriter();

        try
        {
            HookModeRunner.Run(new StringReader("""
                {
                  "hook_event_name": "PreToolUse",
                  "session_id": "active-session",
                  "cwd": "D:/Work/Project",
                  "tool_name": "Read"
                }
                """), error, paths);

            HookModeRunner.Run(new StringReader("""
                {
                  "hook_event_name": "Stop",
                  "session_id": "older-session",
                  "cwd": "D:/Work/Project",
                  "stop_hook_active": false
                }
                """), error, paths);

            Assert.True(MonitorStatusSerializer.TryRead(paths.StatusFilePath, out var snapshot));
            Assert.NotNull(snapshot);
            Assert.Equal("active-session", snapshot.SessionId);
            Assert.Equal(MonitorStatusKind.Running, snapshot.Kind);
            Assert.Equal(string.Empty, error.ToString());
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public void StopFromOlderSessionDoesNotOverwriteActivePermissionPromptStatus()
    {
        var root = CreateTempDirectory();
        var paths = new PortablePaths(root);
        var error = new StringWriter();

        try
        {
            HookModeRunner.Run(new StringReader("""
                {
                  "hook_event_name": "PreToolUse",
                  "session_id": "active-session",
                  "cwd": "D:/Work/Project",
                  "message": "Allow Read?",
                  "request": {
                    "subtype": "can_use_tool"
                  }
                }
                """), error, paths);

            HookModeRunner.Run(new StringReader("""
                {
                  "hook_event_name": "Stop",
                  "session_id": "older-session",
                  "cwd": "D:/Work/Project",
                  "stop_hook_active": false
                }
                """), error, paths);

            Assert.True(MonitorStatusSerializer.TryRead(paths.StatusFilePath, out var snapshot));
            Assert.NotNull(snapshot);
            Assert.Equal("active-session", snapshot.SessionId);
            Assert.Equal(MonitorStatusKind.WaitingPermission, snapshot.Kind);
            Assert.Equal(string.Empty, error.ToString());
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    [Fact]
    public void LogDirectoryCreationFailureReturnsZero()
    {
        var root = CreateTempDirectory();
        var paths = new PortablePaths(root);
        File.WriteAllText(paths.LogsDirectory, "not a directory");
        var error = new StringWriter();

        try
        {
            var exitCode = HookModeRunner.Run(new StringReader("{ not json }"), error, paths);

            Assert.Equal(0, exitCode);
            Assert.False(File.Exists(paths.StatusFilePath));
        }
        finally
        {
            DeleteDirectory(root);
        }
    }

    private static string CreateTempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cc-monitor-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static void DeleteDirectory(string directory)
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}

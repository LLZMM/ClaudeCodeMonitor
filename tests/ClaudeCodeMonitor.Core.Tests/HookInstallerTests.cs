using System.Text.Json;
using ClaudeCodeMonitor.Core;
using Xunit;

namespace ClaudeCodeMonitor.Core.Tests;

public sealed class HookInstallerTests
{
    [Fact]
    public void AddOrReplaceHookPreservesExistingEnvAndEnabledPluginsWhileAddingHooks()
    {
        var settingsJson = """
            {
              "env": {
                "ANTHROPIC_MODEL": "claude-opus-4-7"
              },
              "enabledPlugins": ["plugin-a"],
              "theme": "dark"
            }
            """;

        var updatedJson = HookInstaller.AddOrReplaceHook(settingsJson, @"D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe");

        using var document = JsonDocument.Parse(updatedJson);
        var root = document.RootElement;
        Assert.Equal("claude-opus-4-7", root.GetProperty("env").GetProperty("ANTHROPIC_MODEL").GetString());
        Assert.Equal("plugin-a", root.GetProperty("enabledPlugins")[0].GetString());
        Assert.Equal("dark", root.GetProperty("theme").GetString());
        AssertHookCommand(root, "SessionStart", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: null);
        AssertHookCommand(root, "UserPromptSubmit", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: null);
        AssertHookCommand(root, "PreToolUse", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: "*");
        AssertHookCommand(root, "Notification", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: "permission_prompt");
        AssertHookCommand(root, "Notification", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: "idle_prompt");
        AssertHookCommand(root, "Stop", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: null);
    }

    [Fact]
    public void AddOrReplaceHookPreservesUnrelatedHooksAndReplacesOurEvents()
    {
        var settingsJson = """
            {
              "hooks": {
                "Notification": [
                  {
                    "hooks": [
                      {
                        "type": "command",
                        "command": "existing notification hook"
                      }
                    ]
                  }
                ],
                "SessionStart": [
                  {
                    "hooks": [
                      {
                        "type": "command",
                        "command": "\"C:\\Old\\ClaudeCodeMonitor.exe\" --hook"
                      }
                    ]
                  }
                ]
              }
            }
            """;

        var updatedJson = HookInstaller.AddOrReplaceHook(settingsJson, @"D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe");

        using var document = JsonDocument.Parse(updatedJson);
        var hooks = document.RootElement.GetProperty("hooks");
        Assert.Equal("existing notification hook", hooks.GetProperty("Notification")[0].GetProperty("hooks")[0].GetProperty("command").GetString());
        Assert.Equal(3, hooks.GetProperty("Notification").GetArrayLength());
        AssertHookCommand(document.RootElement, "Notification", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: "permission_prompt");
        AssertHookCommand(document.RootElement, "Notification", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: "idle_prompt");
        Assert.DoesNotContain(
            hooks.GetProperty("SessionStart").EnumerateArray(),
            entry => entry.GetProperty("hooks")[0].GetProperty("command").GetString() == @"""C:\Old\ClaudeCodeMonitor.exe"" --hook");
        AssertHookCommand(document.RootElement, "SessionStart", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: null);
        AssertHookCommand(document.RootElement, "UserPromptSubmit", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: null);
        AssertHookCommand(document.RootElement, "PreToolUse", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: "*");
        AssertHookCommand(document.RootElement, "Stop", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: null);
    }

    [Fact]
    public void AddOrReplaceHookCreatesPlausiblePreToolUseHookMatcherEntryShape()
    {
        var updatedJson = HookInstaller.AddOrReplaceHook("{}", @"D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe");

        using var document = JsonDocument.Parse(updatedJson);
        var preToolUse = document.RootElement.GetProperty("hooks").GetProperty("PreToolUse");
        var entry = Assert.Single(preToolUse.EnumerateArray());
        Assert.Equal(JsonValueKind.Object, entry.ValueKind);
        Assert.Equal("*", entry.GetProperty("matcher").GetString());
        var hook = Assert.Single(entry.GetProperty("hooks").EnumerateArray());
        Assert.Equal("command", hook.GetProperty("type").GetString());
        Assert.Equal(@"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", hook.GetProperty("command").GetString());
        Assert.False(entry.TryGetProperty("command", out _));
        Assert.False(entry.TryGetProperty("filter", out _));
    }

    [Fact]
    public void AddOrReplaceHookPreservesExistingUnrelatedPreToolUseHookEntry()
    {
        var settingsJson = """
            {
              "hooks": {
                "PreToolUse": [
                  {
                    "matcher": "Bash",
                    "hooks": [
                      {
                        "type": "command",
                        "command": "unrelated pretool hook"
                      }
                    ]
                  }
                ]
              }
            }
            """;

        var updatedJson = HookInstaller.AddOrReplaceHook(settingsJson, @"D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe");

        using var document = JsonDocument.Parse(updatedJson);
        var preToolUse = document.RootElement.GetProperty("hooks").GetProperty("PreToolUse");
        Assert.Equal(2, preToolUse.GetArrayLength());
        Assert.Equal("Bash", preToolUse[0].GetProperty("matcher").GetString());
        Assert.Equal("unrelated pretool hook", preToolUse[0].GetProperty("hooks")[0].GetProperty("command").GetString());
        AssertHookCommand(document.RootElement, "PreToolUse", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: "*");
    }

    [Fact]
    public void AddOrReplaceHookPreservesUnrelatedHooksInSameMatcherEntry()
    {
        var settingsJson = """
            {
              "hooks": {
                "PreToolUse": [
                  {
                    "matcher": "*",
                    "hooks": [
                      {
                        "type": "command",
                        "command": "unrelated pretool hook"
                      },
                      {
                        "type": "command",
                        "command": "\"C:\\Old\\ClaudeCodeMonitor.exe\" --hook"
                      }
                    ]
                  }
                ]
              }
            }
            """;

        var updatedJson = HookInstaller.AddOrReplaceHook(settingsJson, @"D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe");

        using var document = JsonDocument.Parse(updatedJson);
        var preToolUse = document.RootElement.GetProperty("hooks").GetProperty("PreToolUse");
        Assert.Equal(2, preToolUse.GetArrayLength());
        Assert.Equal("*", preToolUse[0].GetProperty("matcher").GetString());
        var preservedHook = Assert.Single(preToolUse[0].GetProperty("hooks").EnumerateArray());
        Assert.Equal("unrelated pretool hook", preservedHook.GetProperty("command").GetString());
        Assert.DoesNotContain(
            preToolUse[0].GetProperty("hooks").EnumerateArray(),
            hook => hook.GetProperty("command").GetString() == @"""C:\Old\ClaudeCodeMonitor.exe"" --hook");
        AssertHookCommand(document.RootElement, "PreToolUse", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: "*");
    }

    [Fact]
    public void AddOrReplaceHookDoesNotDuplicateMonitorEntriesWhenReinstalled()
    {
        var firstJson = HookInstaller.AddOrReplaceHook("{}", @"D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe");
        var secondJson = HookInstaller.AddOrReplaceHook(firstJson, @"D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe");

        using var document = JsonDocument.Parse(secondJson);
        var hooks = document.RootElement.GetProperty("hooks");
        Assert.Single(hooks.GetProperty("SessionStart").EnumerateArray());
        Assert.Single(hooks.GetProperty("UserPromptSubmit").EnumerateArray());
        Assert.Single(hooks.GetProperty("PreToolUse").EnumerateArray());
        Assert.Equal(2, hooks.GetProperty("Notification").GetArrayLength());
        Assert.Single(hooks.GetProperty("Stop").EnumerateArray());
    }

    [Fact]
    public void AddOrReplaceHookRemovesLegacyMonitorEntriesWithDifferentMatchers()
    {
        var settingsJson = """
            {
              "hooks": {
                "SessionStart": [
                  {
                    "matcher": "*",
                    "hooks": [
                      {
                        "type": "command",
                        "command": "\"C:\\Old\\ClaudeCodeMonitor.exe\" --hook"
                      }
                    ]
                  }
                ],
                "Notification": [
                  {
                    "matcher": "*",
                    "hooks": [
                      {
                        "type": "command",
                        "command": "\"C:\\Old\\ClaudeCodeMonitor.exe\" --hook"
                      }
                    ]
                  }
                ],
                "Stop": [
                  {
                    "matcher": "*",
                    "hooks": [
                      {
                        "type": "command",
                        "command": "\"C:\\Old\\ClaudeCodeMonitor.exe\" --hook"
                      }
                    ]
                  }
                ]
              }
            }
            """;

        var updatedJson = HookInstaller.AddOrReplaceHook(settingsJson, @"D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe");

        using var document = JsonDocument.Parse(updatedJson);
        var hooks = document.RootElement.GetProperty("hooks");
        Assert.Single(hooks.GetProperty("SessionStart").EnumerateArray());
        Assert.Single(hooks.GetProperty("UserPromptSubmit").EnumerateArray());
        Assert.Single(hooks.GetProperty("PreToolUse").EnumerateArray());
        Assert.Equal(2, hooks.GetProperty("Notification").GetArrayLength());
        Assert.Single(hooks.GetProperty("Stop").EnumerateArray());
        AssertHookCommand(document.RootElement, "SessionStart", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: null);
        AssertHookCommand(document.RootElement, "Notification", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: "permission_prompt");
        AssertHookCommand(document.RootElement, "Notification", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: "idle_prompt");
        AssertHookCommand(document.RootElement, "Stop", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: null);
    }

    [Fact]
    public void AddOrReplaceHookInstallsNotificationEvent()
    {
        var updatedJson = HookInstaller.AddOrReplaceHook("{}", @"D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe");

        using var document = JsonDocument.Parse(updatedJson);

        AssertHookCommand(document.RootElement, "Notification", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: "permission_prompt");
        AssertHookCommand(document.RootElement, "Notification", @"""D:\Tools\ClaudeCodeMonitor\ClaudeCodeMonitor.exe"" --hook", expectedMatcher: "idle_prompt");
    }

    [Fact]
    public void InstallCreatesBackupWhenSettingsAlreadyExists()
    {
        var originalUserProfile = Environment.GetEnvironmentVariable("USERPROFILE");
        var root = CreateTempDirectory();
        var userProfile = Path.Combine(root, "user");
        var claudeDirectory = Path.Combine(userProfile, ".claude");
        Directory.CreateDirectory(claudeDirectory);
        var settingsPath = Path.Combine(claudeDirectory, "settings.json");
        var originalSettingsJson = """
            {
              "theme": "dark"
            }
            """;
        File.WriteAllText(settingsPath, originalSettingsJson);
        Environment.SetEnvironmentVariable("USERPROFILE", userProfile);
        var paths = new PortablePaths(Path.Combine(root, "app"));
        var output = new StringWriter();
        var error = new StringWriter();

        try
        {
            var exitCode = HookInstaller.Install(paths, output, error);

            Assert.Equal(0, exitCode);
            Assert.Equal(originalSettingsJson, File.ReadAllText(settingsPath + ".bak"));
            Assert.Contains("ClaudeCodeMonitor.exe", File.ReadAllText(settingsPath));
            Assert.Equal(string.Empty, error.ToString());
        }
        finally
        {
            Environment.SetEnvironmentVariable("USERPROFILE", originalUserProfile);
            DeleteDirectory(root);
        }
    }

    [Fact]
    public void InstallCreatesDirectoriesSettingsAndInstallStateAndWritesInstalledMessage()
    {
        var originalUserProfile = Environment.GetEnvironmentVariable("USERPROFILE");
        var root = CreateTempDirectory();
        var userProfile = Path.Combine(root, "user");
        Environment.SetEnvironmentVariable("USERPROFILE", userProfile);
        var appRoot = Path.Combine(root, "app");
        var paths = new PortablePaths(appRoot);
        var output = new StringWriter();
        var error = new StringWriter();

        try
        {
            var exitCode = HookInstaller.Install(paths, output, error);

            Assert.Equal(0, exitCode);
            Assert.True(Directory.Exists(paths.DataDirectory));
            Assert.True(Directory.Exists(paths.LogsDirectory));
            var settingsPath = Path.Combine(userProfile, ".claude", "settings.json");
            Assert.True(File.Exists(settingsPath));
            using var settingsDocument = JsonDocument.Parse(File.ReadAllText(settingsPath));
            AssertHookCommand(settingsDocument.RootElement, "SessionStart", $"\"{Path.Combine(appRoot, "ClaudeCodeMonitor.exe")}\" --hook", expectedMatcher: null);
            AssertHookCommand(settingsDocument.RootElement, "UserPromptSubmit", $"\"{Path.Combine(appRoot, "ClaudeCodeMonitor.exe")}\" --hook", expectedMatcher: null);
            AssertHookCommand(settingsDocument.RootElement, "Notification", $"\"{Path.Combine(appRoot, "ClaudeCodeMonitor.exe")}\" --hook", expectedMatcher: "permission_prompt");
            AssertHookCommand(settingsDocument.RootElement, "Notification", $"\"{Path.Combine(appRoot, "ClaudeCodeMonitor.exe")}\" --hook", expectedMatcher: "idle_prompt");
            Assert.True(File.Exists(paths.InstallStatePath));
            Assert.Contains("Installed", output.ToString(), StringComparison.OrdinalIgnoreCase);
            Assert.Equal(string.Empty, error.ToString());
        }
        finally
        {
            Environment.SetEnvironmentVariable("USERPROFILE", originalUserProfile);
            DeleteDirectory(root);
        }
    }

    private static void AssertHookCommand(JsonElement root, string hookName, string expectedCommand, string? expectedMatcher)
    {
        var hookEntries = root.GetProperty("hooks").GetProperty(hookName);
        var matchingEntries = hookEntries.EnumerateArray()
            .Where(entry => MatchesMatcher(entry, expectedMatcher)
                && entry.TryGetProperty("hooks", out var hooks)
                && hooks.ValueKind == JsonValueKind.Array
                && hooks.EnumerateArray().Any(hook =>
                    string.Equals(hook.GetProperty("type").GetString(), "command", StringComparison.Ordinal)
                    && string.Equals(hook.GetProperty("command").GetString(), expectedCommand, StringComparison.Ordinal)))
            .ToArray();
        var entry = Assert.Single(matchingEntries);
        var hook = Assert.Single(entry.GetProperty("hooks").EnumerateArray());
        Assert.Equal("command", hook.GetProperty("type").GetString());
        Assert.Equal(expectedCommand, hook.GetProperty("command").GetString());
        Assert.False(entry.TryGetProperty("command", out _));
    }

    private static bool MatchesMatcher(JsonElement entry, string? expectedMatcher)
    {
        var hasMatcher = entry.TryGetProperty("matcher", out var matcher);
        if (expectedMatcher is null)
        {
            return !hasMatcher;
        }

        return hasMatcher && matcher.GetString() == expectedMatcher;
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

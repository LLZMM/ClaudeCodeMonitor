namespace ClaudeCodeMonitor.Core;

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

public static class HookInstaller
{
    private const string MonitorExecutableName = "ClaudeCodeMonitor.exe";

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true
    };

    public static int Install(PortablePaths paths, TextWriter output, TextWriter error)
    {
        try
        {
            Directory.CreateDirectory(paths.DataDirectory);
            Directory.CreateDirectory(paths.LogsDirectory);

            var claudeDirectory = Path.Combine(GetUserProfile(), ".claude");
            Directory.CreateDirectory(claudeDirectory);
            Directory.CreateDirectory(Path.Combine(claudeDirectory, "data"));
            Directory.CreateDirectory(Path.Combine(claudeDirectory, "logs"));

            var settingsPath = Path.Combine(claudeDirectory, "settings.json");
            var settingsJson = File.Exists(settingsPath)
                ? File.ReadAllText(settingsPath, Encoding.UTF8)
                : "{}";
            var exePath = Path.Combine(paths.RootDirectory, MonitorExecutableName);
            WriteSettingsSafely(settingsPath, AddOrReplaceHook(settingsJson, exePath));

            var installStateJson = JsonSerializer.Serialize(new
            {
                schemaVersion = 1,
                installedAtUtc = DateTimeOffset.UtcNow,
                settingsPath,
                exePath
            }, WriteOptions);
            File.WriteAllText(paths.InstallStatePath, installStateJson, Encoding.UTF8);

            output.WriteLine($"Installed Claude Code Monitor hook to {settingsPath}");
            return 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or JsonException)
        {
            error.WriteLine($"Failed to install Claude Code Monitor hook: {ex.Message}");
            return 1;
        }
    }

    public static string AddOrReplaceHook(string settingsJson, string exePath)
    {
        JsonObject root;
        if (string.IsNullOrWhiteSpace(settingsJson))
        {
            root = [];
        }
        else
        {
            var parsed = JsonNode.Parse(settingsJson);
            root = parsed as JsonObject ?? [];
        }

        if (root["hooks"] is not JsonObject hooks)
        {
            hooks = [];
            root["hooks"] = hooks;
        }

        var command = $"\"{exePath}\" --hook";
        ReplaceEventHooks(hooks, "SessionStart", command, [null]);
        ReplaceEventHooks(hooks, "UserPromptSubmit", command, [null]);
        ReplaceEventHooks(hooks, "PreToolUse", command, ["*"]);
        ReplaceEventHooks(hooks, "Notification", command, ["permission_prompt", "idle_prompt"]);
        ReplaceEventHooks(hooks, "Stop", command, [null]);

        return root.ToJsonString(WriteOptions);
    }

    private static void ReplaceEventHooks(JsonObject hooks, string eventName, string command, string?[] matchers)
    {
        var entries = hooks[eventName] as JsonArray ?? [];
        var preservedEntries = new JsonArray();
        foreach (var entry in entries)
        {
            var preservedEntry = RemoveMonitorCommands(entry);
            if (preservedEntry is not null)
            {
                preservedEntries.Add(preservedEntry);
            }
        }

        foreach (var matcher in matchers)
        {
            preservedEntries.Add(CreateHookEntry(command, matcher));
        }

        hooks[eventName] = preservedEntries;
    }

    private static JsonNode? RemoveMonitorCommands(JsonNode? entry)
    {
        if (entry is not JsonObject entryObject)
        {
            return entry?.DeepClone();
        }

        if (IsMonitorCommand(entryObject["command"]?.GetValue<string>()))
        {
            return null;
        }

        var clone = (JsonObject)entryObject.DeepClone();
        if (clone["hooks"] is not JsonArray hookCommands)
        {
            return clone;
        }

        var preservedHookCommands = new JsonArray();
        foreach (var hook in hookCommands)
        {
            if (hook is JsonObject hookObject && IsMonitorCommand(hookObject["command"]?.GetValue<string>()))
            {
                continue;
            }

            preservedHookCommands.Add(hook?.DeepClone());
        }

        if (preservedHookCommands.Count == 0)
        {
            return null;
        }

        clone["hooks"] = preservedHookCommands;
        return clone;
    }

    private static bool IsMonitorCommand(string? command)
        => !string.IsNullOrWhiteSpace(command)
        && command.Contains(MonitorExecutableName, StringComparison.OrdinalIgnoreCase)
        && command.Contains("--hook", StringComparison.OrdinalIgnoreCase);

    private static JsonObject CreateHookEntry(string command, string? matcher)
    {
        var entry = new JsonObject
        {
            ["hooks"] = new JsonArray
            {
                new JsonObject
                {
                    ["type"] = "command",
                    ["command"] = command
                }
            }
        };

        if (matcher is not null)
        {
            entry["matcher"] = matcher;
        }

        return entry;
    }

    private static void WriteSettingsSafely(string settingsPath, string settingsJson)
    {
        var directory = Path.GetDirectoryName(settingsPath);
        if (string.IsNullOrEmpty(directory))
        {
            directory = Directory.GetCurrentDirectory();
        }

        if (File.Exists(settingsPath))
        {
            File.Copy(settingsPath, settingsPath + ".bak", overwrite: true);
        }

        Directory.CreateDirectory(directory);
        var tempPath = Path.Combine(directory, $".{Path.GetFileName(settingsPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(tempPath, settingsJson, Encoding.UTF8);
            File.Move(tempPath, settingsPath, overwrite: true);
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    private static string GetUserProfile()
    {
        var userProfile = Environment.GetEnvironmentVariable("USERPROFILE");
        if (!string.IsNullOrWhiteSpace(userProfile))
        {
            return userProfile;
        }

        return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }
}

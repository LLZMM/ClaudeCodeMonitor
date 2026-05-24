namespace ClaudeCodeMonitor.Core;

using System.Text;

public static class HookModeRunner
{
    public static int Run(Stream input, TextWriter error, PortablePaths paths)
    {
        return Run(new StreamReader(input), error, paths);
    }

    public static int Run(TextReader input, TextWriter error, PortablePaths paths)
    {
        try
        {
            Directory.CreateDirectory(paths.LogsDirectory);

            try
            {
                var rawJson = input.ReadToEnd();
                if (string.IsNullOrWhiteSpace(rawJson))
                {
                    AppendLog(paths.HookLogPath, "Hook invoked with empty stdin.");
                    return 0;
                }

                AppendRawPayload(paths, rawJson);

                var snapshot = ClaudeHookEventInterpreter.TryMap(rawJson, DateTimeOffset.UtcNow);
                if (snapshot is null)
                {
                    AppendLog(paths.HookLogPath, "No status snapshot was produced for hook payload.");
                    return 0;
                }

                if (ShouldWriteStatus(paths.StatusFilePath, snapshot))
                {
                    MonitorStatusSerializer.WriteAtomic(paths.StatusFilePath, snapshot);
                    AppendLog(paths.HookLogPath, $"Mapped hook payload to {snapshot.Kind} for session {snapshot.SessionId}.");
                }
                else
                {
                    AppendLog(paths.HookLogPath, $"Ignored {snapshot.Kind} payload for session {snapshot.SessionId} because another session is active.");
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException)
            {
                var message = $"Hook mode failed: {ex}";
                AppendLog(paths.HookLogPath, message);
                TryWriteError(error, message);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException)
        {
            TryWriteError(error, $"Hook mode failed before processing payload: {ex.Message}");
        }

        return 0;
    }

    private static bool ShouldWriteStatus(string statusFilePath, MonitorStatusSnapshot snapshot)
    {
        if (snapshot.Kind != MonitorStatusKind.Idle)
        {
            return true;
        }

        if (!MonitorStatusSerializer.TryRead(statusFilePath, out var current) || current is null)
        {
            return true;
        }

        return current.SessionId == snapshot.SessionId || current.Kind == MonitorStatusKind.Idle;
    }

    private static void AppendLog(string path, string message)
    {
        try
        {
            var line = $"[{DateTimeOffset.UtcNow:O}] {message}{Environment.NewLine}";
            File.AppendAllText(path, line, Encoding.UTF8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
        }
    }

    private static void AppendRawPayload(PortablePaths paths, string rawJson)
    {
        try
        {
            Directory.CreateDirectory(paths.LogsDirectory);
            var escapedPayload = Convert.ToBase64String(Encoding.UTF8.GetBytes(rawJson));
            var line = $"{{\"timestamp\":\"{DateTimeOffset.UtcNow:O}\",\"payloadBase64\":\"{escapedPayload}\"}}{Environment.NewLine}";
            File.AppendAllText(Path.Combine(paths.LogsDirectory, "raw-hooks.jsonl"), line, Encoding.UTF8);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
        }
    }

    private static void TryWriteError(TextWriter error, string message)
    {
        try
        {
            error.WriteLine(message);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        {
        }
    }
}

namespace ClaudeCodeMonitor.Core;

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

public static class MonitorStatusSerializer
{
    private static readonly TimeSpan MoveRetryTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan MoveRetryDelay = TimeSpan.FromMilliseconds(25);

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
        Converters =
        {
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)
        }
    };

    public static string Serialize(MonitorStatusSnapshot snapshot)
        => JsonSerializer.Serialize(snapshot, Options);

    public static bool TryDeserialize(string json, out MonitorStatusSnapshot? snapshot)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!HasRequiredFields(document.RootElement))
            {
                snapshot = null;
                return false;
            }

            snapshot = document.Deserialize<MonitorStatusSnapshot>(Options);
            if (!IsValid(snapshot))
            {
                snapshot = null;
                return false;
            }

            return true;
        }
        catch (JsonException)
        {
            snapshot = null;
            return false;
        }
        catch (ArgumentException)
        {
            snapshot = null;
            return false;
        }
    }

    public static void WriteAtomic(string path, MonitorStatusSnapshot snapshot)
    {
        var directory = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(directory))
        {
            directory = Directory.GetCurrentDirectory();
        }

        Directory.CreateDirectory(directory);
        var tmpPath = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");

        try
        {
            File.WriteAllText(tmpPath, Serialize(snapshot), Encoding.UTF8);
            MoveWithRetry(tmpPath, path);
        }
        finally
        {
            if (File.Exists(tmpPath))
            {
                File.Delete(tmpPath);
            }
        }
    }

    private static void MoveWithRetry(string sourcePath, string destinationPath)
    {
        var deadline = DateTime.UtcNow + MoveRetryTimeout;
        while (true)
        {
            try
            {
                File.Move(sourcePath, destinationPath, true);
                return;
            }
            catch (IOException) when (DateTime.UtcNow < deadline)
            {
                Thread.Sleep(MoveRetryDelay);
            }
            catch (UnauthorizedAccessException) when (DateTime.UtcNow < deadline)
            {
                Thread.Sleep(MoveRetryDelay);
            }
        }
    }

    public static bool TryRead(string path, out MonitorStatusSnapshot? snapshot)
    {
        snapshot = null;

        try
        {
            if (!File.Exists(path))
            {
                return false;
            }

            return TryDeserialize(File.ReadAllText(path, Encoding.UTF8), out snapshot);
        }
        catch (IOException)
        {
            snapshot = null;
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            snapshot = null;
            return false;
        }
        catch (JsonException)
        {
            snapshot = null;
            return false;
        }
        catch (ArgumentException)
        {
            snapshot = null;
            return false;
        }
    }

    private static bool HasRequiredFields(JsonElement root)
        => root.ValueKind == JsonValueKind.Object
        && root.TryGetProperty("schemaVersion", out _)
        && root.TryGetProperty("sessionId", out _)
        && root.TryGetProperty("kind", out _)
        && root.TryGetProperty("updatedAtUtc", out _);

    private static bool IsValid(MonitorStatusSnapshot? snapshot)
        => snapshot is not null
        && snapshot.SchemaVersion == 1
        && !string.IsNullOrEmpty(snapshot.SessionId)
        && Enum.IsDefined(snapshot.Kind)
        && snapshot.UpdatedAtUtc != default;
}

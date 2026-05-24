using System.Text.Json;
using ClaudeCodeMonitor.Core;
using Xunit;

namespace ClaudeCodeMonitor.Core.Tests;

public sealed class MonitorStatusSerializerTests
{
    [Fact]
    public void RoundTripsSnapshot()
    {
        var snapshot = CreateSnapshot();

        var json = MonitorStatusSerializer.Serialize(snapshot);

        Assert.True(MonitorStatusSerializer.TryDeserialize(json, out var restored));
        Assert.Equal(snapshot, restored);
    }

    [Fact]
    public void SerializeWritesKindAsCamelCaseString()
    {
        var snapshot = CreateSnapshot(kind: MonitorStatusKind.WaitingPermission);

        var json = MonitorStatusSerializer.Serialize(snapshot);

        using var document = JsonDocument.Parse(json);
        var kind = document.RootElement.GetProperty("kind");
        Assert.Equal(JsonValueKind.String, kind.ValueKind);
        Assert.Equal("waitingPermission", kind.GetString());
    }

    [Fact]
    public void RejectsNumericEnumValues()
    {
        var json = """
            {
              "schemaVersion": 1,
              "sessionId": "session-1",
              "kind": 1,
              "updatedAtUtc": "2026-05-23T10:00:00+00:00"
            }
            """;

        Assert.False(MonitorStatusSerializer.TryDeserialize(json, out var restored));
        Assert.Null(restored);
    }

    [Theory]
    [InlineData(0, "session-1", "running", "2026-05-23T10:00:00+00:00")]
    [InlineData(1, "", "running", "2026-05-23T10:00:00+00:00")]
    [InlineData(1, null, "running", "2026-05-23T10:00:00+00:00")]
    [InlineData(1, "session-1", "running", "0001-01-01T00:00:00+00:00")]
    public void RejectsInvalidOrNullRequiredFields(int schemaVersion, string? sessionId, string kind, string updatedAtUtc)
    {
        var json = CreateJson(schemaVersion, sessionId, kind, updatedAtUtc);

        Assert.False(MonitorStatusSerializer.TryDeserialize(json, out var restored));
        Assert.Null(restored);
    }

    [Fact]
    public void RejectsMissingKind()
    {
        var json = """
            {
              "schemaVersion": 1,
              "sessionId": "session-1",
              "updatedAtUtc": "2026-05-23T10:00:00+00:00"
            }
            """;

        Assert.False(MonitorStatusSerializer.TryDeserialize(json, out var restored));
        Assert.Null(restored);
    }

    [Fact]
    public void RejectsInvalidEnumName()
    {
        var json = CreateJson(kind: "notAStatus");

        Assert.False(MonitorStatusSerializer.TryDeserialize(json, out var restored));
        Assert.Null(restored);
    }

    [Fact]
    public void RejectsMalformedJsonWithoutThrowing()
    {
        Assert.False(MonitorStatusSerializer.TryDeserialize("{ not json }", out var restored));
        Assert.Null(restored);
    }

    [Fact]
    public void TryReadReturnsFalseForMissingFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"cc-monitor-{Guid.NewGuid():N}", "claude-status.json");

        Assert.False(MonitorStatusSerializer.TryRead(path, out var restored));
        Assert.Null(restored);
    }

    [Fact]
    public void TryReadReturnsFalseForMalformedFile()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cc-monitor-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "claude-status.json");

        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, "{ not json }");

            Assert.False(MonitorStatusSerializer.TryRead(path, out var restored));
            Assert.Null(restored);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void WriteAtomicCreatesParentDirectoriesAndOverwritesExistingStatus()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cc-monitor-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "nested", "claude-status.json");
        var first = CreateSnapshot(detail: "first");
        var second = CreateSnapshot(kind: MonitorStatusKind.Idle, detail: "second");

        try
        {
            MonitorStatusSerializer.WriteAtomic(path, first);
            MonitorStatusSerializer.WriteAtomic(path, second);

            Assert.True(File.Exists(path));
            Assert.True(MonitorStatusSerializer.TryRead(path, out var restored));
            Assert.Equal(second, restored);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void WriteAtomicDoesNotUseFixedTempPath()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cc-monitor-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "claude-status.json");
        var fixedTempPath = path + ".tmp";
        const string staleTempContent = "stale temp file";
        var snapshot = CreateSnapshot();

        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(fixedTempPath, staleTempContent);

            MonitorStatusSerializer.WriteAtomic(path, snapshot);

            Assert.True(File.Exists(fixedTempPath));
            Assert.Equal(staleTempContent, File.ReadAllText(fixedTempPath));
            Assert.True(MonitorStatusSerializer.TryRead(path, out var restored));
            Assert.Equal(snapshot, restored);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void WriteAtomicWorksForFileNameInCurrentDirectory()
    {
        var originalDirectory = Directory.GetCurrentDirectory();
        var directory = Path.Combine(Path.GetTempPath(), $"cc-monitor-{Guid.NewGuid():N}");
        var fileName = "claude-status.json";
        var snapshot = CreateSnapshot();

        try
        {
            Directory.CreateDirectory(directory);
            Directory.SetCurrentDirectory(directory);

            MonitorStatusSerializer.WriteAtomic(fileName, snapshot);

            Assert.True(File.Exists(Path.Combine(directory, fileName)));
            Assert.True(MonitorStatusSerializer.TryRead(fileName, out var restored));
            Assert.Equal(snapshot, restored);
        }
        finally
        {
            Directory.SetCurrentDirectory(originalDirectory);
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task WriteAtomicWaitsWhenExistingStatusFileIsTemporarilyLocked()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cc-monitor-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "claude-status.json");
        var first = CreateSnapshot(detail: "first");
        var second = CreateSnapshot(kind: MonitorStatusKind.Idle, detail: "second");

        try
        {
            Directory.CreateDirectory(directory);
            MonitorStatusSerializer.WriteAtomic(path, first);
            using var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var writeTask = Task.Run(() => MonitorStatusSerializer.WriteAtomic(path, second));

            var earlyWinner = await Task.WhenAny(writeTask, Task.Delay(TimeSpan.FromMilliseconds(100)));
            Assert.NotSame(writeTask, earlyWinner);
            locked.Dispose();
            await writeTask.WaitAsync(TimeSpan.FromSeconds(2));
            Assert.True(MonitorStatusSerializer.TryRead(path, out var restored));
            Assert.Equal(second, restored);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static MonitorStatusSnapshot CreateSnapshot(
        string sessionId = "session-1",
        MonitorStatusKind kind = MonitorStatusKind.Running,
        string? projectPath = @"D:\Work",
        string? detail = "running")
        => new(
            SchemaVersion: 1,
            SessionId: sessionId,
            Kind: kind,
            UpdatedAtUtc: DateTimeOffset.Parse("2026-05-23T10:00:00Z"),
            ProjectPath: projectPath,
            Detail: detail);

    private static string CreateJson(
        int schemaVersion = 1,
        string? sessionId = "session-1",
        string kind = "running",
        string updatedAtUtc = "2026-05-23T10:00:00+00:00")
        => $$"""
            {
              "schemaVersion": {{schemaVersion}},
              "sessionId": {{JsonSerializer.Serialize(sessionId)}},
              "kind": "{{kind}}",
              "updatedAtUtc": "{{updatedAtUtc}}"
            }
            """;
}

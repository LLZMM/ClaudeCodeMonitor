namespace ClaudeCodeMonitor.Core;

using System.Text.Json;

public static class ClaudeHookEventInterpreter
{
    private static readonly string[] PermissionNotificationTerms =
    [
        "permission",
        "permissions",
        "allow",
        "approval",
        "approve",
        "confirm",
        "confirmation",
        "waiting",
        "permission prompt",
        "permission request",
        "批准",
        "权限",
        "确认",
        "等待",
        "授权"
    ];

    public static MonitorStatusSnapshot? TryMap(string rawJson, DateTimeOffset nowUtc)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(rawJson);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var kind = ResolveKind(root);
            if (kind is null)
            {
                return null;
            }

            return new MonitorStatusSnapshot(
                SchemaVersion: 1,
                SessionId: GetString(root, "session_id") ?? GetString(root, "sessionId") ?? "unknown",
                Kind: kind.Value,
                UpdatedAtUtc: nowUtc,
                ProjectPath: GetString(root, "cwd") ?? GetString(root, "projectPath"),
                Detail: GetString(root, "message") ?? GetString(root, "text") ?? GetString(root, "notification") ?? GetString(root, "body") ?? GetString(root, "title"));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static MonitorStatusKind? ResolveKind(JsonElement root)
    {
        if (IsWaitingPermission(root))
        {
            return MonitorStatusKind.WaitingPermission;
        }

        var eventName = GetString(root, "hook_event_name")
            ?? GetString(root, "hookEventName")
            ?? GetString(root, "event_name")
            ?? GetString(root, "eventName")
            ?? GetString(root, "event")
            ?? GetString(root, "type");
        if (eventName is null)
        {
            return null;
        }

        return eventName.ToLowerInvariant() switch
        {
            "sessionstart" or "session_start" or "start" => MonitorStatusKind.Running,
            "userpromptsubmit" or "user_prompt_submit" => MonitorStatusKind.Running,
            "pretooluse" or "tool_use" => MonitorStatusKind.Running,
            "stop" or "session_end" => MonitorStatusKind.Idle,
            "notification" when IsPermissionLikeNotification(root) => MonitorStatusKind.WaitingPermission,
            "notification" => MonitorStatusKind.Idle,
            _ => MonitorStatusKind.Running
        };
    }

    private static bool IsWaitingPermission(JsonElement root)
        => root.TryGetProperty("request", out var request)
        && request.ValueKind == JsonValueKind.Object
        && string.Equals(GetString(request, "subtype"), "can_use_tool", StringComparison.OrdinalIgnoreCase);

    private static bool IsPermissionLikeNotification(JsonElement root)
    {
        foreach (var propertyName in new[] { "message", "text", "notification", "body", "title" })
        {
            var value = GetString(root, propertyName);
            if (ContainsPermissionTerm(value))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsPermissionTerm(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return PermissionNotificationTerms.Any(term => value.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property) || property.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return property.GetString();
    }
}

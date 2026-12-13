using System.Net;
using System.Text.Json;

namespace Linkivi.Integrations.Checks;

/// <summary>
/// Reads the answer of a token address to a made-up code (ADR 0035): « invalid_grant » or any other complaint about the code means the
/// provider recognized the client; « invalid_client » and its equivalents mean it refused the client id or the secret.
/// </summary>
internal static class TokenAnswer
{
    /// <summary>The words of the providers for refused credentials (OAuth 2.0, GitHub, Slack).</summary>
    private static readonly HashSet<string> RefusedCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "invalid_client", "unauthorized_client", "incorrect_client_credentials", "invalid_client_id", "bad_client_secret",
    };

    public static CheckResult Read(HttpStatusCode status, string body)
    {
        JsonElement root;
        try
        {
            using var document = JsonDocument.Parse(body);
            root = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return status == HttpStatusCode.Unauthorized ? new(CheckOutcome.Refused, $"HTTP {(int)status}") : new(CheckOutcome.Unreachable, $"HTTP {(int)status}");
        }

        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("error", out var error))
        {
            return (int)status is >= 200 and < 300 ? new(CheckOutcome.Accepted, null) : new(CheckOutcome.Unreachable, $"HTTP {(int)status}");
        }

        return error.ValueKind == JsonValueKind.Object ? ReadGraphError(error) : ReadOAuthError(status, error.GetString() ?? "", Text(root, "error_description"));
    }

    private static CheckResult ReadOAuthError(HttpStatusCode status, string code, string? description)
    {
        var message = description is null ? code : $"{code}: {description}";
        return RefusedCodes.Contains(code) || status == HttpStatusCode.Unauthorized ? new(CheckOutcome.Refused, message) : new(CheckOutcome.Accepted, message);
    }

    /// <summary>Facebook's Graph API: code 101 or a message about the client means the application was refused.</summary>
    private static CheckResult ReadGraphError(JsonElement error)
    {
        var text = Text(error, "message") ?? "";
        var code = error.TryGetProperty("code", out var value) && value.ValueKind == JsonValueKind.Number ? value.GetInt32() : 0;
        var refused = code == 101 || text.Contains("client secret", StringComparison.OrdinalIgnoreCase) || text.Contains("client_id", StringComparison.OrdinalIgnoreCase);
        return new(refused ? CheckOutcome.Refused : CheckOutcome.Accepted, $"{code}: {text}");
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text ? text : null;
}

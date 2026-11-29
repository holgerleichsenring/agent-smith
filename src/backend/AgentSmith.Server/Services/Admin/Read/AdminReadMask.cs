using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using AgentSmith.Contracts.Runs;

namespace AgentSmith.Server.Services.Admin.Read;

/// <summary>
/// 2026-11-29-c7c2d: the one mask over every admin read — the assistant's and the series master's tools and the
/// /api/admin routes. Every configured credential value is replaced by <see cref="SecretMasker.ProviderPlaceholder"/>
/// before a read leaves the server. A route's JSON escapes only what JSON must, so a value carrying '+' or '&lt;'
/// stays the literal text the masker looks for.
/// </summary>
public sealed class AdminReadMask(SecretMasker masker)
{
    private static readonly JsonSerializerOptions RouteJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>The text with every configured credential value replaced.</summary>
    public string Apply(string text) => masker.Apply(text, SecretMasker.ProviderPlaceholder);

    /// <summary>A route's answer: the value as camelCase JSON, nulls left out, masked.</summary>
    public string Json(object value) => Apply(JsonSerializer.Serialize(value, RouteJson));
}

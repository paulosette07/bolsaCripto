using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

using BolsaMonitor.Core.Market;

namespace BolsaMonitor.Core.Api;

/// <summary>Sessão devolvida por `/api/app/auth/sign-in` e `/refresh`.</summary>
public sealed record RemoteSession(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset ExpiresAt,
    string? UserId,
    string? Email,
    string? FullName);

/// <summary>
/// Contrato de autenticação com o servidor do Bolsa Monitor.
///
/// Puro como o <see cref="ApiJson"/>: entra string, sai modelo. É o que permite
/// testar nomes de campo e nulos sem rede — e é o contrato que substituiu a
/// chave `anon` do Supabase no instalador.
/// </summary>
public static class AccountJson
{
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,

        // Sem escapar acento: o corpo é JSON de HTTP, não HTML. Mantém senha,
        // nome e nota legíveis em log e em teste.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>`{ email, password }` — a senha nunca é aparada.</summary>
    public static string BuildSignInBody(string email, string password) =>
        JsonSerializer.Serialize(new { email = email.Trim(), password }, WriteOptions);

    /// <summary>`{ refreshToken }`.</summary>
    public static string BuildRefreshBody(string refreshToken) =>
        JsonSerializer.Serialize(new { refreshToken }, WriteOptions);

    /// <summary>Corpo vazio para as rotas que só usam o token.</summary>
    public static string EmptyBody => "{}";

    /// <summary>
    /// Lê a sessão. Estoura <see cref="MarketDataException"/> quando o servidor
    /// responde algo que não dá para usar — mesma política dos demais parsers.
    /// </summary>
    public static RemoteSession ParseSession(string json)
    {
        var payload = Deserialize<SessionPayload>(json);

        if (string.IsNullOrWhiteSpace(payload.AccessToken) || string.IsNullOrWhiteSpace(payload.RefreshToken))
        {
            throw new MarketDataException(
                payload.Error ?? "O servidor não devolveu uma sessão válida. Entre novamente.");
        }

        var expiresAt = payload.ExpiresAt is > 0
            ? DateTimeOffset.FromUnixTimeSeconds(payload.ExpiresAt!.Value)
            : DateTimeOffset.UtcNow.AddHours(1);

        return new RemoteSession(
            payload.AccessToken!,
            payload.RefreshToken!,
            expiresAt,
            NullIfBlank(payload.User?.Id),
            NullIfBlank(payload.User?.Email),
            NullIfBlank(payload.User?.FullName));
    }

    /// <summary>`emailNotConfirmed` da resposta de erro (falso quando ausente).</summary>
    public static bool ReadEmailNotConfirmed(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);

            return document.RootElement.ValueKind == JsonValueKind.Object &&
                   document.RootElement.TryGetProperty("emailNotConfirmed", out var flag) &&
                   flag.ValueKind == JsonValueKind.True;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static T Deserialize<T>(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, ReadOptions)
                ?? throw new MarketDataException("O servidor devolveu uma resposta vazia.");
        }
        catch (JsonException exception)
        {
            throw new MarketDataException("O servidor devolveu um formato inesperado.", exception);
        }
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

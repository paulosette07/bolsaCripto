using System.Globalization;
using System.Text.Json;

using BolsaMonitor.Core.Email;
using BolsaMonitor.Core.Market;

namespace BolsaMonitor.Core.Api;

/// <summary>
/// Contrato JSON de `/api/app/smtp` e `/api/app/smtp/test`.
/// Puro (string ↔ modelo) para testar sem rede.
/// </summary>
public static class SmtpJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static string BuildSaveBody(SmtpSettingsUpdate update) =>
        JsonSerializer.Serialize(new
        {
            enabled = update.Enabled,
            host = update.Host.Trim(),
            port = update.Port,
            secure = update.Secure,
            username = update.Username.Trim(),
            password = string.IsNullOrEmpty(update.Password) ? null : update.Password,
            fromEmail = string.IsNullOrWhiteSpace(update.FromEmail) ? string.Empty : update.FromEmail.Trim(),
            recipientEmail = string.IsNullOrWhiteSpace(update.RecipientEmail) ? string.Empty : update.RecipientEmail.Trim()
        });

    public static SmtpSettingsSnapshot ParseSettings(string json)
    {
        var payload = Deserialize<SmtpResponsePayload>(json);
        var item = payload.Smtp;

        if (item is null)
        {
            return SmtpSettingsSnapshot.Empty;
        }

        return new SmtpSettingsSnapshot(
            Configured: item.Configured ?? false,
            Enabled: item.Enabled ?? false,
            Host: item.Host ?? string.Empty,
            Port: item.Port is >= 1 and <= 65535 ? item.Port.Value : 587,
            Secure: item.Secure ?? false,
            Username: item.Username ?? string.Empty,
            FromEmail: item.FromEmail ?? string.Empty,
            RecipientEmail: item.RecipientEmail ?? string.Empty,
            HasPassword: item.HasPassword ?? false,
            UpdatedAt: ParseTimestamp(item.UpdatedAt));
    }

    public static SmtpTestResult ParseTestResult(string json)
    {
        var payload = Deserialize<SmtpTestPayload>(json);
        var ok = payload.Ok == true;
        var message = ok
            ? (string.IsNullOrWhiteSpace(payload.Message) ? "E-mail de teste enviado." : payload.Message!)
            : (string.IsNullOrWhiteSpace(payload.Error) ? "Falha ao enviar o e-mail de teste." : payload.Error!);

        return new SmtpTestResult(ok, payload.To, message);
    }

    private static T Deserialize<T>(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, Options)
                ?? throw new MarketDataException("O servidor devolveu uma resposta vazia.");
        }
        catch (JsonException exception)
        {
            throw new MarketDataException("O servidor devolveu um formato inesperado.", exception);
        }
    }

    private static DateTimeOffset? ParseTimestamp(string? value) =>
        DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
            out var parsed)
            ? parsed
            : null;

    private sealed record SmtpResponsePayload(bool? Ok, SmtpPayload? Smtp, string? Error);

    private sealed record SmtpPayload(
        bool? Configured,
        bool? Enabled,
        string? Host,
        int? Port,
        bool? Secure,
        string? Username,
        string? FromEmail,
        string? RecipientEmail,
        bool? HasPassword,
        string? UpdatedAt);

    private sealed record SmtpTestPayload(bool? Ok, string? To, string? Message, string? Error);
}

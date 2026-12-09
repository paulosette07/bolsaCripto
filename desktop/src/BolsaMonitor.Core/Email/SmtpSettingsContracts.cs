using BolsaMonitor.Core.Data;
using BolsaMonitor.Core.Options;

namespace BolsaMonitor.Core.Email;

/// <summary>Estado público da configuração SMTP (nunca inclui a senha).</summary>
public sealed record SmtpSettingsSnapshot(
    bool Configured,
    bool Enabled,
    string Host,
    int Port,
    bool Secure,
    string Username,
    string FromEmail,
    string RecipientEmail,
    bool HasPassword,
    DateTimeOffset? UpdatedAt)
{
    public static SmtpSettingsSnapshot Empty => new(
        Configured: false,
        Enabled: false,
        Host: string.Empty,
        Port: 587,
        Secure: false,
        Username: string.Empty,
        FromEmail: string.Empty,
        RecipientEmail: string.Empty,
        HasPassword: false,
        UpdatedAt: null);
}

/// <summary>Dados enviados ao salvar ou testar SMTP. Senha vazia mantém a salva.</summary>
public sealed record SmtpSettingsUpdate(
    bool Enabled,
    string Host,
    int Port,
    bool Secure,
    string Username,
    string? Password,
    string? FromEmail,
    string? RecipientEmail);

/// <summary>Resultado do envio de e-mail de teste.</summary>
public sealed record SmtpTestResult(bool Success, string? Recipient, string Message);

/// <summary>Contrato de configuração SMTP por conta (hospedado, direto ou demo).</summary>
public interface ISmtpSettingsService
{
    Task<SmtpSettingsSnapshot> GetAsync(CancellationToken cancellationToken = default);

    Task<SmtpSettingsSnapshot> SaveAsync(SmtpSettingsUpdate update, CancellationToken cancellationToken = default);

    Task<SmtpSettingsSnapshot> DeleteAsync(CancellationToken cancellationToken = default);

    Task<SmtpTestResult> TestAsync(SmtpSettingsUpdate? overrideSettings = null, CancellationToken cancellationToken = default);
}

/// <summary>
/// Implementação local para o modo direto (sem servidor hospedado): atualiza
/// `AppOptions` em memória e envia o teste pelo próprio `SmtpEmailSender`.
/// </summary>
public sealed class DirectSmtpSettingsService : ISmtpSettingsService
{
    private readonly AppOptions _options;
    private readonly ISessionService _session;
    private bool _enabled;
    private string _recipientEmail = string.Empty;
    private DateTimeOffset? _updatedAt;

    public DirectSmtpSettingsService(AppOptions options, ISessionService session)
    {
        _options = options;
        _session = session;
        _enabled = options.IsSmtpConfigured;
    }

    public Task<SmtpSettingsSnapshot> GetAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(BuildSnapshot());

    public Task<SmtpSettingsSnapshot> SaveAsync(
        SmtpSettingsUpdate update,
        CancellationToken cancellationToken = default)
    {
        var host = update.Host.Trim();
        var user = update.Username.Trim();
        var password = string.IsNullOrEmpty(update.Password) ? _options.SmtpPassword : update.Password;

        if (host.Length == 0 || user.Length == 0 || string.IsNullOrEmpty(password))
        {
            throw new InvalidOperationException("Informe servidor SMTP, usuário e senha.");
        }

        if (update.Port is < 1 or > 65535)
        {
            throw new InvalidOperationException("A porta SMTP deve estar entre 1 e 65535.");
        }

        _options.SmtpHost = host;
        _options.SmtpPort = update.Port;
        _options.SmtpSecure = update.Secure;
        _options.SmtpUser = user;
        _options.SmtpPassword = password;
        _options.SmtpFrom = update.FromEmail?.Trim() ?? string.Empty;
        _recipientEmail = update.RecipientEmail?.Trim() ?? string.Empty;
        _enabled = update.Enabled;
        _updatedAt = DateTimeOffset.UtcNow;

        return Task.FromResult(BuildSnapshot());
    }

    public Task<SmtpSettingsSnapshot> DeleteAsync(CancellationToken cancellationToken = default)
    {
        _options.SmtpHost = string.Empty;
        _options.SmtpPort = 587;
        _options.SmtpSecure = false;
        _options.SmtpUser = string.Empty;
        _options.SmtpPassword = string.Empty;
        _options.SmtpFrom = string.Empty;
        _recipientEmail = string.Empty;
        _enabled = false;
        _updatedAt = null;

        return Task.FromResult(SmtpSettingsSnapshot.Empty);
    }

    public async Task<SmtpTestResult> TestAsync(
        SmtpSettingsUpdate? overrideSettings = null,
        CancellationToken cancellationToken = default)
    {
        var effective = new AppOptions
        {
            SmtpHost = overrideSettings?.Host.Trim() is { Length: > 0 } h ? h : _options.SmtpHost,
            SmtpPort = overrideSettings is { Port: >= 1 and <= 65535 } ? overrideSettings.Port : _options.SmtpPort,
            SmtpSecure = overrideSettings?.Secure ?? _options.SmtpSecure,
            SmtpUser = overrideSettings?.Username.Trim() is { Length: > 0 } u ? u : _options.SmtpUser,
            SmtpPassword = !string.IsNullOrEmpty(overrideSettings?.Password) ? overrideSettings.Password : _options.SmtpPassword,
            SmtpFrom = overrideSettings?.FromEmail ?? _options.SmtpFrom
        };

        var recipient = overrideSettings?.RecipientEmail?.Trim() is { Length: > 0 } r
            ? r
            : (_recipientEmail.Length > 0 ? _recipientEmail : _session.Email ?? string.Empty);

        if (string.IsNullOrWhiteSpace(recipient))
        {
            return new SmtpTestResult(false, null, "Informe um e-mail de destino para o teste.");
        }

        var sender = new SmtpEmailSender(effective);
        var result = await sender
            .SendAsync(
                new EmailMessage(
                    recipient,
                    "Teste de SMTP — Bolsa Monitor",
                    "<p>Seu servidor SMTP está funcionando no Bolsa Monitor.</p>",
                    "Seu servidor SMTP está funcionando no Bolsa Monitor."),
                cancellationToken)
            .ConfigureAwait(false);

        return result.Success
            ? new SmtpTestResult(true, recipient, $"E-mail de teste enviado para {recipient}.")
            : new SmtpTestResult(false, recipient, result.Error ?? "Falha ao enviar o e-mail de teste.");
    }

    private SmtpSettingsSnapshot BuildSnapshot() => new(
        Configured: _options.IsSmtpConfigured,
        Enabled: _options.IsSmtpConfigured && _enabled,
        Host: _options.SmtpHost,
        Port: _options.SmtpPort > 0 ? _options.SmtpPort : 587,
        Secure: _options.SmtpSecure,
        Username: _options.SmtpUser,
        FromEmail: _options.SmtpFrom,
        RecipientEmail: _recipientEmail,
        HasPassword: !string.IsNullOrEmpty(_options.SmtpPassword),
        UpdatedAt: _updatedAt);
}

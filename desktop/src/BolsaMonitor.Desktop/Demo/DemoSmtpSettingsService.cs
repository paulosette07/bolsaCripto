using BolsaMonitor.Core.Email;

namespace BolsaMonitor.Desktop.Demo;

/// <summary>Configuração SMTP em memória para o modo demonstração (`--demo`).</summary>
public sealed class DemoSmtpSettingsService : ISmtpSettingsService
{
    private SmtpSettingsSnapshot _current = SmtpSettingsSnapshot.Empty;

    public Task<SmtpSettingsSnapshot> GetAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(_current);

    public Task<SmtpSettingsSnapshot> SaveAsync(
        SmtpSettingsUpdate update,
        CancellationToken cancellationToken = default)
    {
        var host = update.Host.Trim();
        var user = update.Username.Trim();
        var hasPassword = !string.IsNullOrEmpty(update.Password) || _current.HasPassword;

        if (host.Length == 0 || user.Length == 0 || !hasPassword)
        {
            throw new InvalidOperationException("Informe servidor SMTP, usuário e senha.");
        }

        if (update.Port is < 1 or > 65535)
        {
            throw new InvalidOperationException("A porta SMTP deve estar entre 1 e 65535.");
        }

        _current = new SmtpSettingsSnapshot(
            Configured: true,
            Enabled: update.Enabled,
            Host: host,
            Port: update.Port,
            Secure: update.Secure,
            Username: user,
            FromEmail: update.FromEmail?.Trim() ?? string.Empty,
            RecipientEmail: update.RecipientEmail?.Trim() ?? string.Empty,
            HasPassword: true,
            UpdatedAt: DateTimeOffset.UtcNow);

        return Task.FromResult(_current);
    }

    public Task<SmtpSettingsSnapshot> DeleteAsync(CancellationToken cancellationToken = default)
    {
        _current = SmtpSettingsSnapshot.Empty;

        return Task.FromResult(_current);
    }

    public Task<SmtpTestResult> TestAsync(
        SmtpSettingsUpdate? overrideSettings = null,
        CancellationToken cancellationToken = default)
    {
        var host = overrideSettings?.Host.Trim() is { Length: > 0 } h ? h : _current.Host;
        var recipient = overrideSettings?.RecipientEmail?.Trim() is { Length: > 0 } r
            ? r
            : (_current.RecipientEmail.Length > 0 ? _current.RecipientEmail : "demo@bolsamonitor.app");

        if (string.IsNullOrWhiteSpace(host))
        {
            return Task.FromResult(new SmtpTestResult(false, null, "Informe o servidor SMTP para testar."));
        }

        return Task.FromResult(new SmtpTestResult(
            true,
            recipient,
            $"[Demo] Envio simulado via {host} para {recipient}."));
    }
}

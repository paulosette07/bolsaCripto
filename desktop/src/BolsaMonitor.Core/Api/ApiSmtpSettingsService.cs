using BolsaMonitor.Core.Email;

namespace BolsaMonitor.Core.Api;

/// <summary>Configuração SMTP no modo hospedado, via `/api/app/smtp`.</summary>
public sealed class ApiSmtpSettingsService : ISmtpSettingsService
{
    private const string Path = "/api/app/smtp";
    private const string TestPath = "/api/app/smtp/test";

    private readonly ApiClient _api;

    public ApiSmtpSettingsService(ApiClient api)
    {
        _api = api;
    }

    public async Task<SmtpSettingsSnapshot> GetAsync(CancellationToken cancellationToken = default)
    {
        var json = await _api.GetAsync(Path, cancellationToken).ConfigureAwait(false);

        return SmtpJson.ParseSettings(json);
    }

    public async Task<SmtpSettingsSnapshot> SaveAsync(
        SmtpSettingsUpdate update,
        CancellationToken cancellationToken = default)
    {
        var body = SmtpJson.BuildSaveBody(update);
        var json = await _api.PutAsync(Path, body, cancellationToken).ConfigureAwait(false);

        return SmtpJson.ParseSettings(json);
    }

    public async Task<SmtpSettingsSnapshot> DeleteAsync(CancellationToken cancellationToken = default)
    {
        var json = await _api.DeleteAsync(Path, cancellationToken).ConfigureAwait(false);

        return SmtpJson.ParseSettings(json);
    }

    public async Task<SmtpTestResult> TestAsync(
        SmtpSettingsUpdate? overrideSettings = null,
        CancellationToken cancellationToken = default)
    {
        var body = overrideSettings is null ? "{}" : SmtpJson.BuildSaveBody(overrideSettings);
        var json = await _api.PostAsync(TestPath, body, cancellationToken).ConfigureAwait(false);

        return SmtpJson.ParseTestResult(json);
    }
}

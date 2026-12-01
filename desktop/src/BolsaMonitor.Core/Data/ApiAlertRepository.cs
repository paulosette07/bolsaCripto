using BolsaMonitor.Core.Api;
using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Data;

/// <summary>
/// Alertas no **modo hospedado**: o CRUD vai para `/api/app/alerts`.
///
/// As operações de *claim* (`TryClaimAsync`, `ReleaseClaimAsync`,
/// `RecordCheckedPriceAsync`, `InsertEventAsync`) existem na interface para o
/// modo direto e para o modo demonstração, onde é o próprio app que cota e
/// envia o e-mail. No modo hospedado essa rodada é do servidor
/// (`POST /api/app/alerts/check`), então chamá-las aqui seria sinal de erro de
/// montagem — por isso elas falham alto em vez de fingir sucesso.
/// </summary>
public sealed class ApiAlertRepository : IAlertRepository
{
    private const string Path = "/api/app/alerts";
    private const string EventsPath = "/api/app/alerts/events";

    private readonly ApiClient _client;

    public ApiAlertRepository(ApiClient client)
    {
        _client = client;
    }

    public async Task<IReadOnlyList<PriceAlertRow>> ListAsync(CancellationToken cancellationToken = default)
    {
        var json = await _client.GetAsync(Path, cancellationToken).ConfigureAwait(false);

        return RowsJson.ParseAlerts(json);
    }

    public async Task<IReadOnlyList<PriceAlertRow>> ListActiveAsync(CancellationToken cancellationToken = default)
    {
        var json = await _client.GetAsync($"{Path}?active=1", cancellationToken).ConfigureAwait(false);

        return RowsJson.ParseAlerts(json);
    }

    public async Task<PriceAlertRow> CreateAsync(
        string ticker,
        AssetType assetType,
        string? cryptoId,
        string condition,
        decimal targetPrice,
        int cooldownMinutes,
        CancellationToken cancellationToken = default)
    {
        var body = RowsJson.BuildAlertBody(ticker, assetType, cryptoId, condition, targetPrice, cooldownMinutes);
        var json = await _client.PostAsync(Path, body, cancellationToken).ConfigureAwait(false);

        return RowsJson.ParseSavedAlert(json);
    }

    public Task SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken = default) =>
        _client.PatchAsync($"{Path}/{id}", RowsJson.BuildActiveBody(isActive), cancellationToken);

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        _client.DeleteAsync($"{Path}/{id}", cancellationToken);

    public Task<bool> TryClaimAsync(
        Guid alertId,
        DateTimeOffset cutoff,
        CancellationToken cancellationToken = default) =>
        throw HostedModeOnly();

    public Task ReleaseClaimAsync(
        Guid alertId,
        DateTimeOffset? previousValue,
        CancellationToken cancellationToken = default) =>
        throw HostedModeOnly();

    public Task RecordCheckedPriceAsync(
        Guid alertId,
        decimal price,
        CancellationToken cancellationToken = default) =>
        throw HostedModeOnly();

    public Task InsertEventAsync(AlertEventRow alertEvent, CancellationToken cancellationToken = default) =>
        throw HostedModeOnly();

    public async Task<IReadOnlyList<AlertEventRow>> ListEventsAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        var json = await _client
            .GetAsync($"{EventsPath}?limit={limit}", cancellationToken)
            .ConfigureAwait(false);

        return RowsJson.ParseAlertEvents(json);
    }

    private static InvalidOperationException HostedModeOnly() =>
        new("No modo hospedado a verificação de alertas é feita pelo servidor. " +
            "Estas operações só existem no modo direto e no modo demonstração.");
}

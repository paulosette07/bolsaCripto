using BolsaMonitor.Core.Api;
using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Data;

/// <summary>
/// Carteira no **modo hospedado**: as operações viram chamadas a
/// `/api/app/portfolio`, que é quem fala com o Supabase.
///
/// Substitui o <see cref="PortfolioRepository"/> (que usa o SDK do Supabase)
/// exatamente para o instalador não precisar carregar a URL nem a chave do
/// projeto. O contrato com as ViewModels é o mesmo: mesmas linhas, mesmas
/// exceções com mensagem de tela.
/// </summary>
public sealed class ApiPortfolioRepository : IPortfolioRepository
{
    private const string Path = "/api/app/portfolio";

    private readonly ApiClient _client;

    public ApiPortfolioRepository(ApiClient client)
    {
        _client = client;
    }

    public async Task<IReadOnlyList<PortfolioRow>> ListAsync(CancellationToken cancellationToken = default)
    {
        var json = await _client.GetAsync(Path, cancellationToken).ConfigureAwait(false);

        return RowsJson.ParsePositions(json);
    }

    public async Task<PortfolioRow?> FindAsync(
        string ticker,
        AssetType assetType,
        CancellationToken cancellationToken = default)
    {
        var normalized = ticker.Trim().ToUpperInvariant();
        var dbType = assetType.ToDbValue();
        var positions = await ListAsync(cancellationToken).ConfigureAwait(false);

        return positions.FirstOrDefault(row =>
            string.Equals(row.Ticker, normalized, StringComparison.Ordinal) &&
            string.Equals(row.AssetType, dbType, StringComparison.Ordinal));
    }

    public async Task<PortfolioRow> InsertAsync(
        string ticker,
        AssetType assetType,
        string? cryptoId,
        decimal quantity,
        decimal? avgPrice,
        string? notes,
        CancellationToken cancellationToken = default)
    {
        var body = RowsJson.BuildPositionBody(ticker, assetType, cryptoId, quantity, avgPrice, notes);
        var json = await _client.PostAsync(Path, body, cancellationToken).ConfigureAwait(false);

        return RowsJson.ParseSavedPosition(json);
    }

    public Task UpdateAsync(
        Guid id,
        decimal quantity,
        decimal? avgPrice,
        CancellationToken cancellationToken = default) =>
        _client.PatchAsync(
            $"{Path}/{id}",
            RowsJson.BuildPositionUpdateBody(quantity, avgPrice),
            cancellationToken);

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        _client.DeleteAsync($"{Path}/{id}", cancellationToken);
}

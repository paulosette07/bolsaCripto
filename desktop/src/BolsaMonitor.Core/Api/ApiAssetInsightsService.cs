using System.Globalization;

using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Api;

/// <summary>
/// Modo hospedado: consulta <c>GET /api/app/asset-insights</c> no servidor do
/// Bolsa Monitor com o token do usuário. Falhas viram nulo para nunca derrubar
/// a cotação principal.
/// </summary>
public sealed class ApiAssetInsightsService : IAssetInsightsService
{
    private readonly ApiClient _api;

    public ApiAssetInsightsService(ApiClient api)
    {
        _api = api;
    }

    public async Task<AssetInsights?> GetAsync(
        AssetRef asset,
        DisplayCurrency currency,
        decimal? currentPrice,
        string? assetName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(asset.Ticker))
        {
            return null;
        }

        var path =
            $"/api/app/asset-insights?ticker={Uri.EscapeDataString(asset.Ticker.Trim().ToUpperInvariant())}" +
            $"&type={asset.AssetType.ToDbValue()}" +
            $"&currency={currency.ToCode()}";

        if (!string.IsNullOrWhiteSpace(asset.CryptoId))
        {
            path += "&cryptoId=" + Uri.EscapeDataString(asset.CryptoId.Trim());
        }

        if (!string.IsNullOrWhiteSpace(assetName))
        {
            path += "&name=" + Uri.EscapeDataString(assetName.Trim());
        }

        if (currentPrice is > 0m)
        {
            path += "&price=" + currentPrice.Value.ToString(CultureInfo.InvariantCulture);
        }

        try
        {
            var json = await _api.GetAsync(path, cancellationToken).ConfigureAwait(false);

            return AssetInsightsJson.Parse(json);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return null;
        }
    }
}

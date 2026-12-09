using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Market;

/// <summary>
/// Busca indicadores fundamentalistas/tokenomics, consenso de analistas/sentimento
/// e notícias específicas de um ativo. Separado de <see cref="IMarketService"/> para
/// nunca derrubar a cotação ou o gráfico caso uma fonte secundária falhe.
/// </summary>
public interface IAssetInsightsService
{
    Task<AssetInsights?> GetAsync(
        AssetRef asset,
        DisplayCurrency currency,
        decimal? currentPrice,
        string? assetName,
        CancellationToken cancellationToken = default);
}

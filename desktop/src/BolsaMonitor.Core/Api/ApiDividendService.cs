using System.Globalization;

using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Api;

/// <summary>
/// Proventos no modo hospedado: pede a ficha pronta a
/// <c>GET /api/app/dividends</c>, autenticado com o token do usuário.
///
/// É o par de <see cref="ApiMarketService"/>: o executável distribuído não
/// consulta o Yahoo, apenas o servidor do Bolsa Monitor. Qualquer falha (rota
/// fora, ativo sem proventos, rede) vira nulo — a ficha de dividendos é
/// acessório e não pode derrubar a cotação.
/// </summary>
public sealed class ApiDividendService : IDividendService
{
    private readonly ApiClient _api;

    public ApiDividendService(ApiClient api)
    {
        _api = api;
    }

    public async Task<DividendMetrics?> GetAsync(
        string ticker,
        decimal? priceInBrl,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(ticker))
        {
            return null;
        }

        var path = $"/api/app/dividends?ticker={Uri.EscapeDataString(ticker.Trim().ToUpperInvariant())}";

        // O yield é calculado sobre o preço em reais; sem ele o servidor devolve
        // a ficha com dividendYield nulo em vez de inventar um número.
        if (priceInBrl is > 0m)
        {
            path += "&price=" + priceInBrl.Value.ToString(CultureInfo.InvariantCulture);
        }

        try
        {
            var json = await _api.GetAsync(path, cancellationToken).ConfigureAwait(false);

            return ApiJson.ParseDividend(json);
        }
        catch (MarketDataException)
        {
            return null;
        }
    }
}

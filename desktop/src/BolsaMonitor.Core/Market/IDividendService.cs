using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Market;

/// <summary>
/// Proventos de um papel da B3.
///
/// Interface própria (em vez de um método em <see cref="IMarketService"/>) por
/// causa do modo hospedado: cotações vêm de <c>/api/app/quotes</c> e proventos
/// de <c>/api/app/dividends</c>, e as duas rotas falham de forma independente.
/// Uma ficha de dividendos fora do ar não pode derrubar a cotação.
///
/// `null` significa "não foi possível agora" — a tela mostra a ficha vazia e o
/// resto do Mercado continua funcionando.
/// </summary>
public interface IDividendService
{
    /// <summary>
    /// Métricas dos últimos 12 meses.
    /// </summary>
    /// <param name="ticker">Código do papel (ex.: <c>PETR4</c>).</param>
    /// <param name="priceInBrl">
    /// Preço atual em reais, usado no dividend yield. Provento da B3 é pago em
    /// reais: o yield nunca é calculado sobre a cotação em dólar.
    /// </param>
    Task<DividendMetrics?> GetAsync(
        string ticker,
        decimal? priceInBrl,
        CancellationToken cancellationToken = default);
}

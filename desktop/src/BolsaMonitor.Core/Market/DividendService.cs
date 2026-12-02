using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Market;

/// <summary>
/// Proventos no modo direto: consulta o Yahoo e aplica a matemática pura de
/// <see cref="DividendCalculator"/>.
///
/// Falha de rede vira nulo — a ficha de proventos some e o Mercado continua com
/// cotação e gráfico. É a mesma postura de getDividendMetrics na web.
/// </summary>
public sealed class DividendService : IDividendService
{
    private readonly YahooDividendClient _client;

    public DividendService(YahooDividendClient client)
    {
        _client = client;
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

        try
        {
            var payments = await _client
                .GetDividendsAsync(ticker, cancellationToken)
                .ConfigureAwait(false);

            return DividendCalculator.Compute(ticker, payments, priceInBrl);
        }
        catch (Exception exception) when (
            exception is MarketDataException or HttpRequestException or TaskCanceledException)
        {
            return null;
        }
    }
}

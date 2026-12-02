using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Desktop.Demo;

/// <summary>
/// Proventos fictícios do modo demonstração, sem rede.
///
/// Os pagamentos são gerados com datas relativas a hoje e cadência fixa por
/// ativo, então a ficha mostra números coerentes (yield, periodicidade e
/// projeção de renda) em qualquer execução.
/// </summary>
public sealed class DemoDividendService : IDividendService
{
    /// <summary>Cripto não paga dividendo; só papéis da B3 têm ficha.</summary>
    private static readonly Dictionary<string, (decimal Amount, int IntervalDays)> Catalog =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["PETR4"] = (1.85m, 90),
            ["VALE3"] = (2.40m, 90),
            ["ITUB4"] = (0.42m, 30),
            ["BBDC4"] = (0.28m, 30),
            ["HGLG11"] = (1.10m, 30),
            ["MXRF11"] = (0.10m, 30)
        };

    public Task<DividendMetrics?> GetAsync(
        string ticker,
        decimal? priceInBrl,
        CancellationToken cancellationToken = default)
    {
        var code = ticker.Trim().ToUpperInvariant();

        if (!Catalog.TryGetValue(code, out var paper))
        {
            return Task.FromResult<DividendMetrics?>(null);
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        var payments = new List<DividendPayment>();
        var occurrences = 420 / paper.IntervalDays;

        for (var index = 0; index < occurrences; index++)
        {
            payments.Add(new DividendPayment(
                today.AddDays(-index * paper.IntervalDays),
                paper.Amount));
        }

        return Task.FromResult<DividendMetrics?>(
            DividendCalculator.Compute(code, payments, priceInBrl, today));
    }
}

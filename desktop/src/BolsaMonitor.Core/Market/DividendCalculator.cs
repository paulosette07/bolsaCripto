using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Market;

/// <summary>
/// Matemática dos proventos, sem I/O — o mesmo comportamento de
/// `computeDividendMetrics` em `web/lib/market/fundamentals.ts`.
///
/// Pura de propósito: dá para testar cada regra (janela de 12 meses, inferência
/// de periodicidade, yield, projeção de renda) sem tocar na rede, e as duas
/// interfaces contam a mesma história a partir do mesmo histórico.
/// </summary>
public static class DividendCalculator
{
    /// <summary>Janela de análise: 12 meses de 30 dias, como na web.</summary>
    private const int HistoryMonths = 12;
    private const int DaysPerMonth = 30;

    /// <summary>
    /// Pagamentos no mesmo dia (bonificação + dividendo) não formam intervalo;
    /// abaixo disso a diferença é ruído, não cadência.
    /// </summary>
    private const double MinimumGapDays = 5d;

    /// <summary>Quantos intervalos entram na mediana e na média.</summary>
    private const int IntervalSampleSize = 8;

    /// <summary>
    /// Métricas a partir dos eventos crus.
    /// </summary>
    /// <param name="ticker">Código do papel, para o rótulo.</param>
    /// <param name="events">Pagamentos conhecidos, em qualquer ordem.</param>
    /// <param name="priceInBrl">Preço atual em reais; `null` deixa o yield nulo.</param>
    /// <param name="today">Data de referência (injetável para os testes).</param>
    public static DividendMetrics Compute(
        string ticker,
        IEnumerable<DividendPayment>? events,
        decimal? priceInBrl,
        DateOnly? today = null)
    {
        var reference = today ?? DateOnly.FromDateTime(DateTime.Today);
        var sorted = (events ?? Array.Empty<DividendPayment>())
            .Where(payment => payment.Amount > 0m)
            .OrderByDescending(payment => payment.Date)
            .ToList();

        if (sorted.Count == 0)
        {
            return DividendMetrics.Empty(ticker);
        }

        var cutoff = reference.AddDays(-(HistoryMonths * DaysPerMonth));

        var lastTwelveMonths = sorted.Where(payment => payment.Date >= cutoff).ToList();
        var trailingTwelveMonths = lastTwelveMonths.Sum(payment => payment.Amount);

        var intervals = BuildIntervals(sorted);

        // Sem pagamento na janela não há cadência a inferir: o ativo pode ter
        // pagado no passado, e dizer "trimestral" seria inventar.
        var frequency = lastTwelveMonths.Count == 0
            ? DividendFrequency.None
            : InferFrequency(intervals.Take(IntervalSampleSize));

        var lastPayment = sorted[0];
        var averageIntervalDays = intervals.Count > 0
            ? intervals.Take(IntervalSampleSize).Average()
            : (double?)null;

        var estimatedNextPayment = averageIntervalDays is { } gap
            ? lastPayment.Date.AddDays((int)Math.Round(gap))
            : (DateOnly?)null;

        var dividendYield = priceInBrl is > 0m && trailingTwelveMonths > 0m
            ? (trailingTwelveMonths / priceInBrl.Value) * 100m
            : (decimal?)null;

        return new DividendMetrics(
            ticker.Trim().ToUpperInvariant(),
            trailingTwelveMonths,
            dividendYield,
            lastTwelveMonths.Count,
            frequency,
            lastTwelveMonths.Count > 0 ? trailingTwelveMonths / lastTwelveMonths.Count : null,
            lastPayment,
            estimatedNextPayment,
            sorted.Take(IntervalSampleSize).ToList(),
            true);
    }

    /// <summary>Periodicidade a partir do intervalo mediano entre pagamentos, em dias.</summary>
    public static DividendFrequency InferFrequency(IEnumerable<double> intervalsInDays)
    {
        var intervals = intervalsInDays.Where(gap => gap > 0d).OrderBy(gap => gap).ToList();

        if (intervals.Count == 0)
        {
            return DividendFrequency.None;
        }

        var median = intervals[intervals.Count / 2];

        if (median <= 0d || double.IsNaN(median) || double.IsInfinity(median))
        {
            return DividendFrequency.Irregular;
        }

        return median switch
        {
            <= 45d => DividendFrequency.Monthly,
            <= 110d => DividendFrequency.Quarterly,
            <= 200d => DividendFrequency.Semiannual,
            <= 400d => DividendFrequency.Annual,
            _ => DividendFrequency.Irregular
        };
    }

    /// <summary>
    /// Quanto o ativo pagaria por cota em 12 meses, projetando o ritmo atual.
    ///
    /// Irregular cai para o total efetivamente pago: extrapolar um intervalo que
    /// não existe seria adivinhação.
    /// </summary>
    public static decimal? ProjectAnnualDividend(DividendMetrics? metrics)
    {
        if (metrics is null)
        {
            return null;
        }

        var perYear = metrics.Frequency.PaymentsPerYear();

        if (perYear is null || metrics.AveragePayment is null)
        {
            return metrics.TrailingTwelveMonths > 0m ? metrics.TrailingTwelveMonths : null;
        }

        return metrics.AveragePayment.Value * perYear.Value;
    }

    /// <summary>Intervalos em dias entre pagamentos consecutivos, do mais recente ao mais antigo.</summary>
    private static List<double> BuildIntervals(IReadOnlyList<DividendPayment> sortedDescending)
    {
        var intervals = new List<double>(Math.Max(sortedDescending.Count - 1, 0));

        for (var index = 0; index < sortedDescending.Count - 1; index++)
        {
            var current = sortedDescending[index];
            var previous = sortedDescending[index + 1];
            var gapDays = Math.Abs(current.Date.DayNumber - previous.Date.DayNumber);

            if (gapDays >= MinimumGapDays)
            {
                intervals.Add(gapDays);
            }
        }

        return intervals;
    }
}

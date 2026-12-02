namespace BolsaMonitor.Core.Models;

/// <summary>
/// Periodicidade dos proventos, inferida do intervalo entre pagamentos.
///
/// A fonte (Yahoo) informa as datas e os valores, nunca a cadência — então ela
/// é deduzida. Espelha `DividendFrequency` de `web/lib/market/fundamentals.ts`
/// para que as duas interfaces contem a mesma história.
/// </summary>
public enum DividendFrequency
{
    Monthly,
    Quarterly,
    Semiannual,
    Annual,
    Irregular,
    None
}

/// <summary>Um provento pago: data ex-dividendo e valor por cota (em reais).</summary>
public sealed record DividendPayment(DateOnly Date, decimal Amount);

/// <summary>
/// Proventos dos últimos 12 meses, prontos para a ficha do ativo.
///
/// Tudo em reais, mesmo quando a cotação está em dólar: provento da B3 é pago
/// em reais, e converter o yield inventaria um número que ninguém recebe.
/// </summary>
public sealed record DividendMetrics(
    string Ticker,
    /// <summary>Soma dos proventos dos últimos 12 meses, por cota.</summary>
    decimal TrailingTwelveMonths,
    /// <summary>Yield de 12 meses em % sobre o preço atual. `null` sem preço.</summary>
    decimal? DividendYield,
    /// <summary>Quantos pagamentos ocorreram nos últimos 12 meses.</summary>
    int PaymentsLastYear,
    DividendFrequency Frequency,
    /// <summary>Média por pagamento nos últimos 12 meses.</summary>
    decimal? AveragePayment,
    DividendPayment? LastPayment,
    /// <summary>Data estimada do próximo provento (último + intervalo médio).</summary>
    DateOnly? EstimatedNextPayment,
    /// <summary>Pagamentos, do mais recente para o mais antigo.</summary>
    IReadOnlyList<DividendPayment> History,
    /// <summary>`false` quando o ativo não pagou nada na janela analisada.</summary>
    bool HasDividends)
{
    public static DividendMetrics Empty(string ticker) =>
        new(ticker.ToUpperInvariant(), 0m, null, 0, DividendFrequency.None, null, null, null,
            Array.Empty<DividendPayment>(), false);
}

/// <summary>Textos pt-BR da periodicidade, usados na ficha e nos testes.</summary>
public static class DividendFrequencyLabels
{
    /// <summary>Rótulo curto: "Trimestral".</summary>
    public static string Label(this DividendFrequency frequency) => frequency switch
    {
        DividendFrequency.Monthly => "Mensal",
        DividendFrequency.Quarterly => "Trimestral",
        DividendFrequency.Semiannual => "Semestral",
        DividendFrequency.Annual => "Anual",
        DividendFrequency.Irregular => "Irregular",
        _ => "Sem proventos"
    };

    /// <summary>Frase completa: "paga a cada três meses".</summary>
    public static string Description(this DividendFrequency frequency) => frequency switch
    {
        DividendFrequency.Monthly => "paga todo mês",
        DividendFrequency.Quarterly => "paga a cada três meses",
        DividendFrequency.Semiannual => "paga a cada seis meses",
        DividendFrequency.Annual => "paga uma vez por ano",
        DividendFrequency.Irregular => "intervalo irregular entre pagamentos",
        _ => "não distribuiu proventos no período"
    };

    /// <summary>Quantos pagamentos por ano o ritmo implica; `null` quando irregular.</summary>
    public static int? PaymentsPerYear(this DividendFrequency frequency) => frequency switch
    {
        DividendFrequency.Monthly => 12,
        DividendFrequency.Quarterly => 4,
        DividendFrequency.Semiannual => 2,
        DividendFrequency.Annual => 1,
        _ => null
    };
}

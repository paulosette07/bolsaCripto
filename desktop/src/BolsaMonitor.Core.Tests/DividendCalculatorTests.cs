using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Models;
using BolsaMonitor.Core.Preferences;

namespace BolsaMonitor.Core.Tests;

/// <summary>
/// Proventos e preferência de moeda: as duas regras novas que a web já tinha e
/// o desktop passou a ter. Datas são injetadas para o teste não depender do dia
/// em que roda.
/// </summary>
public sealed class DividendCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 6, 1);

    private static DividendPayment Payment(string isoDate, decimal amount) =>
        new(DateOnly.Parse(isoDate, System.Globalization.CultureInfo.InvariantCulture), amount);

    [Fact]
    public void Compute_SomaApenasOsUltimosDozeMeses()
    {
        var events = new[]
        {
            Payment("2026-05-10", 1.00m),
            Payment("2026-02-10", 1.00m),
            Payment("2025-11-10", 1.00m),
            Payment("2025-08-10", 1.00m),
            // Fora da janela de 360 dias: não entra no total de 12 meses.
            Payment("2024-12-01", 5.00m)
        };

        var metrics = DividendCalculator.Compute("PETR4", events, priceInBrl: 40m, Today);

        Assert.True(metrics.HasDividends);
        Assert.Equal(4m, metrics.TrailingTwelveMonths);
        Assert.Equal(4, metrics.PaymentsLastYear);
        Assert.Equal(1m, metrics.AveragePayment!.Value);
    }

    [Fact]
    public void Compute_DividendYieldUsaOPrecoEmReais()
    {
        var events = new[]
        {
            Payment("2026-05-10", 2.00m),
            Payment("2026-02-10", 2.00m)
        };

        var metrics = DividendCalculator.Compute("PETR4", events, priceInBrl: 40m, Today);

        // 4,00 de provento sobre 40,00 de preço = 10%
        Assert.Equal(10m, metrics.DividendYield);
    }

    [Fact]
    public void Compute_SemPreco_NaoInventaYield()
    {
        var events = new[] { Payment("2026-05-10", 2.00m) };

        var metrics = DividendCalculator.Compute("PETR4", events, priceInBrl: null, Today);

        Assert.Null(metrics.DividendYield);
        Assert.Equal(2m, metrics.TrailingTwelveMonths);
    }

    [Fact]
    public void Compute_IntervaloMensal_ViraPeriodicidadeMensal()
    {
        var events = new[]
        {
            Payment("2026-05-10", 0.30m),
            Payment("2026-04-10", 0.30m),
            Payment("2026-03-10", 0.30m),
            Payment("2026-02-10", 0.30m)
        };

        var metrics = DividendCalculator.Compute("HGLG11", events, 160m, Today);

        Assert.Equal(DividendFrequency.Monthly, metrics.Frequency);
        Assert.Equal("Mensal", metrics.Frequency.Label());
    }

    [Fact]
    public void Compute_IntervaloTrimestral_ViraPeriodicidadeTrimestral()
    {
        var events = new[]
        {
            Payment("2026-05-10", 1.20m),
            Payment("2026-02-10", 1.20m),
            Payment("2025-11-10", 1.20m),
            Payment("2025-08-10", 1.20m)
        };

        var metrics = DividendCalculator.Compute("PETR4", events, 40m, Today);

        Assert.Equal(DividendFrequency.Quarterly, metrics.Frequency);
        Assert.Equal(1.20m, metrics.AveragePayment!.Value);
    }

    [Fact]
    public void Compute_SemPagamentoNaJanela_NaoTemPeriodicidade()
    {
        var events = new[] { Payment("2023-05-10", 1.00m) };

        var metrics = DividendCalculator.Compute("XPTO3", events, 10m, Today);

        Assert.True(metrics.HasDividends);
        Assert.Equal(0m, metrics.TrailingTwelveMonths);
        Assert.Equal(DividendFrequency.None, metrics.Frequency);
        Assert.Null(metrics.DividendYield);
    }

    [Fact]
    public void Compute_SemEventos_DevolveFichaVazia()
    {
        var metrics = DividendCalculator.Compute("VALE3", Array.Empty<DividendPayment>(), 60m, Today);

        Assert.False(metrics.HasDividends);
        Assert.Equal(DividendFrequency.None, metrics.Frequency);
        Assert.Empty(metrics.History);
    }

    [Fact]
    public void ProjectAnnualDividend_UsaOCadenciaDaPeriodicidade()
    {
        var events = new[]
        {
            Payment("2026-05-10", 1.20m),
            Payment("2026-02-10", 1.20m),
            Payment("2025-11-10", 1.20m),
            Payment("2025-08-10", 1.20m)
        };

        var metrics = DividendCalculator.Compute("PETR4", events, 40m, Today);
        var annual = DividendCalculator.ProjectAnnualDividend(metrics);

        // Média 1,20 × 4 pagamentos por ano = 4,80
        Assert.Equal(4.80m, annual);
    }

    [Fact]
    public void InferFrequency_MedianaDefineACadencia()
    {
        Assert.Equal(DividendFrequency.Monthly, DividendCalculator.InferFrequency(new[] { 30d, 31d }));
        Assert.Equal(DividendFrequency.Quarterly, DividendCalculator.InferFrequency(new[] { 90d, 92d }));
        Assert.Equal(DividendFrequency.Semiannual, DividendCalculator.InferFrequency(new[] { 180d }));
        Assert.Equal(DividendFrequency.Annual, DividendCalculator.InferFrequency(new[] { 365d }));
        Assert.Equal(DividendFrequency.Irregular, DividendCalculator.InferFrequency(new[] { 700d }));
    }
}

/// <summary>
/// A preferência de moeda é gravada em disco por conta. O teste usa um arquivo
/// temporário para não tocar no perfil do usuário que roda a suíte.
/// </summary>
public sealed class PreferencesStoreTests : IDisposable
{
    private readonly string _filePath = Path.Combine(
        Path.GetTempPath(),
        $"bolsamonitor-prefs-{Guid.NewGuid():N}.json");

    [Fact]
    public void GetCurrency_SemArquivo_DevolveReal()
    {
        var store = new PreferencesStore(_filePath);

        Assert.Equal(DisplayCurrency.Brl, store.GetCurrency("ana@exemplo.com"));
    }

    [Fact]
    public void SetCurrency_SobreviveAUmaNovaInstancia()
    {
        new PreferencesStore(_filePath).SetCurrency("ana@exemplo.com", DisplayCurrency.Usd);

        // Instância nova simula reabrir o app.
        Assert.Equal(DisplayCurrency.Usd, new PreferencesStore(_filePath).GetCurrency("ana@exemplo.com"));
    }

    [Fact]
    public void GetCurrency_EhPorConta()
    {
        var store = new PreferencesStore(_filePath);
        store.SetCurrency("ana@exemplo.com", DisplayCurrency.Usd);

        Assert.Equal(DisplayCurrency.Brl, store.GetCurrency("bruno@exemplo.com"));
        Assert.Equal(DisplayCurrency.Usd, store.GetCurrency("ANA@exemplo.com"));
    }

    [Fact]
    public void SetCurrency_ArquivoCorrompido_NaoEstoura()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        File.WriteAllText(_filePath, "{ isto não é json }");

        var store = new PreferencesStore(_filePath);

        Assert.Equal(DisplayCurrency.Brl, store.GetCurrency("ana@exemplo.com"));

        store.SetCurrency("ana@exemplo.com", DisplayCurrency.Usd);

        Assert.Equal(DisplayCurrency.Usd, store.GetCurrency("ana@exemplo.com"));
    }

    public void Dispose()
    {
        if (File.Exists(_filePath))
        {
            File.Delete(_filePath);
        }
    }
}

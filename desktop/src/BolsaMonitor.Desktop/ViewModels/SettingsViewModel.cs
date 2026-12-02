using System.Collections.ObjectModel;

using BolsaMonitor.Core.Formatting;
using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Models;
using BolsaMonitor.Core.Preferences;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BolsaMonitor.Desktop.ViewModels;

/// <summary>Opção do seletor de moeda em Configurações.</summary>
public sealed partial class CurrencyPreferenceOption : ObservableObject
{
    public CurrencyPreferenceOption(DisplayCurrency currency, string title, string description)
    {
        Currency = currency;
        Title = title;
        Description = description;
    }

    public DisplayCurrency Currency { get; }

    public string Title { get; }

    public string Description { get; }

    /// <summary>"R$" / "US$" — desenhado no selo da opção.</summary>
    public string Symbol => Currency.ToSymbol();

    [ObservableProperty]
    private bool _isSelected;
}

/// <summary>
/// Configurações — a tela que faltava para ficar em pé com a web.
///
/// Três informações, na mesma ordem da página `/configuracoes`:
///
///  1. **moeda da cripto**: a escolha grava em <see cref="DisplayCurrencyPreference"/>
///     e vale imediatamente em Mercado, Painel e Carteira;
///  2. **câmbio**: a taxa que as conversões usam, com fonte e data de referência;
///  3. **como as moedas funcionam**: o que muda e o que nunca muda.
///
/// A B3 não é afetada por nada aqui — ações e FIIs seguem em reais.
/// </summary>
public sealed partial class SettingsViewModel : PageViewModel
{
    private readonly DisplayCurrencyPreference _preference;
    private readonly IUsdRateService _usdRate;

    public SettingsViewModel(DisplayCurrencyPreference preference, IUsdRateService usdRate)
    {
        _preference = preference;
        _usdRate = usdRate;

        CurrencyOptions = new ObservableCollection<CurrencyPreferenceOption>
        {
            new(
                DisplayCurrency.Brl,
                "Real",
                "Cripto em reais, como no mercado brasileiro. Preço, posição e patrimônio de cripto aparecem em R$."),
            new(
                DisplayCurrency.Usd,
                "Dólar",
                "Cripto em dólares, a moeda nativa das exchanges. O custo em reais é convertido pela PTAX na leitura.")
        };

        foreach (var option in CurrencyOptions)
        {
            option.IsSelected = option.Currency == _preference.Currency;
        }
    }

    public override string Title => "Configurações";

    public override string Subtitle =>
        "Cripto em real ou dólar. Ações e FIIs ficam sempre em reais, como na B3.";

    public ObservableCollection<CurrencyPreferenceOption> CurrencyOptions { get; }

    /// <summary>Moeda em uso, para o selo do cabeçalho.</summary>
    [ObservableProperty]
    private string _currentCurrencyLabel = "Real";

    [ObservableProperty]
    private string _fxRateText = "—";

    [ObservableProperty]
    private string _fxSourceText = "indisponível";

    [ObservableProperty]
    private string _fxReferenceText = "—";

    [ObservableProperty]
    private string _fxExampleText = "Com a cripto em reais não há conversão de câmbio.";

    [ObservableProperty]
    private string? _savedMessage;

    /// <summary>Intervalo do refresh automático, igual ao das outras telas.</summary>
    public string RefreshCadenceText =>
        "Painel, Mercado e Carteira recarregam as cotações quando você toca em Atualizar ou ao voltar para a aba.";

    public override Task LoadAsync(CancellationToken cancellationToken = default) =>
        RunGuardedAsync(async () =>
        {
            Select(_preference.Currency);

            // O câmbio só interessa quando a cripto está em dólar: em reais não
            // há conversão acontecendo em lugar nenhum.
            if (_preference.Currency != DisplayCurrency.Usd)
            {
                FxRateText = "—";
                FxSourceText = "não se aplica (cripto em reais)";
                FxReferenceText = "—";
                FxExampleText = "Com a cripto em reais não há conversão de câmbio; escolha dólar para ver a taxa aplicada.";

                return;
            }

            var snapshot = await _usdRate.GetAsync(cancellationToken).ConfigureAwait(true);

            if (snapshot is null)
            {
                FxRateText = "—";
                FxSourceText = "indisponível";
                FxReferenceText = "—";
                FxExampleText = "Sem taxa disponível, os valores continuam na moeda original — nunca inventamos um câmbio.";

                return;
            }

            FxRateText = BrlFormat.Currency(snapshot.Rate);
            FxSourceText = DescribeSource(snapshot.Source);
            FxReferenceText = snapshot.ReferenceDate is { } date
                ? date.ToString("dd/MM/yyyy", BrlFormat.Culture)
                : "—";
            FxExampleText = $"Com a taxa atual, US$ 100,00 ≈ {BrlFormat.Currency(snapshot.Rate * 100m)}.";
        });

    /// <summary>Clique numa das duas opções de moeda.</summary>
    [RelayCommand]
    private async Task ChooseCurrencyAsync(CurrencyPreferenceOption? option)
    {
        if (option is null || option.Currency == _preference.Currency)
        {
            Select(option?.Currency ?? _preference.Currency);

            return;
        }

        _preference.Set(option.Currency);
        SavedMessage = option.Currency == DisplayCurrency.Usd
            ? "Cripto agora é exibida em dólares."
            : "Cripto agora é exibida em reais.";

        await LoadAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    private void Select(DisplayCurrency currency)
    {
        CurrentCurrencyLabel = currency.ToDisplayLabel();

        foreach (var option in CurrencyOptions)
        {
            option.IsSelected = option.Currency == currency;
        }
    }

    private static string DescribeSource(string? source) => source?.Trim().ToLowerInvariant() switch
    {
        "bcb" => "Banco Central (PTAX)",
        "yahoo" => "Yahoo Finance",
        "api" => "servidor do Bolsa Monitor",
        null or "" => "indisponível",
        _ => source!
    };
}

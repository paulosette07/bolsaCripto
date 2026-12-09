using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;

using BolsaMonitor.Core.Data;
using BolsaMonitor.Core.Formatting;
using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Models;
using BolsaMonitor.Core.Portfolio;
using BolsaMonitor.Core.Preferences;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BolsaMonitor.Desktop.ViewModels;

/// <summary>
/// Carteira: resumo por tipo de ativo, tabela de posições, edição e cadastro.
///
/// Cadastrar um ativo já existente soma a quantidade e recalcula o preço médio
/// ponderado — o comportamento de uma compra adicional, não de um duplicado.
///
/// Os dois grupos nunca são somados num único número: B3 em reais, cripto na
/// moeda escolhida em Configurações. Só a barra de alocação compara os dois, e
/// ela converte a cripto para reais com o câmbio do dia.
/// </summary>
public sealed partial class PortfolioViewModel : PageViewModel
{
    private readonly IPortfolioRepository _portfolio;
    private readonly IMarketService _market;
    private readonly IUsdRateService _usdRate;
    private readonly DisplayCurrencyPreference _preference;
    private string? _selectedCryptoId;

    public PortfolioViewModel(
        IPortfolioRepository portfolio,
        IMarketService market,
        IUsdRateService usdRate,
        DisplayCurrencyPreference preference)
    {
        _portfolio = portfolio;
        _market = market;
        _usdRate = usdRate;
        _preference = preference;
        _selectedAssetType = AssetTypeOptions[0];
        TickerSearch = new AssetSearchViewModel(_market, OnAssetSuggested, () => _selectedCryptoId = null);
    }

    public AssetSearchViewModel TickerSearch { get; }

    public override string Title => "Carteira";

    public override string Subtitle => "Quantidade exata de cotas e frações, com valor de mercado atualizado.";

    public ObservableCollection<PositionView> Positions { get; } = new();

    public ObservableCollection<AssetTypeOption> AssetTypeOptions { get; } = new()
    {
        new AssetTypeOption(AssetType.Stock, "Bolsa (ação / FII)", "PETR4"),
        new AssetTypeOption(AssetType.Crypto, "Criptomoeda", "BTC")
    };

    // ---- resumo por grupo ----

    [ObservableProperty]
    private string _stocksValueText = BrlFormat.Currency(0m);

    [ObservableProperty]
    private string _stocksValueHint = "Nenhuma ação ou FII na carteira";

    [ObservableProperty]
    private string _cryptoValueText = BrlFormat.Currency(0m);

    [ObservableProperty]
    private string _cryptoValueHint = "Nenhuma cripto na carteira";

    [ObservableProperty]
    private string _stocksProfitText = BrlFormat.SignedCurrency(0m);

    [ObservableProperty]
    private decimal _stocksProfitTone;

    [ObservableProperty]
    private string _stocksProfitHint = "Sem ativos da B3";

    [ObservableProperty]
    private string _cryptoProfitText = BrlFormat.SignedCurrency(0m);

    [ObservableProperty]
    private decimal _cryptoProfitTone;

    [ObservableProperty]
    private string _cryptoProfitHint = "Sem cripto na carteira";

    [ObservableProperty]
    private string _allocationText = "0,00% / 0,00%";

    [ObservableProperty]
    private GridLength _stockBarWidth = new(1, GridUnitType.Star);

    [ObservableProperty]
    private GridLength _cryptoBarWidth = new(1, GridUnitType.Star);

    [ObservableProperty]
    private double _stockShare;

    [ObservableProperty]
    private double _cryptoShare;

    [ObservableProperty]
    private int _missingQuotesCount;

    // ---- formulário de cadastro ----

    [ObservableProperty]
    private AssetTypeOption _selectedAssetType;

    [ObservableProperty]
    private string _newQuantity = string.Empty;

    [ObservableProperty]
    private string _newAvgPrice = string.Empty;

    [ObservableProperty]
    private string _newNotes = string.Empty;

    [ObservableProperty]
    private string? _formMessage;

    [ObservableProperty]
    private bool _formSucceeded;

    // ---- edição de uma posição existente ----

    /// <summary>Posição aberta no painel de edição; nulo esconde o painel.</summary>
    [ObservableProperty]
    private PositionView? _editingPosition;

    [ObservableProperty]
    private string _editQuantity = string.Empty;

    [ObservableProperty]
    private string _editAvgPrice = string.Empty;

    [ObservableProperty]
    private string? _editMessage;

    public bool HasPositions => Positions.Count > 0;

    public bool IsEditing => EditingPosition is not null;

    partial void OnEditingPositionChanged(PositionView? value) => OnPropertyChanged(nameof(IsEditing));

    public string QuantityHint => SelectedAssetType.Type == AssetType.Crypto
        ? "Aceita frações: 0,035"
        : "Número de cotas: 100";

    partial void OnSelectedAssetTypeChanged(AssetTypeOption value)
    {
        if (value.Type == AssetType.Stock)
        {
            _selectedCryptoId = null;
        }

        OnPropertyChanged(nameof(QuantityHint));
    }

    private void OnAssetSuggested(AssetSearchResult result)
    {
        var option = AssetTypeOptions.FirstOrDefault(item => item.Type == result.AssetType);

        if (option is not null)
        {
            SelectedAssetType = option;
        }

        _selectedCryptoId = result.CryptoId;
    }

    public override Task LoadAsync(CancellationToken cancellationToken = default) =>
        RunGuardedAsync(() => LoadDataAsync(cancellationToken));

    private async Task LoadDataAsync(CancellationToken cancellationToken)
    {
        var rows = await _portfolio.ListAsync(cancellationToken).ConfigureAwait(true);

        // A cripto segue a moeda de Configurações; ações e FIIs ficam em reais.
        var currency = _preference.Currency;

        var quotes = rows.Count > 0
            ? await _market.GetQuoteMapAsync(
                    rows.Select(row => new AssetRef(row.Ticker, AssetTypeExtensions.FromDbValue(row.AssetType), row.CryptoId)),
                    currency,
                    cancellationToken)
                .ConfigureAwait(true)
            : new Dictionary<string, Quote>();

        var positions = PortfolioCalculator.Build(rows, quotes, currency);

        // A barra de alocação compara grupos de moedas diferentes, então
        // precisa do câmbio. Sem taxa, a cripto entra pelo valor original.
        decimal? usdBrl = null;

        if (currency == DisplayCurrency.Usd && positions.Any(position => position.AssetType == AssetType.Crypto))
        {
            try
            {
                usdBrl = (await _usdRate.GetAsync(cancellationToken).ConfigureAwait(true))?.Rate;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                usdBrl = null;
            }
        }

        var summary = PortfolioCalculator.Summarize(positions, usdBrl);

        Positions.Clear();

        foreach (var position in positions)
        {
            Positions.Add(position);
        }

        OnPropertyChanged(nameof(HasPositions));

        // A recarga automática troca a lista inteira de objetos. Se o painel
        // de edição estava aberto, ele apontaria para um item que não está
        // mais na coleção: reancoramos pelo id, sem tocar no que o usuário
        // já digitou — os campos são propriedades próprias, não do item.
        if (EditingPosition is { } editing &&
            Positions.FirstOrDefault(position => position.Id == editing.Id) is { } refreshed)
        {
            EditingPosition = refreshed;
        }

        MissingQuotesCount = summary.MissingQuotesCount;

        ApplyGroups(summary);

        var totalBrl = summary.TotalValueBrl;
        StockShare = totalBrl > 0m ? (double)(summary.StockValueBrl / totalBrl) * 100d : 0d;
        CryptoShare = totalBrl > 0m ? (double)(summary.CryptoValueBrl / totalBrl) * 100d : 0d;

        // A barra usa colunas em estrela: proporção exata, inclusive com 0%.
        StockBarWidth = new GridLength(Math.Max(StockShare, 0d), GridUnitType.Star);
        CryptoBarWidth = new GridLength(Math.Max(CryptoShare, 0d), GridUnitType.Star);

        AllocationText = $"{BrlFormat.PercentPlain((decimal)StockShare)} / {BrlFormat.PercentPlain((decimal)CryptoShare)}";
    }

    /// <summary>Quatro cartões: patrimônio e resultado de cada grupo, na moeda do grupo.</summary>
    private void ApplyGroups(PortfolioSummary summary)
    {
        var stocks = summary.Stocks;
        var crypto = summary.Crypto;

        StocksValueText = BrlFormat.Currency(stocks.TotalValue, DisplayCurrency.Brl);
        StocksValueHint = stocks.PositionsCount == 0
            ? "Nenhuma ação ou FII na carteira"
            : $"Custo: {BrlFormat.Currency(stocks.TotalCost, DisplayCurrency.Brl)}";

        CryptoValueText = BrlFormat.Currency(crypto.TotalValue, crypto.Currency);
        CryptoValueHint = crypto.PositionsCount == 0
            ? "Nenhuma cripto na carteira"
            : $"Custo: {BrlFormat.Currency(crypto.TotalCost, crypto.Currency)}";

        StocksProfitText = BrlFormat.SignedCurrency(stocks.TotalProfit, DisplayCurrency.Brl);
        StocksProfitTone = stocks.TotalProfit;
        StocksProfitHint = stocks.TotalProfitPercent is { } stockPercent
            ? $"{BrlFormat.Percent(stockPercent)} sobre o custo"
            : stocks.PositionsCount == 0
                ? "Sem ativos da B3"
                : "Informe o preço médio para calcular";

        CryptoProfitText = BrlFormat.SignedCurrency(crypto.TotalProfit, crypto.Currency);
        CryptoProfitTone = crypto.TotalProfit;
        CryptoProfitHint = crypto.TotalProfitPercent is { } cryptoPercent
            ? $"{BrlFormat.Percent(cryptoPercent)} sobre o custo"
            : crypto.PositionsCount == 0
                ? "Sem cripto na carteira"
                : "Informe o preço médio para calcular";
    }

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    /// <summary>Abre o painel de edição com a quantidade e o preço médio atuais.</summary>
    [RelayCommand]
    private void EditPosition(PositionView? position)
    {
        if (position is null)
        {
            return;
        }

        EditMessage = null;
        EditQuantity = FormatPlain(position.Quantity);
        EditAvgPrice = position.AvgPrice is { } avg ? FormatPlain(avg) : string.Empty;
        EditingPosition = position;
    }

    [RelayCommand]
    private void CancelEdit()
    {
        EditingPosition = null;
        EditMessage = null;
        EditQuantity = string.Empty;
        EditAvgPrice = string.Empty;
    }

    /// <summary>Grava quantidade e preço médio da posição aberta.</summary>
    [RelayCommand]
    private async Task SaveEditAsync()
    {
        var position = EditingPosition;

        if (position is null)
        {
            return;
        }

        EditMessage = null;

        if (!BrlFormat.TryParseDecimal(EditQuantity, out var quantity) || quantity <= 0m)
        {
            EditMessage = "A quantidade precisa ser um número maior que zero.";

            return;
        }

        decimal? avgPrice = null;

        if (!string.IsNullOrWhiteSpace(EditAvgPrice))
        {
            if (!BrlFormat.TryParseDecimal(EditAvgPrice, out var parsedPrice) || parsedPrice < 0m)
            {
                EditMessage = "Preço médio inválido.";

                return;
            }

            avgPrice = parsedPrice;
        }

        await RunGuardedAsync(async () =>
        {
            await _portfolio.UpdateAsync(position.Id, quantity, avgPrice, CancellationToken.None).ConfigureAwait(true);

            EditingPosition = null;
            await LoadDataAsync(CancellationToken.None).ConfigureAwait(true);
        }).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task DeletePositionAsync(PositionView? position)
    {
        if (position is null)
        {
            return;
        }

        await RunGuardedAsync(async () =>
        {
            await _portfolio.DeleteAsync(position.Id, CancellationToken.None).ConfigureAwait(true);

            if (EditingPosition?.Id == position.Id)
            {
                CancelEdit();
            }

            await LoadDataAsync(CancellationToken.None).ConfigureAwait(true);
        }).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task AddPositionAsync()
    {
        FormMessage = null;
        FormSucceeded = false;

        var ticker = TickerSearch.Query.Trim().ToUpperInvariant();

        if (ticker.Length == 0)
        {
            FormMessage = "Informe o código do ativo (ex: PETR4, BTC).";

            return;
        }

        if (!BrlFormat.TryParseDecimal(NewQuantity, out var quantity) || quantity <= 0m)
        {
            FormMessage = "A quantidade precisa ser um número maior que zero.";

            return;
        }

        decimal? avgPrice = null;

        if (!string.IsNullOrWhiteSpace(NewAvgPrice))
        {
            if (!BrlFormat.TryParseDecimal(NewAvgPrice, out var parsedPrice) || parsedPrice < 0m)
            {
                FormMessage = "Preço médio inválido.";

                return;
            }

            avgPrice = parsedPrice;
        }

        await RunGuardedAsync(async () =>
        {
            var assetType = SelectedAssetType.Type;
            var asset = await _market
                .ResolveAssetAsync(new AssetRef(ticker, assetType, _selectedCryptoId), CancellationToken.None)
                .ConfigureAwait(true);

            var quote = await _market.GetSingleQuoteAsync(asset, CancellationToken.None).ConfigureAwait(true);

            if (quote is null)
            {
                FormMessage = $"Não encontramos \"{ticker}\" {(assetType == AssetType.Crypto ? "entre as criptomoedas" : "na B3")}.";

                return;
            }

            if (assetType == AssetType.Crypto && string.IsNullOrWhiteSpace(asset.CryptoId))
            {
                FormMessage = "Não foi possível identificar essa criptomoeda. Verifique o código.";

                return;
            }

            var existing = await _portfolio
                .FindAsync(asset.Ticker, assetType, CancellationToken.None)
                .ConfigureAwait(true);

            if (existing is null)
            {
                await _portfolio
                    .InsertAsync(asset.Ticker, assetType, asset.CryptoId, quantity, avgPrice, NewNotes, CancellationToken.None)
                    .ConfigureAwait(true);

                FormMessage = $"{asset.Ticker} adicionado à carteira.";
            }
            else
            {
                var (mergedQuantity, mergedAvgPrice) = PortfolioCalculator.Merge(
                    existing.Quantity,
                    existing.AvgPrice,
                    quantity,
                    avgPrice);

                await _portfolio
                    .UpdateAsync(existing.Id, mergedQuantity, mergedAvgPrice, CancellationToken.None)
                    .ConfigureAwait(true);

                FormMessage =
                    $"Posição atualizada: agora você tem {BrlFormat.Quantity(mergedQuantity)} de {asset.Ticker}.";
            }

            FormSucceeded = true;
            TickerSearch.SetQuerySilently(string.Empty);
            _selectedCryptoId = null;
            NewQuantity = string.Empty;
            NewAvgPrice = string.Empty;
            NewNotes = string.Empty;

            await LoadDataAsync(CancellationToken.None).ConfigureAwait(true);
        }).ConfigureAwait(true);
    }

    [RelayCommand]
    private void ClearForm()
    {
        TickerSearch.SetQuerySilently(string.Empty);
        _selectedCryptoId = null;
        NewQuantity = string.Empty;
        NewAvgPrice = string.Empty;
        NewNotes = string.Empty;
        FormMessage = null;
        FormSucceeded = false;
    }

    /// <summary>Quantidade e preço para os campos: sem zeros à direita, com vírgula.</summary>
    public static string FormatQuantity(decimal value) => FormatPlain(value);

    private static string FormatPlain(decimal value) =>
        value.ToString("0.########", CultureInfo.GetCultureInfo("pt-BR"));
}

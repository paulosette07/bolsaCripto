using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net.Http;

using BolsaMonitor.Core.Data;
using BolsaMonitor.Core.Formatting;
using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Models;
using BolsaMonitor.Core.News;
using BolsaMonitor.Core.Portfolio;
using BolsaMonitor.Core.Preferences;
using BolsaMonitor.Desktop.Charts;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BolsaMonitor.Desktop.ViewModels;

/// <summary>
/// Painel inicial: patrimônio, resultado, gráfico do maior ativo e atalhos.
///
/// A "posição em destaque" é a de maior valor de mercado — é o ativo que o
/// usuário provavelmente quer ver primeiro. Sem carteira, cai para PETR4 para
/// que o gráfico nunca apareça vazio.
/// </summary>
public sealed partial class DashboardViewModel : PageViewModel
{
    private static readonly AssetRef FallbackAsset = new("PETR4", AssetType.Stock, null);

    private static readonly AssetRef[] Watchlist =
    {
        new("PETR4", AssetType.Stock, null),
        new("VALE3", AssetType.Stock, null),
        new("ITUB4", AssetType.Stock, null),
        new("HGLG11", AssetType.Stock, null),
        new("BTC", AssetType.Crypto, "bitcoin"),
        new("ETH", AssetType.Crypto, "ethereum")
    };

    private readonly IPortfolioRepository _portfolio;
    private readonly IAlertRepository _alerts;
    private readonly IMarketService _market;
    private readonly IMacroService _macro;
    private readonly INewsService _news;
    private readonly DisplayCurrencyPreference _preference;
    private readonly Dictionary<NewsScope, IReadOnlyList<NewsItemView>> _newsCache = new();

    public DashboardViewModel(
        IPortfolioRepository portfolio,
        IAlertRepository alerts,
        IMarketService market,
        IMacroService macro,
        INewsService news,
        DisplayCurrencyPreference preference)
    {
        _portfolio = portfolio;
        _alerts = alerts;
        _market = market;
        _macro = macro;
        _news = news;
        _preference = preference;
    }

    public override string Title => "Painel";

    /// <summary>
    /// Resumo do topo, como na web: quantos ativos, quantos sem cotação, quantos
    /// alertas e em que moeda a cripto está. A B3 é sempre em reais.
    /// </summary>
    public override string Subtitle =>
        $"{PositionsCount} {(PositionsCount == 1 ? "ativo na carteira" : "ativos na carteira")}" +
        $"{(MissingQuotesCount > 0 ? $" · {MissingQuotesCount} sem cotação" : string.Empty)}" +
        $"{(ActiveAlertsCount > 0 ? $" · {ActiveAlertsCount} alertas ativos" : string.Empty)}" +
        $" · B3 em reais, cripto em {(_preference.Currency == DisplayCurrency.Usd ? "dólares" : "reais")}.";

    public ObservableCollection<PositionView> TopPositions { get; } = new();

    public ObservableCollection<WatchlistItem> WatchlistItems { get; } = new();

    public ObservableCollection<MacroCardItem> MacroItems { get; } = new();

    public ObservableCollection<MacroRateItem> RateItems { get; } = new();

    public ObservableCollection<NewsItemView> NewsItems { get; } = new();

    [ObservableProperty]
    private bool _hasMacro;

    [ObservableProperty]
    private bool _hasNews;

    /// <summary>Recorte de notícias aberto (`brasil`, `economia` ou `mundo`).</summary>
    [ObservableProperty]
    private string _selectedNewsScope = "brasil";

    [ObservableProperty]
    private string _totalValueText = BrlFormat.Currency(0m);

    [ObservableProperty]
    private string _dayChangeText = BrlFormat.SignedCurrency(0m);

    [ObservableProperty]
    private decimal _dayChangePercent;

    [ObservableProperty]
    private string _profitText = BrlFormat.SignedCurrency(0m);

    [ObservableProperty]
    private decimal? _profitPercent;

    [ObservableProperty]
    private int _positionsCount;

    [ObservableProperty]
    private int _activeAlertsCount;

    partial void OnActiveAlertsCountChanged(int value) => OnPropertyChanged(nameof(Subtitle));

    partial void OnPositionsCountChanged(int value) => OnPropertyChanged(nameof(Subtitle));

    partial void OnMissingQuotesCountChanged(int value) => OnPropertyChanged(nameof(Subtitle));

    // ---- patrimônio e resultado, separados por tipo de ativo ----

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

    /// <summary>Alertas ativos, do mais recente para o mais antigo.</summary>
    public ObservableCollection<ActiveAlertItem> ActiveAlerts { get; } = new();

    public bool HasActiveAlerts => ActiveAlerts.Count > 0;

    [ObservableProperty]
    private int _missingQuotesCount;

    [ObservableProperty]
    private string _featuredTicker = FallbackAsset.Ticker;

    [ObservableProperty]
    private string _featuredName = "Petrobras PN";

    [ObservableProperty]
    private string _featuredPriceText = BrlFormat.Price(0m);

    [ObservableProperty]
    private decimal _featuredChangePercent;

    [ObservableProperty]
    private string _featuredRange = "1 mês";

    [ObservableProperty]
    private IReadOnlyList<HistoryPoint> _chartPoints = Array.Empty<HistoryPoint>();

    [ObservableProperty]
    private DisplayCurrency _chartCurrency = DisplayCurrency.Brl;

    [ObservableProperty]
    private ChartHoverInfo? _hoverPoint;

    public string DisplayFeaturedPriceText =>
        HoverPoint is { } hover
            ? BrlFormat.Price(hover.Price, hover.Currency)
            : FeaturedPriceText;

    public decimal DisplayFeaturedChangePercent =>
        HoverPoint is { } hover ? hover.DeltaPercent : FeaturedChangePercent;

    public string DisplayFeaturedHintText =>
        HoverPoint is { } hover ? hover.FormattedTimestamp : FeaturedName;

    partial void OnFeaturedPriceTextChanged(string value) => OnPropertyChanged(nameof(DisplayFeaturedPriceText));

    partial void OnFeaturedChangePercentChanged(decimal value) => OnPropertyChanged(nameof(DisplayFeaturedChangePercent));

    partial void OnFeaturedNameChanged(string value) => OnPropertyChanged(nameof(DisplayFeaturedHintText));

    partial void OnHoverPointChanged(ChartHoverInfo? value)
    {
        OnPropertyChanged(nameof(DisplayFeaturedPriceText));
        OnPropertyChanged(nameof(DisplayFeaturedChangePercent));
        OnPropertyChanged(nameof(DisplayFeaturedHintText));
    }

    [RelayCommand]
    private void UpdateChartHover(ChartHoverInfo? hover) => HoverPoint = hover;

    public bool HasPositions => TopPositions.Count > 0;

    public override Task LoadAsync(CancellationToken cancellationToken = default) =>
        RunGuardedAsync(async () =>
        {
            var rows = await _portfolio.ListAsync(cancellationToken).ConfigureAwait(true);

            // A cripto segue a moeda de Configurações; ações e FIIs ficam em reais.
            var quotes = rows.Count > 0
                ? await _market.GetQuoteMapAsync(
                        rows.Select(row => new AssetRef(row.Ticker, AssetTypeExtensions.FromDbValue(row.AssetType), row.CryptoId)),
                        _preference.Currency,
                        cancellationToken)
                    .ConfigureAwait(true)
                : new Dictionary<string, Quote>();

            var positions = PortfolioCalculator.Build(rows, quotes, _preference.Currency);
            var summary = PortfolioCalculator.Summarize(positions);

            TotalValueText = BrlFormat.Currency(summary.TotalValue);
            DayChangeText = BrlFormat.SignedCurrency(summary.DayChangeValue);
            DayChangePercent = summary.DayChangePercent;
            ProfitText = BrlFormat.SignedCurrency(summary.TotalProfit);
            ProfitPercent = summary.TotalProfitPercent;
            PositionsCount = summary.PositionsCount;
            MissingQuotesCount = summary.MissingQuotesCount;

            ApplyGroups(summary);

            TopPositions.Clear();

            foreach (var position in positions.Take(5))
            {
                TopPositions.Add(position);
            }

            OnPropertyChanged(nameof(HasPositions));

            var alerts = await _alerts.ListAsync(cancellationToken).ConfigureAwait(true);
            ActiveAlertsCount = alerts.Count(alert => alert.IsActive);

            ActiveAlerts.Clear();

            foreach (var alert in alerts.Where(alert => alert.IsActive).Take(4))
            {
                // Alvo e último preço na moeda do próprio alerta — cripto pode
                // estar em dólar mesmo com a carteira em reais.
                var alertCurrency = alert.TargetDisplayCurrency;

                ActiveAlerts.Add(new ActiveAlertItem(
                    alert.Ticker.ToUpperInvariant(),
                    string.Equals(alert.Condition, BolsaMonitor.Core.Alerts.AlertEvaluator.Below, StringComparison.OrdinalIgnoreCase)
                        ? "abaixo de"
                        : "acima de",
                    BrlFormat.Price(alert.TargetPrice, alertCurrency),
                    alert.LastCheckedPrice is { } checkedPrice
                        ? $"último: {BrlFormat.Price(checkedPrice, alertCurrency)}"
                        : "aguardando verificação"));
            }

            OnPropertyChanged(nameof(HasActiveAlerts));

            var featured = positions.FirstOrDefault()?.Let(position => new AssetRef(position.Ticker, position.AssetType, position.CryptoId))
                ?? FallbackAsset;

            await LoadFeaturedAsync(featured, cancellationToken).ConfigureAwait(true);
            await LoadWatchlistAsync(cancellationToken).ConfigureAwait(true);
            await LoadMacroAsync(cancellationToken).ConfigureAwait(true);
            await LoadNewsAsync(cancellationToken).ConfigureAwait(true);
        });

    /// <summary>
    /// Preenche os quatro cartões de patrimônio/resultado com os dois grupos que
    /// nunca se somam: B3 em reais e cripto na moeda escolhida.
    /// </summary>
    private void ApplyGroups(PortfolioSummary summary)
    {
        var stocks = summary.Stocks;
        var crypto = summary.Crypto;

        StocksValueText = BrlFormat.Currency(stocks.TotalValue, DisplayCurrency.Brl);
        StocksValueHint = stocks.PositionsCount == 0
            ? "Nenhuma ação ou FII na carteira"
            : stocks.DayChangePercent != 0m
                ? $"{BrlFormat.SignedCurrency(stocks.DayChangeValue, DisplayCurrency.Brl)} hoje ({BrlFormat.Percent(stocks.DayChangePercent)})"
                : $"Custo: {BrlFormat.Currency(stocks.TotalCost, DisplayCurrency.Brl)}";

        CryptoValueText = BrlFormat.Currency(crypto.TotalValue, crypto.Currency);
        CryptoValueHint = crypto.PositionsCount == 0
            ? "Nenhuma cripto na carteira"
            : crypto.DayChangePercent != 0m
                ? $"{BrlFormat.SignedCurrency(crypto.DayChangeValue, crypto.Currency)} hoje ({BrlFormat.Percent(crypto.DayChangePercent)})"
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

        OnPropertyChanged(nameof(Subtitle));
    }

    /// <summary>
    /// Indicadores macro e juros. Falha aqui não vira mensagem de erro na tela:
    /// o painel continua útil com a carteira, apenas sem a faixa do topo.
    /// </summary>
    private async Task LoadMacroAsync(CancellationToken cancellationToken)
    {
        try
        {
            var quotes = await _macro.GetQuotesAsync(cancellationToken).ConfigureAwait(true);

            MacroItems.Clear();

            foreach (var quote in quotes)
            {
                MacroItems.Add(MacroCardItem.FromQuote(quote));
            }

            var rates = await _macro.GetRatesAsync(cancellationToken).ConfigureAwait(true);

            RateItems.Clear();

            foreach (var rate in rates)
            {
                RateItems.Add(MacroRateItem.FromRate(rate));
            }
        }
        catch (Exception exception) when (
            exception is MarketDataException or HttpRequestException or TaskCanceledException)
        {
            MacroItems.Clear();
            RateItems.Clear();
        }

        HasMacro = MacroItems.Count > 0;
    }

    /// <summary>Carrega os três recortes de uma vez e exibe o selecionado.</summary>
    private async Task LoadNewsAsync(CancellationToken cancellationToken)
    {
        _newsCache.Clear();

        foreach (var scope in new[] { NewsScope.Brasil, NewsScope.Economia, NewsScope.Mundo })
        {
            try
            {
                var items = await _news
                    .GetAsync(scope, NewsService.DefaultLimit, cancellationToken)
                    .ConfigureAwait(true);

                _newsCache[scope] = items.Select(NewsItemView.FromItem).ToList();
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
            {
                _newsCache[scope] = Array.Empty<NewsItemView>();
            }
        }

        ApplyNewsScope(SelectedNewsScope.FromSlug());
    }

    private void ApplyNewsScope(NewsScope scope)
    {
        SelectedNewsScope = scope.ToSlug();
        NewsItems.Clear();

        if (_newsCache.TryGetValue(scope, out var items))
        {
            foreach (var item in items)
            {
                NewsItems.Add(item);
            }
        }

        HasNews = NewsItems.Count > 0;
    }

    /// <summary>Troca o recorte exibido usando o cache carregado no `LoadAsync`.</summary>
    [RelayCommand]
    private void SelectNewsScope(string? scope) => ApplyNewsScope(scope.FromSlug());

    /// <summary>Abre a matéria no navegador padrão.</summary>
    [RelayCommand]
    private void OpenNews(NewsItemView? item)
    {
        if (item is null || string.IsNullOrWhiteSpace(item.Url))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(item.Url) { UseShellExecute = true });
        }
        catch (Exception)
        {
            // Sem navegador disponível: o clique simplesmente não faz nada.
        }
    }

    /// <summary>Recarrega só a cotação do ativo em destaque (botão Atualizar).</summary>
    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    private async Task LoadFeaturedAsync(AssetRef asset, CancellationToken cancellationToken)
    {
        FeaturedTicker = asset.Ticker;
        FeaturedRange = "1 mês";

        // O destaque pode ser cripto: aí a moeda é a de Configurações. Antes o
        // preço era sempre pedido em reais e o card mostrava BTC em R$ mesmo com
        // a preferência em dólar.
        var currency = _preference.ForAsset(asset.AssetType);

        var resolved = await _market.ResolveAssetAsync(asset, cancellationToken).ConfigureAwait(true);
        var quote = await _market
            .GetSingleQuoteAsync(resolved, currency, cancellationToken)
            .ConfigureAwait(true);

        if (quote is not null)
        {
            FeaturedName = quote.Name;
            FeaturedPriceText = BrlFormat.Price(
                quote.Price,
                DisplayCurrencyExtensions.FromCode(quote.Currency));
            FeaturedChangePercent = quote.ChangePercent;
        }

        var history = await _market
            .GetHistoryAsync(resolved, MarketRange.OneMonth, currency, cancellationToken)
            .ConfigureAwait(true);

        ApplyChart(history.Points, currency);
    }

    private async Task LoadWatchlistAsync(CancellationToken cancellationToken)
    {
        // A lista é mista: o servidor devolve ação em reais (sempre) e cripto na
        // moeda pedida. Uma chamada só, com a preferência aplicada à cripto.
        var quotes = await _market
            .GetQuoteMapAsync(Watchlist, _preference.Currency, cancellationToken)
            .ConfigureAwait(true);

        WatchlistItems.Clear();

        foreach (var asset in Watchlist)
        {
            if (quotes.TryGetValue(asset.Key, out var quote))
            {
                var currency = DisplayCurrencyExtensions.FromCode(quote.Currency);

                WatchlistItems.Add(new WatchlistItem(
                    asset.Ticker,
                    quote.Name,
                    quote.Price,
                    quote.ChangePercent,
                    quote.AssetType,
                    currency,
                    BrlFormat.Price(quote.Price, currency)));
            }
        }
    }

    private void ApplyChart(IReadOnlyList<HistoryPoint> points, DisplayCurrency currency)
    {
        HoverPoint = null;
        ChartCurrency = currency;
        ChartPoints = points;
    }
}

/// <summary>Linha da lista de atalhos de mercado.</summary>
public sealed record WatchlistItem(
    string Ticker,
    string Name,
    decimal Price,
    decimal ChangePercent,
    AssetType AssetType,
    DisplayCurrency Currency,
    string PriceText);

/// <summary>Alerta ativo resumido no Painel.</summary>
public sealed record ActiveAlertItem(string Ticker, string ConditionLabel, string TargetText, string LastCheckedText);

internal static class FunctionalExtensions
{
    /// <summary>`Map` pontual: evita um bloco de três linhas para uma transformação.</summary>
    public static TResult Let<T, TResult>(this T value, Func<T, TResult> projection) => projection(value);
}

using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;

using BolsaMonitor.Core.Data;
using BolsaMonitor.Core.Formatting;
using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Models;
using BolsaMonitor.Core.Preferences;
using BolsaMonitor.Desktop.Charts;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BolsaMonitor.Desktop.ViewModels;

/// <summary>Opção do seletor de período.</summary>
public sealed partial class RangeOption : ObservableObject
{
    public RangeOption(MarketRange range, string label)
    {
        Range = range;
        Label = label;
    }

    public MarketRange Range { get; }

    public string Label { get; }

    [ObservableProperty]
    private bool _isSelected;
}

/// <summary>Opção do seletor de moeda (real ↔ dólar).</summary>
public sealed partial class CurrencyOption : ObservableObject
{
    public CurrencyOption(DisplayCurrency currency)
    {
        Currency = currency;
    }

    public DisplayCurrency Currency { get; }

    public string Label => Currency.ToDisplayLabel();

    public string Symbol => Currency.ToSymbol();

    [ObservableProperty]
    private bool _isSelected;
}

/// <summary>
/// Mercado: busca de ativos, cotação atual e gráfico histórico.
///
/// A busca consulta B3 e cripto em paralelo, mas só quando há 2+ caracteres —
/// evita gastar rate limit com cada tecla digitada.
/// </summary>
public sealed partial class MarketViewModel : PageViewModel
{
    private readonly IMarketService _market;
    private readonly IFavoriteRepository _favorites;
    private readonly IDividendService _dividends;
    private readonly IAssetInsightsService _insights;
    private readonly IPortfolioRepository _portfolio;
    private readonly DisplayCurrencyPreference _preference;
    private IReadOnlyList<FavoriteRow> _favoriteRows = Array.Empty<FavoriteRow>();

    /// <summary>
    /// Moeda que o usuário escolheu para cripto — a mesma de Configurações, agora
    /// compartilhada. Sobrevive à troca de ativo (a B3 é sempre em reais) e é a
    /// que a faixa de favoritos segue: favoritar ou abrir uma ação não devolve a
    /// tela para o real.
    /// </summary>
    private DisplayCurrency PreferredCurrency => _preference.Currency;

    public MarketViewModel(
        IMarketService market,
        IFavoriteRepository favorites,
        IDividendService dividends,
        IAssetInsightsService insights,
        IPortfolioRepository portfolio,
        DisplayCurrencyPreference preference)
    {
        _market = market;
        _favorites = favorites;
        _dividends = dividends;
        _insights = insights;
        _portfolio = portfolio;
        _preference = preference;

        AssetSearch = new AssetSearchViewModel(_market, OnSuggestionSelected);

        Ranges = new ObservableCollection<RangeOption>(
            Enum.GetValues<MarketRange>().Select(range => new RangeOption(range, range.ToLabel())));

        Currencies = new ObservableCollection<CurrencyOption>(
            Enum.GetValues<DisplayCurrency>().Select(currency => new CurrencyOption(currency)));

        SelectRange(MarketRange.OneMonth);
        SelectCurrency(PreferredCurrency);
    }

    public override string Title => "Mercado";

    public override string Subtitle =>
        "Cotações da B3 em reais e criptomoedas em real ou dólar, com histórico interativo.";

    public AssetSearchViewModel AssetSearch { get; }

    /// <summary>Cards de favoritos exibidos no topo da área de Mercado.</summary>
    public ObservableCollection<FavoriteCardItem> Favorites { get; } = new();

    public ObservableCollection<RangeOption> Ranges { get; }

    public ObservableCollection<CurrencyOption> Currencies { get; }

    [ObservableProperty]
    private AssetSearchResult? _selectedAsset;

    [ObservableProperty]
    private string _ticker = "PETR4";

    [ObservableProperty]
    private string _assetName = "Petrobras PN";

    [ObservableProperty]
    private string _assetKind = "Bolsa";

    [ObservableProperty]
    private string _priceText = BrlFormat.Price(0m);

    [ObservableProperty]
    private decimal _changePercent;

    [ObservableProperty]
    private string _changeValueText = BrlFormat.SignedCurrency(0m);

    [ObservableProperty]
    private string _updatedAtText = string.Empty;

    [ObservableProperty]
    private IReadOnlyList<HistoryPoint> _chartPoints = Array.Empty<HistoryPoint>();

    [ObservableProperty]
    private DisplayCurrency _chartCurrency = DisplayCurrency.Brl;

    [ObservableProperty]
    private ChartHoverInfo? _hoverPoint;

    /// <summary>Preço exibido no topo: segue o cursor sobre o gráfico ou mostra a cotação atual.</summary>
    public string DisplayPriceText =>
        HoverPoint is { } hover
            ? BrlFormat.Price(hover.Price, hover.Currency)
            : PriceText;

    /// <summary>Variação percentual exibida no topo (do período ao passar o mouse; do dia em repouso).</summary>
    public decimal DisplayChangePercent =>
        HoverPoint is { } hover ? hover.DeltaPercent : ChangePercent;

    /// <summary>Variação absoluta correspondente no cabeçalho.</summary>
    public string DisplayChangeValueText =>
        HoverPoint is { } hover
            ? BrlFormat.SignedCurrency(hover.DeltaValue, hover.Currency)
            : ChangeValueText;

    /// <summary>Legenda temporal do topo: data/hora exata do ponto ou última atualização.</summary>
    public string DisplayTimestampText =>
        HoverPoint is { } hover
            ? $"No gráfico · {hover.FormattedTimestamp}"
            : UpdatedAtText;

    public bool IsHoveringChart => HoverPoint is not null;

    partial void OnPriceTextChanged(string value) => OnPropertyChanged(nameof(DisplayPriceText));

    partial void OnChangePercentChanged(decimal value) => OnPropertyChanged(nameof(DisplayChangePercent));

    partial void OnChangeValueTextChanged(string value) => OnPropertyChanged(nameof(DisplayChangeValueText));

    partial void OnUpdatedAtTextChanged(string value) => OnPropertyChanged(nameof(DisplayTimestampText));

    partial void OnHoverPointChanged(ChartHoverInfo? value)
    {
        OnPropertyChanged(nameof(DisplayPriceText));
        OnPropertyChanged(nameof(DisplayChangePercent));
        OnPropertyChanged(nameof(DisplayChangeValueText));
        OnPropertyChanged(nameof(DisplayTimestampText));
        OnPropertyChanged(nameof(IsHoveringChart));
    }

    [RelayCommand]
    private void UpdateChartHover(ChartHoverInfo? hover) => HoverPoint = hover;

    [ObservableProperty]
    private MarketRange _selectedRange = MarketRange.OneMonth;

    [ObservableProperty]
    private DisplayCurrency _selectedCurrency = DisplayCurrency.Brl;

    /// <summary>O seletor de moeda só aparece para cripto: a B3 negocia em reais.</summary>
    [ObservableProperty]
    private bool _canSwitchCurrency;

    /// <summary>O ativo aberto está na lista de favoritos.</summary>
    [ObservableProperty]
    private bool _isCurrentFavorite;

    /// <summary>Ainda cabe favorito novo — controla a estrela no limite.</summary>
    [ObservableProperty]
    private bool _canFavoriteMore = true;

    /// <summary>Aviso quando a tabela `favorites` não está acessível.</summary>
    [ObservableProperty]
    private string? _favoritesMessage;

    public bool HasFavorites => Favorites.Count > 0;

    /// <summary>Favoritado sempre pode sair; entrar depende de haver vaga.</summary>
    public bool CanToggleCurrentFavorite => IsCurrentFavorite || CanFavoriteMore;

    partial void OnIsCurrentFavoriteChanged(bool value) =>
        OnPropertyChanged(nameof(CanToggleCurrentFavorite));

    partial void OnCanFavoriteMoreChanged(bool value) =>
        OnPropertyChanged(nameof(CanToggleCurrentFavorite));

    public override Task LoadAsync(CancellationToken cancellationToken = default) =>
        RunGuardedAsync(async () =>
        {
            await LoadFavoritesAsync(cancellationToken).ConfigureAwait(true);

            var asset = SelectedAsset is null
                ? new AssetRef(Ticker, AssetType.Stock, null)
                : new AssetRef(SelectedAsset.Ticker, SelectedAsset.AssetType, SelectedAsset.CryptoId);

            await LoadAssetAsync(asset, SelectedRange, cancellationToken).ConfigureAwait(true);
        });

    [RelayCommand]
    private async Task SearchAsync()
    {
        var term = AssetSearch.Query.Trim();

        if (term.Length < 2)
        {
            return;
        }

        await RunGuardedAsync(async () =>
        {
            var match = await AssetSearch.ResolveBestMatchAsync(CancellationToken.None).ConfigureAwait(true);

            if (match is not null)
            {
                SelectedAsset = match;
                await LoadAssetAsync(
                    new AssetRef(match.Ticker, match.AssetType, match.CryptoId),
                    SelectedRange,
                    CancellationToken.None).ConfigureAwait(true);

                return;
            }

            // Busca vazia (ex.: limite temporário do provider): tenta o código digitado direto.
            var direct = await TryResolveDirectTickerAsync(term, CancellationToken.None).ConfigureAwait(true);

            if (direct is null)
            {
                ErrorMessage = $"Não encontramos \"{term.ToUpperInvariant()}\". Confira o código do ativo.";

                return;
            }

            SelectedAsset = new AssetSearchResult(direct.Ticker, direct.AssetType, direct.CryptoId, direct.Ticker, null);
            AssetSearch.SetQuerySilently(direct.Ticker);

            await LoadAssetAsync(direct, SelectedRange, CancellationToken.None).ConfigureAwait(true);
        }).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task SelectAssetAsync(AssetSearchResult? result)
    {
        if (result is null)
        {
            return;
        }

        SelectedAsset = result;
        AssetSearch.SetQuerySilently(result.Ticker);

        await RunGuardedAsync(() => LoadAssetAsync(
            new AssetRef(result.Ticker, result.AssetType, result.CryptoId),
            SelectedRange,
            CancellationToken.None)).ConfigureAwait(true);
    }

    private void OnSuggestionSelected(AssetSearchResult result) =>
        _ = SelectAssetAsync(result);

    [RelayCommand]
    private async Task SelectRangeAsync(RangeOption? option)
    {
        if (option is null)
        {
            return;
        }

        SelectRange(option.Range);

        var asset = SelectedAsset is null
            ? new AssetRef(Ticker, AssetType.Stock, null)
            : new AssetRef(SelectedAsset.Ticker, SelectedAsset.AssetType, SelectedAsset.CryptoId);

        await RunGuardedAsync(() => LoadAssetAsync(asset, option.Range, CancellationToken.None)).ConfigureAwait(true);
    }

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    /// <summary>Estrela do cabeçalho: favorita/desfavorita o ativo aberto.</summary>
    [RelayCommand]
    private async Task ToggleCurrentFavoriteAsync()
    {
        var asset = SelectedAsset is null
            ? new AssetRef(Ticker, AssetType.Stock, null)
            : new AssetRef(SelectedAsset.Ticker, SelectedAsset.AssetType, SelectedAsset.CryptoId);

        await ToggleFavoriteAsync(asset).ConfigureAwait(true);
    }

    /// <summary>Estrela do card: tira o ativo da lista de favoritos.</summary>
    [RelayCommand]
    private async Task ToggleFavoriteCardAsync(FavoriteCardItem? item)
    {
        if (item is null)
        {
            return;
        }

        await ToggleFavoriteAsync(item.ToAssetRef()).ConfigureAwait(true);
    }

    /// <summary>Abre a cotação do favorito clicado, como se viesse da busca.</summary>
    [RelayCommand]
    private async Task OpenFavoriteAsync(FavoriteCardItem? item)
    {
        if (item is null)
        {
            return;
        }

        await SelectAssetAsync(new AssetSearchResult(
            item.Ticker,
            item.AssetType,
            item.CryptoId,
            item.Name,
            null)).ConfigureAwait(true);
    }

    private async Task ToggleFavoriteAsync(AssetRef asset)
    {
        await RunGuardedAsync(async () =>
        {
            // Resolve o id da CoinGecko antes de gravar: favorito sem id não cota.
            var resolved = await _market.ResolveAssetAsync(asset, CancellationToken.None).ConfigureAwait(true);

            await _favorites.ToggleAsync(resolved, CancellationToken.None).ConfigureAwait(true);
            await LoadFavoritesAsync(CancellationToken.None).ConfigureAwait(true);
        }).ConfigureAwait(true);
    }

    /// <summary>
    /// Recarrega a faixa de favoritos com as cotações atuais.
    ///
    /// Banco ou provider fora do ar não derrubam o Mercado: a faixa mostra o
    /// aviso (ou os cards sem preço) e a cotação do ativo segue funcionando.
    /// </summary>
    private async Task LoadFavoritesAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<FavoriteRow> rows;

        try
        {
            rows = await _favorites.ListAsync(cancellationToken).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _favoriteRows = Array.Empty<FavoriteRow>();
            Favorites.Clear();
            FavoritesMessage = $"Favoritos indisponíveis: {exception.Message}";
            CanFavoriteMore = false;
            OnPropertyChanged(nameof(HasFavorites));
            UpdateCurrentFavoriteState();

            return;
        }

        FavoritesMessage = null;
        _favoriteRows = rows;

        IReadOnlyDictionary<string, Quote> quotes = new Dictionary<string, Quote>();

        if (rows.Count > 0)
        {
            try
            {
                quotes = await _market
                    .GetQuoteMapAsync(
                        rows.Select(row => row.ToAssetRef()),
                        PreferredCurrency,
                        cancellationToken)
                    .ConfigureAwait(true);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // Sem cotação os cards continuam úteis: mostram o ativo e abrem.
                quotes = new Dictionary<string, Quote>();
            }
        }

        Favorites.Clear();

        foreach (var row in rows)
        {
            var key = FavoriteRules.Key(AssetTypeExtensions.FromDbValue(row.AssetType), row.Ticker);
            quotes.TryGetValue(key, out var quote);

            Favorites.Add(new FavoriteCardItem(row, quote));
        }

        CanFavoriteMore = rows.Count < FavoriteRules.MaxFavorites;
        OnPropertyChanged(nameof(HasFavorites));
        UpdateCurrentFavoriteState();
    }

    private void UpdateCurrentFavoriteState()
    {
        var asset = SelectedAsset is null
            ? new AssetRef(Ticker, AssetType.Stock, null)
            : new AssetRef(SelectedAsset.Ticker, SelectedAsset.AssetType, SelectedAsset.CryptoId);

        IsCurrentFavorite = FavoriteRules.IsFavorited(_favoriteRows, asset);
    }

    private async Task<AssetRef?> TryResolveDirectTickerAsync(string term, CancellationToken cancellationToken)
    {
        var ticker = term.Trim().ToUpperInvariant();
        var looksLikeB3 = ticker.Length >= 5 && char.IsDigit(ticker[^1]);
        var order = looksLikeB3
            ? new[] { AssetType.Stock, AssetType.Crypto }
            : new[] { AssetType.Crypto, AssetType.Stock };

        foreach (var type in order)
        {
            var candidate = await _market
                .ResolveAssetAsync(new AssetRef(ticker, type, null), cancellationToken)
                .ConfigureAwait(true);

            if (type == AssetType.Crypto && string.IsNullOrWhiteSpace(candidate.CryptoId))
            {
                continue;
            }

            var currency = DisplayCurrencyExtensions.ForAsset(type, PreferredCurrency);
            var quote = await _market
                .GetSingleQuoteAsync(candidate, currency, cancellationToken)
                .ConfigureAwait(true);

            if (quote is not null)
            {
                return candidate;
            }
        }

        return null;
    }

    private async Task LoadAssetAsync(AssetRef asset, MarketRange range, CancellationToken cancellationToken)
    {
        // Bolsa ignora a escolha de moeda: reais são a única cotação real da B3.
        var currency = DisplayCurrencyExtensions.ForAsset(asset.AssetType, PreferredCurrency);
        CanSwitchCurrency = asset.AssetType == AssetType.Crypto;
        SelectCurrency(currency);

        var resolved = await _market.ResolveAssetAsync(asset, cancellationToken).ConfigureAwait(true);
        var quote = await _market
            .GetSingleQuoteAsync(resolved, currency, cancellationToken)
            .ConfigureAwait(true);

        if (quote is null)
        {
            throw new MarketDataException($"Não encontramos cotação para \"{asset.Ticker}\".");
        }

        Ticker = quote.Ticker;
        AssetName = quote.Name;
        AssetKind = quote.AssetType == AssetType.Crypto ? "Cripto · CoinGecko" : "Bolsa · Brapi";
        PriceText = BrlFormat.Price(quote.Price, currency);
        ChangePercent = quote.ChangePercent;
        ChangeValueText = BrlFormat.SignedCurrency(quote.ChangeValue, currency);
        UpdatedAtText = $"Atualizado {BrlFormat.RelativeTime(quote.UpdatedAt)}";

        var history = await _market
            .GetHistoryAsync(resolved, range, currency, cancellationToken)
            .ConfigureAwait(true);

        ApplyChart(history.Points, currency);
        UpdateCurrentFavoriteState();

        var dividendsTask = LoadDividendsAsync(quote, cancellationToken);
        var insightsTask = LoadInsightsAsync(resolved, quote, currency, cancellationToken);
        await Task.WhenAll(dividendsTask, insightsTask).ConfigureAwait(true);
    }

    // ---- proventos (só ações e FIIs têm) ----

    /// <summary>O ativo aberto é da B3 — só ele mostra a ficha de proventos.</summary>
    [ObservableProperty]
    private bool _isStockAsset;

    /// <summary>`false` quando não houve pagamento nos últimos 24 meses.</summary>
    [ObservableProperty]
    private bool _hasDividends;

    [ObservableProperty]
    private string _dividendYieldText = "—";

    [ObservableProperty]
    private string _dividendPaidText = "—";

    [ObservableProperty]
    private string _dividendFrequencyText = "—";

    [ObservableProperty]
    private string _dividendFrequencyDescription = string.Empty;

    [ObservableProperty]
    private string _dividendAverageText = "—";

    [ObservableProperty]
    private string _dividendPaymentsText = string.Empty;

    [ObservableProperty]
    private string _dividendNextText = string.Empty;

    /// <summary>Projeção de renda com a quantidade que o usuário já tem.</summary>
    [ObservableProperty]
    private string _dividendIncomeText = string.Empty;

    [ObservableProperty]
    private string _dividendEmptyText = string.Empty;

    public bool HasDividendIncome => !string.IsNullOrWhiteSpace(DividendIncomeText);

    partial void OnDividendIncomeTextChanged(string value) =>
        OnPropertyChanged(nameof(HasDividendIncome));

    /// <summary>Últimos proventos, do mais recente para o mais antigo.</summary>
    public ObservableCollection<DividendHistoryItem> DividendHistory { get; } = new();

    /// <summary>
    /// Carrega a ficha de proventos do ativo aberto.
    ///
    /// Roda depois da cotação e nunca derruba o Mercado: sem ficha, o cartão
    /// mostra o motivo e preço/gráfico continuam na tela.
    /// </summary>
    private async Task LoadDividendsAsync(Quote quote, CancellationToken cancellationToken)
    {
        IsStockAsset = quote.AssetType == AssetType.Stock;
        HasDividends = false;
        DividendHistory.Clear();
        DividendIncomeText = string.Empty;

        if (!IsStockAsset)
        {
            DividendEmptyText = string.Empty;

            return;
        }

        // Provento é pago em reais: o yield usa o preço em BRL mesmo em modo dólar.
        var priceInBrl = DisplayCurrencyExtensions.FromCode(quote.Currency) == DisplayCurrency.Brl
            ? quote.Price
            : (decimal?)null;

        DividendMetrics? metrics;

        try
        {
            metrics = await _dividends.GetAsync(quote.Ticker, priceInBrl, cancellationToken).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            metrics = null;
        }

        if (metrics is null)
        {
            DividendEmptyText = "Não foi possível carregar os proventos deste ativo agora.";

            return;
        }

        if (!metrics.HasDividends)
        {
            DividendEmptyText = "Este ativo não distribuiu proventos nos últimos 24 meses.";

            return;
        }

        HasDividends = true;
        DividendEmptyText = string.Empty;
        DividendYieldText = metrics.DividendYield is { } yield ? BrlFormat.PercentPlain(yield) : "—";
        DividendPaidText = BrlFormat.Currency(metrics.TrailingTwelveMonths);
        DividendFrequencyText = metrics.Frequency.Label();
        DividendFrequencyDescription = metrics.Frequency.Description();
        DividendAverageText = metrics.AveragePayment is { } average ? BrlFormat.Currency(average) : "—";
        DividendPaymentsText = metrics.PaymentsLastYear == 1
            ? "1 pagamento em 12m"
            : $"{metrics.PaymentsLastYear} pagamentos em 12m";
        DividendNextText = metrics.EstimatedNextPayment is { } next
            ? $"Próximo provento estimado em {next:dd/MM/yyyy}, projetando o intervalo médio entre pagamentos."
            : "Sem estimativa de próximo provento.";

        foreach (var payment in metrics.History.Take(6))
        {
            DividendHistory.Add(new DividendHistoryItem(
                payment.Date.ToString("dd/MM/yyyy", BrlFormat.Culture),
                BrlFormat.Currency(payment.Amount),
                metrics.LastPayment?.Date == payment.Date));
        }

        DividendIncomeText = await BuildIncomeProjectionAsync(metrics, quote.Ticker, cancellationToken)
            .ConfigureAwait(true);
    }

    /// <summary>Quanto o ritmo atual renderia por ano com a quantidade em carteira.</summary>
    private async Task<string> BuildIncomeProjectionAsync(
        DividendMetrics metrics,
        string ticker,
        CancellationToken cancellationToken)
    {
        decimal? quantity = null;

        try
        {
            var rows = await _portfolio.ListAsync(cancellationToken).ConfigureAwait(true);

            quantity = rows
                .Where(row => string.Equals(row.Ticker, ticker, StringComparison.OrdinalIgnoreCase))
                .Where(row => AssetTypeExtensions.FromDbValue(row.AssetType) == AssetType.Stock)
                .Select(row => (decimal?)row.Quantity)
                .FirstOrDefault();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return string.Empty;
        }

        if (quantity is not > 0m)
        {
            return string.Empty;
        }

        var perShare = DividendCalculator.ProjectAnnualDividend(metrics);

        if (perShare is null)
        {
            return string.Empty;
        }

        var annual = perShare.Value * quantity.Value;
        var monthly = metrics.Frequency.PaymentsPerYear() is null
            ? string.Empty
            : $" (≈ {BrlFormat.Currency(annual / 12m)} por mês em média)";

        return $"Com {BrlFormat.Quantity(quantity.Value)} cotas, o ritmo atual projeta " +
               $"{BrlFormat.Currency(annual)} por ano em proventos{monthly}.";
    }

    [RelayCommand]
    private async Task SelectCurrencyAsync(CurrencyOption? option)
    {
        if (option is null || !CanSwitchCurrency)
        {
            return;
        }

        if (option.Currency == PreferredCurrency && option.Currency == SelectedCurrency)
        {
            return;
        }

        // Alternar a moeda numa cotação vira o padrão do app, como na web: é o
        // que "sempre exibir cripto em dólar" significa na prática.
        _preference.Set(option.Currency);
        SelectCurrency(option.Currency);

        var asset = SelectedAsset is null
            ? new AssetRef(Ticker, AssetType.Stock, null)
            : new AssetRef(SelectedAsset.Ticker, SelectedAsset.AssetType, SelectedAsset.CryptoId);

        await RunGuardedAsync(async () =>
        {
            await LoadAssetAsync(asset, SelectedRange, CancellationToken.None).ConfigureAwait(true);
            // Os cards de favoritos seguem a mesma moeda, sem recarregar a página.
            await LoadFavoritesAsync(CancellationToken.None).ConfigureAwait(true);
        }).ConfigureAwait(true);
    }

    private void SelectCurrency(DisplayCurrency currency)
    {
        SelectedCurrency = currency;

        foreach (var option in Currencies)
        {
            option.IsSelected = option.Currency == currency;
        }
    }

    private void ApplyChart(IReadOnlyList<HistoryPoint> points, DisplayCurrency currency)
    {
        HoverPoint = null;
        ChartCurrency = currency;
        ChartPoints = points;
    }

    private void SelectRange(MarketRange range)
    {
        SelectedRange = range;

        foreach (var option in Ranges)
        {
            option.IsSelected = option.Range == range;
        }
    }

    // ---- ficha estendida: fundamentos/tokenomics, especialistas/sentimento, sobre e notícias ----

    public ObservableCollection<InsightMetricItem> InsightMetrics { get; } = new();

    public ObservableCollection<string> AboutBadges { get; } = new();

    public ObservableCollection<AssetNewsItemView> AssetNews { get; } = new();

    [ObservableProperty]
    private bool _hasInsightMetrics;

    [ObservableProperty]
    private string _insightsTitle = "Indicadores fundamentalistas";

    [ObservableProperty]
    private string _insightsSubtitle = string.Empty;

    [ObservableProperty]
    private string? _insightsBadgeText;

    [ObservableProperty]
    private bool _hasFiftyTwoWeekRange;

    [ObservableProperty]
    private string _fiftyTwoWeekLowText = string.Empty;

    [ObservableProperty]
    private string _fiftyTwoWeekHighText = string.Empty;

    [ObservableProperty]
    private double _fiftyTwoWeekPercent;

    [ObservableProperty]
    private bool _hasCryptoSupply;

    [ObservableProperty]
    private string _cryptoSupplyText = string.Empty;

    [ObservableProperty]
    private string _cryptoSupplyIssuedText = string.Empty;

    [ObservableProperty]
    private bool _hasCryptoSupplyPercent;

    [ObservableProperty]
    private double _cryptoSupplyPercent;

    // Consenso de especialistas (ações)
    [ObservableProperty]
    private bool _hasAnalystConsensus;

    [ObservableProperty]
    private string _analystSubtitleText = string.Empty;

    [ObservableProperty]
    private string _analystRecommendationText = string.Empty;

    [ObservableProperty]
    private decimal _analystRecommendationTone;

    [ObservableProperty]
    private bool _hasAnalystTargets;

    [ObservableProperty]
    private string _analystTargetLowText = "—";

    [ObservableProperty]
    private string _analystTargetMeanText = "—";

    [ObservableProperty]
    private string _analystTargetHighText = "—";

    [ObservableProperty]
    private string _analystUpsideText = string.Empty;

    [ObservableProperty]
    private decimal _analystUpsideValue;

    [ObservableProperty]
    private bool _hasAnalystVotes;

    [ObservableProperty]
    private string _analystVotesTotalText = string.Empty;

    [ObservableProperty]
    private int _strongBuyVotes;

    [ObservableProperty]
    private int _buyVotes;

    [ObservableProperty]
    private int _holdVotes;

    [ObservableProperty]
    private int _sellVotes;

    [ObservableProperty]
    private int _strongSellVotes;

    [ObservableProperty]
    private GridLength _strongBuyStar = new(0, GridUnitType.Star);

    [ObservableProperty]
    private GridLength _buyStar = new(0, GridUnitType.Star);

    [ObservableProperty]
    private GridLength _holdStar = new(0, GridUnitType.Star);

    [ObservableProperty]
    private GridLength _sellStar = new(0, GridUnitType.Star);

    [ObservableProperty]
    private GridLength _strongSellStar = new(0, GridUnitType.Star);

    // Sentimento e visão de mercado (cripto)
    [ObservableProperty]
    private bool _hasCryptoSentiment;

    [ObservableProperty]
    private bool _hasCommunitySentiment;

    [ObservableProperty]
    private string _communityUpText = string.Empty;

    [ObservableProperty]
    private string _communityDownText = string.Empty;

    [ObservableProperty]
    private GridLength _communityUpStar = new(50, GridUnitType.Star);

    [ObservableProperty]
    private GridLength _communityDownStar = new(50, GridUnitType.Star);

    [ObservableProperty]
    private bool _hasFearGreed;

    [ObservableProperty]
    private string _fearGreedScoreText = string.Empty;

    [ObservableProperty]
    private string _fearGreedLabelText = string.Empty;

    [ObservableProperty]
    private double _fearGreedPercent;

    [ObservableProperty]
    private decimal _fearGreedTone;

    // Sobre o ativo
    [ObservableProperty]
    private bool _hasAboutAsset;

    [ObservableProperty]
    private string _aboutSubtitle = string.Empty;

    [ObservableProperty]
    private string? _aboutSummaryText;

    [ObservableProperty]
    private string? _aboutWebsiteUrl;

    public bool HasAboutWebsite => !string.IsNullOrWhiteSpace(AboutWebsiteUrl);

    partial void OnAboutWebsiteUrlChanged(string? value) => OnPropertyChanged(nameof(HasAboutWebsite));

    // Notícias específicas do ativo
    [ObservableProperty]
    private bool _hasAssetNews;

    private async Task LoadInsightsAsync(
        AssetRef asset,
        Quote quote,
        DisplayCurrency currency,
        CancellationToken cancellationToken)
    {
        ResetInsightsState();

        AssetInsights? data;

        try
        {
            data = await _insights
                .GetAsync(asset, currency, quote.Price, quote.Name, cancellationToken)
                .ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            data = null;
        }

        if (data is null)
        {
            return;
        }

        if (data.Stock is { } stock)
        {
            ApplyStockInsights(stock, quote.Price, currency);
        }
        else if (data.Crypto is { } crypto)
        {
            ApplyCryptoInsights(crypto, quote.Ticker, currency);
        }

        foreach (var item in data.News)
        {
            var meta = item.PublishedAt is { } published
                ? $"{item.Source} · {FormatNewsMoment(published)}"
                : item.Source;

            AssetNews.Add(new AssetNewsItemView(item.Title, meta, item.Url));
        }

        HasAssetNews = AssetNews.Count > 0;
    }

    private void ResetInsightsState()
    {
        InsightMetrics.Clear();
        AboutBadges.Clear();
        AssetNews.Clear();

        HasInsightMetrics = false;
        InsightsBadgeText = null;
        HasFiftyTwoWeekRange = false;
        HasCryptoSupply = false;
        HasCryptoSupplyPercent = false;
        HasAnalystConsensus = false;
        HasAnalystTargets = false;
        HasAnalystVotes = false;
        HasCryptoSentiment = false;
        HasCommunitySentiment = false;
        HasFearGreed = false;
        HasAboutAsset = false;
        AboutSummaryText = null;
        AboutWebsiteUrl = null;
        HasAssetNews = false;
    }

    private void ApplyStockInsights(StockFundamentals stock, decimal currentPrice, DisplayCurrency currency)
    {
        InsightsTitle = "Indicadores fundamentalistas";
        InsightsSubtitle = "Múltiplos, rentabilidade, dividend yield e faixa de 52 semanas";
        InsightsBadgeText = stock.Sector;

        if (stock.DividendYield is { } dy)
        {
            InsightMetrics.Add(new("DIVIDEND YIELD", BrlFormat.PercentPlain(dy), "rendimento anual", 1m));
        }

        if (stock.MarketCap is { } mcap)
        {
            InsightMetrics.Add(new("VALOR DE MERCADO", BrlFormat.CompactCurrency(mcap, currency), "market cap", 0m));
        }

        if (stock.PeRatio is { } pe)
        {
            InsightMetrics.Add(new("P/L", $"{pe.ToString("N2", BrlFormat.Culture)}x", "preço / lucro", 0m));
        }

        if (stock.PriceToBook is { } pb)
        {
            InsightMetrics.Add(new("P/VP", $"{pb.ToString("N2", BrlFormat.Culture)}x", "preço / valor patrim.", 0m));
        }

        if (stock.Roe is { } roe)
        {
            InsightMetrics.Add(new("ROE", BrlFormat.PercentPlain(roe), "retorno sobre PL", roe >= 15m ? 1m : roe < 0m ? -1m : 0m));
        }

        if (stock.ProfitMargin is { } margin)
        {
            InsightMetrics.Add(new("MARGEM LÍQUIDA", BrlFormat.PercentPlain(margin), "lucro sobre receita", margin >= 10m ? 1m : margin < 0m ? -1m : 0m));
        }

        if (stock.PayoutRatio is { } payout)
        {
            InsightMetrics.Add(new("PAYOUT", BrlFormat.PercentPlain(payout), "lucro distribuído", 0m));
        }

        if (stock.EvToEbitda is { } ev)
        {
            InsightMetrics.Add(new("EV / EBITDA", $"{ev.ToString("N2", BrlFormat.Culture)}x", "múltiplo operacional", 0m));
        }

        if (stock.Eps is { } eps)
        {
            InsightMetrics.Add(new("LPA", BrlFormat.Price(eps, currency), "lucro por ação", eps < 0m ? -1m : 0m));
        }

        if (stock.RevenueGrowth is { } rev)
        {
            InsightMetrics.Add(new("CRESC. RECEITA", BrlFormat.Percent(rev), "variação anual", rev > 0m ? 1m : rev < 0m ? -1m : 0m));
        }

        if (stock.Beta is { } beta)
        {
            InsightMetrics.Add(new("BETA", beta.ToString("N2", BrlFormat.Culture), "volatilidade vs mercado", 0m));
        }

        if (stock.Volume is { } vol)
        {
            InsightMetrics.Add(new("VOLUME DO DIA", BrlFormat.CompactNumber(vol), "papéis negociados", 0m));
        }

        if (stock.FiftyTwoWeekLow is { } low52 && stock.FiftyTwoWeekHigh is { } high52 && high52 > low52)
        {
            HasFiftyTwoWeekRange = true;
            FiftyTwoWeekLowText = $"Mín. {BrlFormat.Price(low52, currency)}";
            FiftyTwoWeekHighText = $"Máx. {BrlFormat.Price(high52, currency)}";
            FiftyTwoWeekPercent = Math.Clamp((double)((currentPrice - low52) / (high52 - low52)) * 100.0, 0.0, 100.0);
        }

        HasInsightMetrics = InsightMetrics.Count > 0 || HasFiftyTwoWeekRange;

        if (stock.Analysts is { } analysts)
        {
            HasAnalystConsensus = true;
            AnalystRecommendationText = AssetInsightsLabels.RecommendationLabel(analysts.RecommendationKey);
            AnalystRecommendationTone = AssetInsightsLabels.RecommendationTone(analysts.RecommendationKey);

            var countPart = analysts.AnalystCount is > 0
                ? $"Compilado de {analysts.AnalystCount} analistas de mercado"
                : "Estimativas de analistas de mercado";
            var scorePart = analysts.RecommendationMean is { } mean
                ? $" · Nota {mean.ToString("N2", BrlFormat.Culture)} / 5"
                : string.Empty;
            AnalystSubtitleText = countPart + scorePart;

            if (analysts.TargetMean is { } targetMean)
            {
                HasAnalystTargets = true;
                AnalystTargetLowText = analysts.TargetLow is { } low ? BrlFormat.Price(low, currency) : "—";
                AnalystTargetMeanText = BrlFormat.Price(targetMean, currency);
                AnalystTargetHighText = analysts.TargetHigh is { } high ? BrlFormat.Price(high, currency) : "—";
                AnalystUpsideValue = analysts.UpsidePercent ?? 0m;
                AnalystUpsideText = analysts.UpsidePercent is { } up
                    ? $"{BrlFormat.Percent(up)} sobre o preço atual"
                    : "consenso de mercado";
            }

            if (analysts.TotalVotes > 0)
            {
                HasAnalystVotes = true;
                AnalystVotesTotalText = $"{analysts.TotalVotes} votos";
                StrongBuyVotes = analysts.StrongBuy;
                BuyVotes = analysts.Buy;
                HoldVotes = analysts.Hold;
                SellVotes = analysts.Sell;
                StrongSellVotes = analysts.StrongSell;

                StrongBuyStar = new GridLength(analysts.StrongBuy, GridUnitType.Star);
                BuyStar = new GridLength(analysts.Buy, GridUnitType.Star);
                HoldStar = new GridLength(analysts.Hold, GridUnitType.Star);
                SellStar = new GridLength(analysts.Sell, GridUnitType.Star);
                StrongSellStar = new GridLength(analysts.StrongSell, GridUnitType.Star);
            }
        }

        if (!string.IsNullOrWhiteSpace(stock.Sector)) AboutBadges.Add(stock.Sector);
        if (!string.IsNullOrWhiteSpace(stock.Industry)) AboutBadges.Add(stock.Industry);
        if (stock.Employees is > 0) AboutBadges.Add($"{stock.Employees.Value.ToString("N0", BrlFormat.Culture)} colaboradores");

        AboutSubtitle = "Setor de atuação e perfil corporativo";
        AboutSummaryText = stock.Summary;
        AboutWebsiteUrl = stock.Website;
        HasAboutAsset = AboutBadges.Count > 0 || !string.IsNullOrWhiteSpace(AboutSummaryText) || HasAboutWebsite;
    }

    private void ApplyCryptoInsights(CryptoInsights crypto, string ticker, DisplayCurrency currency)
    {
        InsightsTitle = "Indicadores de mercado e tokenomics";
        InsightsSubtitle = $"Capitalização, liquidez, oferta e extremos históricos em {(currency == DisplayCurrency.Usd ? "dólar" : "real")}";
        InsightsBadgeText = crypto.MarketCapRank is { } rank ? $"Rank #{rank}" : null;

        if (crypto.MarketCap is { } mcap)
        {
            InsightMetrics.Add(new("MARKET CAP", BrlFormat.CompactCurrency(mcap, currency), "valor de mercado", 0m));
        }

        if (crypto.Volume24h is { } vol)
        {
            var volHint = crypto.VolumeToMarketCap is { } ratio
                ? $"{BrlFormat.PercentPlain(ratio)} do MCap"
                : "liquidez diária";
            InsightMetrics.Add(new("VOLUME 24H", BrlFormat.CompactCurrency(vol, currency), volHint, 0m));
        }

        if (crypto.FullyDilutedValuation is { } fdv)
        {
            InsightMetrics.Add(new("FDV", BrlFormat.CompactCurrency(fdv, currency), "valor totalmente diluído", 0m));
        }

        if (crypto.Ath is { } ath)
        {
            var athHint = crypto.AthChangePercent is { } athPct
                ? $"{BrlFormat.Percent(athPct)} do topo"
                : "máxima histórica";
            InsightMetrics.Add(new("MÁXIMA HISTÓRICA (ATH)", BrlFormat.Price(ath, currency), athHint, 1m));
        }

        if (crypto.Atl is { } atl)
        {
            InsightMetrics.Add(new("MÍNIMA HISTÓRICA (ATL)", BrlFormat.Price(atl, currency), FormatIsoDatePtBr(crypto.AtlDate), 0m));
        }

        if (crypto.Change7d is { } d7)
        {
            InsightMetrics.Add(new("VARIAÇÃO 7D", BrlFormat.Percent(d7), "última semana", d7 >= 0m ? 1m : -1m));
        }

        if (crypto.Change30d is { } d30)
        {
            InsightMetrics.Add(new("VARIAÇÃO 30D", BrlFormat.Percent(d30), "último mês", d30 >= 0m ? 1m : -1m));
        }

        if (crypto.Change1y is { } y1)
        {
            InsightMetrics.Add(new("VARIAÇÃO 1A", BrlFormat.Percent(y1), "últimos 12 meses", y1 >= 0m ? 1m : -1m));
        }

        if (crypto.CirculatingSupply is { } circ)
        {
            HasCryptoSupply = true;
            CryptoSupplyText = crypto.MaxSupply is { } max
                ? $"{BrlFormat.CompactNumber(circ)} / {BrlFormat.CompactNumber(max)} {ticker}"
                : $"{BrlFormat.CompactNumber(circ)} {ticker} · oferta sem teto fixo";

            if (crypto.SupplyIssuedPercent is { } issued)
            {
                HasCryptoSupplyPercent = true;
                CryptoSupplyPercent = Math.Clamp((double)issued, 0.0, 100.0);
                CryptoSupplyIssuedText = $"{BrlFormat.PercentPlain(issued)} da oferta máxima já emitida";
            }
            else
            {
                HasCryptoSupplyPercent = false;
                CryptoSupplyIssuedText = string.Empty;
            }
        }

        HasInsightMetrics = InsightMetrics.Count > 0 || HasCryptoSupply;

        if (crypto.SentimentUpPercent is { } up)
        {
            var clampedUp = Math.Clamp((double)up, 0.0, 100.0);
            var down = crypto.SentimentDownPercent is { } d ? Math.Clamp((double)d, 0.0, 100.0) : Math.Max(0.0, 100.0 - clampedUp);

            HasCommunitySentiment = true;
            CommunityUpText = $"{BrlFormat.PercentPlain((decimal)clampedUp)} otimista";
            CommunityDownText = $"{BrlFormat.PercentPlain((decimal)down)} pessimista";
            CommunityUpStar = new GridLength(Math.Max(0.1, clampedUp), GridUnitType.Star);
            CommunityDownStar = new GridLength(Math.Max(0.1, down), GridUnitType.Star);
        }

        if (crypto.FearGreedValue is { } fng)
        {
            HasFearGreed = true;
            FearGreedScoreText = fng.ToString(BrlFormat.Culture);
            FearGreedLabelText = crypto.FearGreedLabel ?? "Neutro";
            FearGreedPercent = Math.Clamp(fng, 0, 100);
            FearGreedTone = fng <= 30 ? -1m : fng >= 65 ? 1m : 0m;
        }

        HasCryptoSentiment = HasCommunitySentiment || HasFearGreed;

        foreach (var category in crypto.Categories)
        {
            AboutBadges.Add(category);
        }

        if (!string.IsNullOrWhiteSpace(crypto.GenesisDate))
        {
            AboutBadges.Add($"Gênese: {FormatIsoDatePtBr(crypto.GenesisDate)}");
        }

        AboutSubtitle = "Categorias e visão geral do projeto";
        AboutSummaryText = crypto.Summary;
        AboutWebsiteUrl = crypto.Website;
        HasAboutAsset = AboutBadges.Count > 0 || !string.IsNullOrWhiteSpace(AboutSummaryText) || HasAboutWebsite;
    }

    [RelayCommand]
    private void OpenExternalUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) ||
            (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
             !url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception)
        {
            // Sem navegador disponível: ignora silenciosamente.
        }
    }

    private static string FormatIsoDatePtBr(string? isoDate)
    {
        if (string.IsNullOrWhiteSpace(isoDate))
        {
            return string.Empty;
        }

        return DateOnly.TryParse(isoDate, out var parsed)
            ? parsed.ToString("dd/MM/yyyy", BrlFormat.Culture)
            : isoDate;
    }

    private static string FormatNewsMoment(DateTimeOffset publishedAt)
    {
        var local = publishedAt.ToLocalTime();
        var today = DateTimeOffset.Now.Date;

        if (local.Date == today)
        {
            return $"hoje, {local:HH:mm}";
        }

        if (local.Date == today.AddDays(-1))
        {
            return $"ontem, {local:HH:mm}";
        }

        return local.ToString("dd/MM, HH:mm", BrlFormat.Culture);
    }
}

/// <summary>Linha do histórico de proventos da ficha do ativo.</summary>
public sealed record DividendHistoryItem(string DateText, string AmountText, bool IsLatest);

/// <summary>Cartão de métrica fundamentalista ou de tokenomics.</summary>
public sealed record InsightMetricItem(string Label, string ValueText, string HintText, decimal Tone);

/// <summary>Notícia filtrada para o ativo aberto na tela de Mercado.</summary>
public sealed record AssetNewsItemView(string Title, string MetaText, string Url);

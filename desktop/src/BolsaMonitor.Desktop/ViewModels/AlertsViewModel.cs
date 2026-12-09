using System.Collections.ObjectModel;

using BolsaMonitor.Core.Alerts;
using BolsaMonitor.Core.Data;
using BolsaMonitor.Core.Formatting;
using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Models;
using BolsaMonitor.Core.Preferences;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BolsaMonitor.Desktop.ViewModels;

/// <summary>Alerta com a cotação atual já embutida (a tela mostra a distância até o alvo).</summary>
public sealed record AlertItem(
    Guid Id,
    string Ticker,
    AssetType AssetType,
    string ConditionLabel,
    decimal TargetPrice,
    bool IsActive,
    int CooldownMinutes,
    DateTimeOffset? LastNotifiedAt,
    decimal? CurrentPrice,
    decimal? DistancePercent,
    string TargetText,
    string CurrentText,
    string LastNotifiedText);

/// <summary>Linha do histórico de disparos.</summary>
public sealed record AlertEventItem(
    string Ticker,
    string Description,
    string Status,
    string StatusLabel,
    string CreatedAtText,
    string? Provider);

/// <summary>
/// Alertas: cadastro, lista com preço atual e histórico de disparos.
///
/// A checagem é idempotente (claim no banco), então rodar manualmente aqui não
/// gera risco de e-mail duplicado junto com o cron do servidor.
/// </summary>
public sealed partial class AlertsViewModel : PageViewModel
{
    private const int MaxEvents = 10;

    private readonly IAlertRepository _alerts;
    private readonly IMarketService _market;
    private readonly IAlertRunner _monitor;
    private readonly IUsdRateService _rates;
    private readonly DisplayCurrencyPreference _preference;
    private string? _selectedCryptoId;

    /// <summary>
    /// Recebe <see cref="IAlertRunner"/>, não o <see cref="AlertMonitor"/> concreto:
    /// no modo hospedado (padrão da release) quem roda a verificação é o servidor
    /// (<see cref="BolsaMonitor.Core.Api.ApiAlertRunner"/>) e o monitor local nem é
    /// registrado no container — pedir o tipo concreto quebrava a shell logo após
    /// o login.
    /// </summary>
    public AlertsViewModel(
        IAlertRepository alerts,
        IMarketService market,
        IAlertRunner monitor,
        IUsdRateService rates,
        DisplayCurrencyPreference preference)
    {
        _alerts = alerts;
        _market = market;
        _monitor = monitor;
        _rates = rates;
        _preference = preference;
        _selectedAssetType = AssetTypeOptions[0];
        _selectedCondition = ConditionOptions[0];
        _selectedCooldown = CooldownOptions[1];
        TickerSearch = new AssetSearchViewModel(_market, OnAssetSuggested, () => _selectedCryptoId = null);
    }

    public AssetSearchViewModel TickerSearch { get; }

    public override string Title => "Alertas";

    public override string Subtitle =>
        "Avisamos na área de notificação quando o ativo cruza o preço-alvo.";

    public ObservableCollection<AlertItem> Alerts { get; } = new();

    public ObservableCollection<AlertEventItem> Events { get; } = new();

    public ObservableCollection<AssetTypeOption> AssetTypeOptions { get; } = new()
    {
        new AssetTypeOption(AssetType.Stock, "Bolsa (ação / FII)", "PETR4"),
        new AssetTypeOption(AssetType.Crypto, "Criptomoeda", "BTC")
    };

    public ObservableCollection<ConditionOption> ConditionOptions { get; } = new()
    {
        new ConditionOption("above", "Subir acima de"),
        new ConditionOption("below", "Cair abaixo de")
    };

    public ObservableCollection<CooldownOption> CooldownOptions { get; } = new()
    {
        new CooldownOption(15, "15 minutos"),
        new CooldownOption(60, "1 hora"),
        new CooldownOption(240, "4 horas"),
        new CooldownOption(1440, "1 dia")
    };

    [ObservableProperty]
    private AssetTypeOption _selectedAssetType;

    [ObservableProperty]
    private ConditionOption _selectedCondition;

    [ObservableProperty]
    private CooldownOption _selectedCooldown;

    [ObservableProperty]
    private string _newTargetPrice = string.Empty;

    [ObservableProperty]
    private string? _formMessage;

    [ObservableProperty]
    private bool _formSucceeded;

    [ObservableProperty]
    private string? _runMessage;

    [ObservableProperty]
    private int _activeCount;

    [ObservableProperty]
    private string? _emailWarning;

    public bool HasAlerts => Alerts.Count > 0;

    public bool HasEvents => Events.Count > 0;

    /// <summary>
    /// Rótulo do campo de preço na moeda que será gravada: cripto segue
    /// Configurações, bolsa é sempre reais. Muda ao trocar o tipo de ativo.
    /// </summary>
    public string TargetPriceLabel =>
        $"Preço-alvo ({_preference.ForAsset(SelectedAssetType.Type).ToSymbol()})";

    partial void OnSelectedAssetTypeChanged(AssetTypeOption value)
    {
        if (value.Type == AssetType.Stock)
        {
            _selectedCryptoId = null;
        }

        OnPropertyChanged(nameof(TargetPriceLabel));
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
        var rows = await _alerts.ListAsync(cancellationToken).ConfigureAwait(true);

        var assets = rows
            .Select(row => new AssetRef(row.Ticker, AssetTypeExtensions.FromDbValue(row.AssetType), row.CryptoId))
            .ToList();

        var quotes = assets.Count > 0
            ? await _market.GetQuoteMapAsync(assets, cancellationToken).ConfigureAwait(true)
            : new Dictionary<string, Quote>();

        // Câmbio só é buscado quando algum alerta está em dólar.
        var needsUsd = rows.Any(row => row.TargetDisplayCurrency == DisplayCurrency.Usd);
        var usdBrl = needsUsd
            ? (await _rates.GetAsync(cancellationToken).ConfigureAwait(true))?.Rate
            : null;

        Alerts.Clear();

        foreach (var row in rows)
        {
            var assetType = AssetTypeExtensions.FromDbValue(row.AssetType);
            var key = $"{assetType}:{row.Ticker.ToUpperInvariant()}";
            quotes.TryGetValue(key, out var quote);

            var currency = row.TargetDisplayCurrency;

            // Preço atual na moeda do alvo — comparar real com dólar daria
            // uma distância que não existe.
            decimal? currentPrice = quote is null
                ? null
                : MoneyConverter.ConvertFromCode(quote.Price, quote.Currency, currency, usdBrl);

            decimal? distance = currentPrice is { } price && row.TargetPrice > 0m
                ? ((price - row.TargetPrice) / row.TargetPrice) * 100m
                : null;

            Alerts.Add(new AlertItem(
                row.Id,
                row.Ticker.ToUpperInvariant(),
                assetType,
                string.Equals(row.Condition, AlertEvaluator.Below, StringComparison.OrdinalIgnoreCase)
                    ? "Abaixo de"
                    : "Acima de",
                row.TargetPrice,
                row.IsActive,
                row.CooldownMinutes,
                row.LastNotifiedAt,
                currentPrice,
                distance,
                BrlFormat.Price(row.TargetPrice, currency),
                currentPrice is { } current ? BrlFormat.Price(current, currency) : "sem cotação",
                row.LastNotifiedAt is null
                    ? "nunca avisado"
                    : $"último aviso {BrlFormat.RelativeTime(row.LastNotifiedAt.Value)}"));
        }

        ActiveCount = rows.Count(row => row.IsActive);
        OnPropertyChanged(nameof(HasAlerts));

        var events = await _alerts.ListEventsAsync(MaxEvents, cancellationToken).ConfigureAwait(true);

        Events.Clear();

        foreach (var alertEvent in events)
        {
            var conditionLabel = string.Equals(alertEvent.Condition, AlertEvaluator.Below, StringComparison.OrdinalIgnoreCase)
                ? "abaixo de"
                : "acima de";

            var eventCurrency = alertEvent.TargetDisplayCurrency;

            Events.Add(new AlertEventItem(
                alertEvent.Ticker.ToUpperInvariant(),
                $"{conditionLabel} {BrlFormat.Price(alertEvent.TargetPrice, eventCurrency)} · " +
                $"atingiu {BrlFormat.Price(alertEvent.PriceAtTrigger, eventCurrency)}",
                alertEvent.Status,
                string.Equals(alertEvent.Status, "sent", StringComparison.OrdinalIgnoreCase) ? "enviado" : "falhou",
                BrlFormat.DateTime(alertEvent.CreatedAt),
                alertEvent.Provider));
        }

        OnPropertyChanged(nameof(HasEvents));
    }

    [RelayCommand]
    private Task RefreshAsync() => LoadAsync();

    [RelayCommand]
    private async Task CreateAlertAsync()
    {
        FormMessage = null;
        FormSucceeded = false;

        var ticker = TickerSearch.Query.Trim().ToUpperInvariant();

        if (ticker.Length == 0)
        {
            FormMessage = "Informe o código do ativo.";

            return;
        }

        if (!BrlFormat.TryParseDecimal(NewTargetPrice, out var targetPrice) ||
            !AlertEvaluator.IsValidTargetPrice(targetPrice))
        {
            FormMessage = "Informe um preço-alvo maior que zero.";

            return;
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
                FormMessage = $"Não encontramos \"{ticker}\". Confira o código do ativo.";

                return;
            }

            if (assetType == AssetType.Crypto && string.IsNullOrWhiteSpace(asset.CryptoId))
            {
                FormMessage = "Não foi possível identificar essa criptomoeda. Verifique o código.";

                return;
            }

            // A moeda do alvo é a mesma do campo: cripto segue Configurações,
            // B3 fica em reais. Gravar a moeda junto evita que "BTC acima de
            // 90.000" vire reais sem ninguém perceber.
            var targetCurrency = _preference.ForAsset(assetType);

            await _alerts
                .CreateAsync(
                    new NewAlert(
                        asset.Ticker,
                        assetType,
                        asset.CryptoId,
                        AlertEvaluator.NormalizeCondition(SelectedCondition.Value),
                        targetPrice,
                        targetCurrency,
                        SelectedCooldown.Minutes),
                    CancellationToken.None)
                .ConfigureAwait(true);

            FormSucceeded = true;
            FormMessage =
                $"Alerta criado para {asset.Ticker}: avisamos quando " +
                $"{AlertEvaluator.DescribeCondition(SelectedCondition.Value)} " +
                $"{BrlFormat.Price(targetPrice, targetCurrency)}.";

            TickerSearch.SetQuerySilently(string.Empty);
            _selectedCryptoId = null;
            NewTargetPrice = string.Empty;

            await LoadDataAsync(CancellationToken.None).ConfigureAwait(true);
        }).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task ToggleAlertAsync(AlertItem? item)
    {
        if (item is null)
        {
            return;
        }

        await RunGuardedAsync(async () =>
        {
            await _alerts.SetActiveAsync(item.Id, !item.IsActive, CancellationToken.None).ConfigureAwait(true);
            await LoadDataAsync(CancellationToken.None).ConfigureAwait(true);
        }).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task DeleteAlertAsync(AlertItem? item)
    {
        if (item is null)
        {
            return;
        }

        await RunGuardedAsync(async () =>
        {
            await _alerts.DeleteAsync(item.Id, CancellationToken.None).ConfigureAwait(true);
            await LoadDataAsync(CancellationToken.None).ConfigureAwait(true);
        }).ConfigureAwait(true);
    }

    /// <summary>Verificação manual — o mesmo fluxo que o timer executa a cada 5 minutos.</summary>
    [RelayCommand]
    private async Task CheckNowAsync()
    {
        RunMessage = null;

        await RunGuardedAsync(async () =>
        {
            var summary = await _monitor.RunOnceAsync(CancellationToken.None).ConfigureAwait(true);

            // `Notifications` é o que virou aviso na área de notificação — pode
            // haver disparo sem e-mail (servidor sem provedor configurado), e
            // nesse caso `Sent` fica em zero mesmo com alerta entregue.
            var notified = summary.Notifications?.Count ?? 0;

            RunMessage = summary switch
            {
                { Failed: > 0 } => $"Falha ao enviar {summary.Failed} e-mail(s): {summary.LastError}",
                { Sent: > 0 } => $"{summary.Sent} alerta(s) disparado(s) — e-mail enviado.",
                _ when notified > 0 => $"{notified} alerta(s) disparado(s) — notificação enviada.",
                { Checked: 0 } => "Nenhum alerta ativo para verificar.",
                _ => $"{summary.Checked} alerta(s) verificado(s), nenhum atingiu o alvo."
            };

            await LoadDataAsync(CancellationToken.None).ConfigureAwait(true);
        }).ConfigureAwait(true);
    }

    /// <summary>Chamado pela shell ao iniciar, para avisar sobre e-mail não configurado.</summary>
    public void SetEmailWarning(string? warning) => EmailWarning = warning;
}

public sealed record ConditionOption(string Value, string Label)
{
    public override string ToString() => Label;
}

public sealed record CooldownOption(int Minutes, string Label)
{
    public override string ToString() => Label;
}

using System.Collections.ObjectModel;

using BolsaMonitor.Core.Formatting;
using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Models;
using BolsaMonitor.Core.Options;
using BolsaMonitor.Core.Preferences;
using BolsaMonitor.Core.Updates;
using BolsaMonitor.Desktop.Updates;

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
/// Configurações — moeda, câmbio, versão do app e como as moedas funcionam.
///
///  1. **moeda da cripto**: a escolha grava em <see cref="DisplayCurrencyPreference"/>
///     e vale imediatamente em Mercado, Painel e Carteira;
///  2. **atualizações**: a versão instalada, a consulta ao GitHub e o botão que
///     baixa, aplica e reabre o app;
///  3. **câmbio**: a taxa que as conversões usam, com fonte e data de referência;
///  4. **como as moedas funcionam**: o que muda e o que nunca muda.
///
/// A B3 não é afetada por nada aqui — ações e FIIs seguem em reais.
/// </summary>
public sealed partial class SettingsViewModel : PageViewModel
{
    /// <summary>Quantas linhas das notas da release cabem no card.</summary>
    private const int MaxNoteLines = 6;

    private readonly DisplayCurrencyPreference _preference;
    private readonly IUsdRateService _usdRate;
    private readonly AppOptions _options;
    private readonly IUpdateService _updates;
    private readonly IUpdateInstaller _installer;

    /// <summary>Release encontrada na última consulta; nula antes de consultar.</summary>
    private UpdateRelease? _latest;

    public SettingsViewModel(
        DisplayCurrencyPreference preference,
        IUsdRateService usdRate,
        AppOptions options,
        IUpdateService updates,
        IUpdateInstaller installer)
    {
        _preference = preference;
        _usdRate = usdRate;
        _options = options;
        _updates = updates;
        _installer = installer;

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

    /// <summary>Versão do executável em execução, do jeito que o release anuncia.</summary>
    public string InstalledVersionText => $"Versão {_updates.InstalledVersion} instalada";

    [ObservableProperty]
    private string _updateStatus = "Verifique se existe versão nova do Bolsa Monitor.";

    [ObservableProperty]
    private string? _updateNotes;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInstallUpdate))]
    private bool _hasUpdate;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInstallUpdate))]
    [NotifyPropertyChangedFor(nameof(IsUpdateBusy))]
    private bool _isCheckingUpdate;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanInstallUpdate))]
    [NotifyPropertyChangedFor(nameof(IsUpdateBusy))]
    private bool _isInstallingUpdate;

    /// <summary>Só dá para baixar quando há versão nova e nada está em curso.</summary>
    public bool CanInstallUpdate => HasUpdate && !IsCheckingUpdate && !IsInstallingUpdate;

    public bool IsUpdateBusy => IsCheckingUpdate || IsInstallingUpdate;

    /// <summary>
    /// Como as telas se atualizam. O número vem do mesmo `AutoRefreshMinutes` que
    /// o timer da janela usa: mudar o appsettings muda este texto junto, sem
    /// prometer uma cadência que o app não cumpre.
    /// </summary>
    public string RefreshCadenceText =>
        $"Painel, Mercado, Carteira e Alertas releem os dados sozinhos a cada {_options.EffectiveAutoRefreshMinutes} minutos, " +
        "como na versão web — o range do gráfico e o formulário em preenchimento continuam como estão. " +
        "O botão Atualizar força uma leitura imediata.";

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

    /// <summary>
    /// Consulta o GitHub e diz se a versão instalada ficou para trás. Silenciosa
    /// por natureza: o resultado aparece no texto do card, sem caixa de diálogo.
    /// </summary>
    [RelayCommand]
    private async Task CheckForUpdatesAsync()
    {
        if (IsUpdateBusy)
        {
            return;
        }

        IsCheckingUpdate = true;
        UpdateStatus = "Consultando a versão mais recente…";
        UpdateNotes = null;

        try
        {
            var release = await _updates.FindLatestAsync().ConfigureAwait(true);
            _latest = release;

            if (release is null)
            {
                HasUpdate = false;
                UpdateStatus = "Nenhuma versão publicada foi encontrada.";

                return;
            }

            if (!release.Version.IsNewerThan(_updates.InstalledVersion))
            {
                HasUpdate = false;
                UpdateStatus = release.Version == _updates.InstalledVersion
                    ? $"Você está na versão mais recente ({release.Version})."
                    : $"Sua versão ({_updates.InstalledVersion}) é mais nova que a publicada ({release.Version}).";

                return;
            }

            if (release.PreferredAsset is not { } asset)
            {
                HasUpdate = false;
                UpdateStatus = $"A versão {release.Version} existe, mas sem instalador para Windows x64.";

                return;
            }

            HasUpdate = true;
            UpdateStatus = $"Versão {release.Version} disponível ({FormatSize(asset.SizeBytes)}).";
            UpdateNotes = BuildNotes(release);
        }
        catch (Exception exception)
        {
            HasUpdate = false;
            UpdateStatus = $"Não foi possível verificar: {exception.Message}";
        }
        finally
        {
            IsCheckingUpdate = false;
        }
    }

    /// <summary>
    /// Baixa o instalador e entrega para o script que fecha, aplica e reabre o
    /// app. Desta janela não se volta depois do download: o processo encerra para
    /// liberar o `.exe`.
    /// </summary>
    [RelayCommand]
    private async Task InstallUpdateAsync()
    {
        if (!CanInstallUpdate || _latest?.PreferredAsset is not { } asset)
        {
            return;
        }

        IsInstallingUpdate = true;

        try
        {
            var progress = new Progress<double>(value =>
                UpdateStatus = $"Baixando {asset.Name}… {value * 100:0}%");

            var file = await _updates.DownloadAsync(asset, progress).ConfigureAwait(true);

            UpdateStatus = "Fechando para instalar. O app reabre sozinho.";

            _installer.InstallAndRestart(file);
        }
        catch (Exception exception)
        {
            UpdateStatus = $"Não foi possível baixar: {exception.Message}";
            IsInstallingUpdate = false;
        }
    }

    private void Select(DisplayCurrency currency)
    {
        CurrentCurrencyLabel = currency.ToDisplayLabel();

        foreach (var option in CurrencyOptions)
        {
            option.IsSelected = option.Currency == currency;
        }
    }

    private static string FormatSize(long bytes) => bytes <= 0
        ? "tamanho desconhecido"
        : $"{bytes / 1024d / 1024d:0.0} MB";

    /// <summary>
    /// Primeiras linhas das notas da release: o corpo do GitHub vem em markdown
    /// completo e cabeçalho de seção não ajuda num card estreito.
    /// </summary>
    private static string? BuildNotes(UpdateRelease release)
    {
        if (string.IsNullOrWhiteSpace(release.Notes))
        {
            return null;
        }

        var lines = release.Notes
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => !line.StartsWith('#'))
            .Take(MaxNoteLines);

        var summary = string.Join(Environment.NewLine, lines).Trim();

        return summary.Length == 0 ? null : summary;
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

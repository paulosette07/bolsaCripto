using System.Collections.ObjectModel;
using System.ComponentModel;

using BolsaMonitor.Core.Alerts;
using BolsaMonitor.Core.Data;
using BolsaMonitor.Core.Options;
using BolsaMonitor.Core.Preferences;
using BolsaMonitor.Core.Updates;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BolsaMonitor.Desktop.ViewModels;

/// <summary>
/// Item da navegação lateral, com estado ativo próprio.
///
/// O ícone é a mesma geometria para os dois estados do menu: aberto, ele fica à
/// esquerda do rótulo; retraído, é a única coisa que sobra — por isso todo item
/// tem ícone, não só uma decoração opcional.
/// </summary>
public sealed partial class NavItem : ObservableObject
{
    public NavItem(string key, string label, string iconData)
    {
        Key = key;
        Label = label;
        IconData = iconData;
    }

    public string Key { get; }

    public string Label { get; }

    /// <summary>Traçado do ícone, em `Path.Data` (viewbox 24×24, só contorno).</summary>
    public string IconData { get; }

    [ObservableProperty]
    private bool _isActive;

    /// <summary>Menu retraído: o rótulo sai, o ícone fica.</summary>
    [ObservableProperty]
    private bool _isCollapsed;
}

/// <summary>
/// Moldura do app logado: navegação entre as quatro telas, dados do usuário,
/// verificação periódica de alertas e saída da conta.
///
/// O timer fica na janela (code-behind) e chama `CheckAlertsAsync` — a ViewModel
/// não conhece o Dispatcher do WPF.
/// </summary>
public sealed partial class ShellViewModel : ObservableObject
{
    private readonly AppOptions _options;
    private readonly ISessionService _gateway;
    private readonly IAlertRunner _monitor;
    private readonly DashboardViewModel _dashboard;
    private readonly MarketViewModel _market;
    private readonly PortfolioViewModel _portfolio;
    private readonly AlertsViewModel _alerts;
    private readonly SettingsViewModel _settings;
    private readonly DisplayCurrencyPreference _preference;
    private readonly SidebarPreference _sidebarPreference;
    private readonly IUpdateService _updates;

    public ShellViewModel(
        AppOptions options,
        ISessionService gateway,
        IAlertRunner monitor,
        RateTickerViewModel rateTicker,
        DashboardViewModel dashboard,
        MarketViewModel market,
        PortfolioViewModel portfolio,
        AlertsViewModel alerts,
        SettingsViewModel settings,
        DisplayCurrencyPreference preference,
        SidebarPreference sidebarPreference,
        IUpdateService updates)
    {
        _options = options;
        _gateway = gateway;
        _monitor = monitor;
        RateTicker = rateTicker;
        _dashboard = dashboard;
        _market = market;
        _portfolio = portfolio;
        _alerts = alerts;
        _settings = settings;
        _preference = preference;
        _sidebarPreference = sidebarPreference;
        _updates = updates;

        NavItems = new ObservableCollection<NavItem>
        {
            new("dashboard", "Painel", NavIcons.Dashboard),
            new("market", "Mercado", NavIcons.Market),
            new("portfolio", "Carteira", NavIcons.Portfolio),
            new("alerts", "Alertas", NavIcons.Alerts),
            new("config", "Configurações", NavIcons.Settings)
        };

        _currentPage = _dashboard;
        _selectedNavKey = "dashboard";
        NavItems[0].IsActive = true;

        // O estado do menu vem da conta e é lido aqui, antes de a janela
        // aparecer: aplicar no `InitializeAsync` faria a barra abrir cheia e
        // encolher na frente do usuário.
        _sidebarPreference.BindUser(gateway.Email);
        _isSidebarCollapsed = _sidebarPreference.IsCollapsed;

        foreach (var item in NavItems)
        {
            item.IsCollapsed = _isSidebarCollapsed;
        }

        AlertStatus = $"Alertas: verificando a cada {AlertPollMinutes} minutos.";
        RefreshStatusText = DescribeIdleStatus();

        AttachPage(_dashboard);
    }

    /// <summary>Página atualmente inscrita nos eventos de recarga.</summary>
    private PageViewModel? _attachedPage;

    /// <summary>Disparado quando o usuário sai — a janela volta para o login.</summary>
    public event EventHandler? SignedOut;

    public ObservableCollection<NavItem> NavItems { get; }

    /// <summary>Faixa fixa do dólar, exibida no rodapé da shell.</summary>
    public RateTickerViewModel RateTicker { get; }

    [ObservableProperty]
    private PageViewModel _currentPage;

    [ObservableProperty]
    private string _selectedNavKey;

    [ObservableProperty]
    private string _userName = string.Empty;

    [ObservableProperty]
    private string _userInitials = "?";

    [ObservableProperty]
    private string _userEmail = string.Empty;

    /// <summary>
    /// Situação do refresh automático no rodapé: "Atualiza sozinho a cada 5
    /// min" antes da primeira leitura, "Atualizado às 14:32 · a cada 5 min"
    /// depois. É o equivalente ao texto que a web mostra ao lado de Atualizar.
    /// </summary>
    [ObservableProperty]
    private string _refreshStatusText = string.Empty;

    [ObservableProperty]
    private bool _isRefreshingPage;

    [ObservableProperty]
    private string _alertStatus = string.Empty;

    [ObservableProperty]
    private bool _isCheckingAlerts;

    /// <summary>
    /// Menu lateral retraído: a coluna encolhe para a largura dos ícones e os
    /// rótulos saem de cena. Persistido por conta em `SidebarPreference`.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SidebarToggleToolTip))]
    [NotifyPropertyChangedFor(nameof(SidebarToggleIconData))]
    private bool _isSidebarCollapsed;

    /// <summary>Dica do botão: o que o clique vai fazer, não o estado atual.</summary>
    public string SidebarToggleToolTip =>
        IsSidebarCollapsed ? "Expandir menu" : "Retrair menu";

    /// <summary>Seta do botão: aponta para o lado em que o menu vai ficar.</summary>
    public string SidebarToggleIconData =>
        IsSidebarCollapsed ? NavIcons.ChevronRight : NavIcons.ChevronLeft;

    /// <summary>Ícone do botão Sair (com o menu retraído, é o botão inteiro).</summary>
    public string SignOutIconData => NavIcons.SignOut;

    /// <summary>
    /// Retrai/expande o menu. Cada item carrega o próprio `IsCollapsed` para o
    /// DataTemplate esconder o rótulo sem `RelativeSource` até a shell.
    /// </summary>
    [RelayCommand]
    private void ToggleSidebar()
    {
        IsSidebarCollapsed = !IsSidebarCollapsed;

        foreach (var item in NavItems)
        {
            item.IsCollapsed = IsSidebarCollapsed;
        }

        _sidebarPreference.Set(IsSidebarCollapsed);
    }

    /// <summary>Cadência do refresh automático, vinda de `appsettings`.</summary>
    public int AutoRefreshMinutes => _options.EffectiveAutoRefreshMinutes;

    /// <summary>Cadência da verificação de alertas, vinda de `appsettings`.</summary>
    public int AlertPollMinutes => _options.EffectiveAlertPollMinutes;

    [ObservableProperty]
    private string? _toastMessage;

    public string CurrentTitle => CurrentPage.Title;

    public string CurrentSubtitle => CurrentPage.Subtitle;

    public bool IsCurrentPageBusy => CurrentPage.IsBusy;

    /// <summary>
    /// A página aberta mudou: os eventos de recarga vão para a nova tela. Um
    /// refresh que terminar depois da troca continua atualizando a página que
    /// o disparou, sem mexer no rodapé da tela nova.
    /// </summary>
    partial void OnCurrentPageChanged(PageViewModel value)
    {
        DetachPage(_attachedPage);
        AttachPage(value);
        UpdateRefreshStatus();
    }

    partial void OnIsRefreshingPageChanged(bool value) => UpdateRefreshStatus();

    /// <summary>Carrega o usuário, avisa sobre e-mail e abre o painel.</summary>
    public async Task InitializeAsync()
    {
        UserEmail = _gateway.Email ?? string.Empty;
        UserName = string.IsNullOrWhiteSpace(_gateway.FullName)
            ? UserEmail.Split('@')[0]
            : _gateway.FullName!;

        UserInitials = BuildInitials(UserName);

        // A moeda da cripto é uma preferência da conta: carrega agora, antes de
        // a primeira página pedir cotação.
        _preference.BindUser(_gateway.Email);
        _preference.Changed += OnDisplayCurrencyChanged;

        // No modo hospedado quem envia o e-mail é o servidor, então a ausência
        // de Resend/SMTP aqui não é problema — avisar seria ruído.
        _alerts.SetEmailWarning(!_options.UseHostedApi && !_options.IsEmailConfigured
            ? "E-mail não configurado: os alertas ainda aparecem na área de notificação do Windows, mas o e-mail não sai até você preencher ResendApiKey ou Smtp no appsettings.json."
            : null);

        await Task.WhenAll(RateTicker.RefreshAsync(), CurrentPage.LoadAsync()).ConfigureAwait(true);

        // Uma consulta só, fora do caminho crítico: se houver versão nova, o
        // aviso aparece no rodapé e a tela de Configurações já sabe o que baixar.
        _ = AnnouncePendingUpdateAsync();
    }

    /// <summary>
    /// Procura versão nova em silêncio. Falha de rede ou rate limit do GitHub não
    /// vira mensagem: o usuário não pediu nada ainda, e a tela de Configurações
    /// tem o botão que mostra o erro quando ele pedir.
    /// </summary>
    private async Task AnnouncePendingUpdateAsync()
    {
        try
        {
            var release = await _updates.FindLatestAsync().ConfigureAwait(true);

            if (release is null || !release.Version.IsNewerThan(_updates.InstalledVersion))
            {
                return;
            }

            ToastMessage = $"Versão {release.Version} disponível — veja Configurações para atualizar.";
        }
        catch
        {
            // Sem internet, 403 de rate limit: segue a vida sem avisar.
        }
    }

    [RelayCommand]
    private async Task NavigateAsync(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return;
        }

        var next = key switch
        {
            "market" => (PageViewModel)_market,
            "portfolio" => _portfolio,
            "alerts" => _alerts,
            "config" => _settings,
            _ => _dashboard
        };

        if (ReferenceEquals(next, CurrentPage))
        {
            await next.LoadAsync().ConfigureAwait(true);

            return;
        }

        SelectedNavKey = key;

        foreach (var item in NavItems)
        {
            item.IsActive = string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase);
        }

        CurrentPage = next;
        OnPropertyChanged(nameof(CurrentTitle));
        OnPropertyChanged(nameof(CurrentSubtitle));

        await next.LoadAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// Botão *Atualizar* da shell: relê a página aberta e a faixa do dólar agora,
    /// com o mesmo carinho do refresh automático (nada do que está digitado some).
    /// </summary>
    [RelayCommand]
    private async Task RefreshAsync()
    {
        await Task.WhenAll(CurrentPage.LoadAsync(), RateTicker.RefreshAsync()).ConfigureAwait(true);
    }

    /// <summary>
    /// Uma rodada do refresh automático — o equivalente desktop do
    /// `router.refresh()` que a web dispara a cada 5 minutos.
    ///
    /// Recarrega a página aberta e a faixa do dólar em segundo plano: sem tela de
    /// carregamento, sem perder o range do gráfico nem o formulário em
    /// preenchimento. Se o usuário estiver no meio de uma ação, a rodada é
    /// descartada e a próxima acontece no intervalo seguinte.
    /// </summary>
    public async Task AutoRefreshAsync()
    {
        if (IsRefreshingPage || CurrentPage.IsBusy)
        {
            return;
        }

        IsRefreshingPage = true;

        try
        {
            await Task.WhenAll(
                    CurrentPage.RefreshInBackgroundAsync(),
                    RateTicker.RefreshAsync())
                .ConfigureAwait(true);
        }
        finally
        {
            IsRefreshingPage = false;
        }
    }

    private void AttachPage(PageViewModel page)
    {
        _attachedPage = page;

        page.Loaded += OnPageLoaded;
        page.BackgroundRefreshFailed += OnPageRefreshFailed;
        page.PropertyChanged += OnPagePropertyChanged;
    }

    private void DetachPage(PageViewModel? page)
    {
        if (page is null)
        {
            return;
        }

        page.Loaded -= OnPageLoaded;
        page.BackgroundRefreshFailed -= OnPageRefreshFailed;
        page.PropertyChanged -= OnPagePropertyChanged;

        if (ReferenceEquals(_attachedPage, page))
        {
            _attachedPage = null;
        }
    }

    private void OnPageLoaded(object? sender, EventArgs e)
    {
        if (ReferenceEquals(sender, CurrentPage))
        {
            UpdateRefreshStatus();
        }
    }

    private void OnPagePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!ReferenceEquals(sender, CurrentPage))
        {
            return;
        }

        if (e.PropertyName is nameof(PageViewModel.LastLoadedAt) or nameof(PageViewModel.IsRefreshing))
        {
            UpdateRefreshStatus();
        }
    }

    /// <summary>
    /// A recarga automática falhou: a tela mantém os dados anteriores. O rodapé
    /// avisa que este ciclo não passou — silêncio faria o preço parecer fresco.
    /// </summary>
    private void OnPageRefreshFailed(object? sender, string message)
    {
        if (ReferenceEquals(sender, CurrentPage))
        {
            RefreshStatusText = $"Sem atualização às {DateTimeOffset.Now:HH:mm} · {message}";
        }
    }

    private void UpdateRefreshStatus()
    {
        if (IsRefreshingPage || CurrentPage.IsRefreshing)
        {
            RefreshStatusText = "Atualizando dados…";

            return;
        }

        RefreshStatusText = CurrentPage.LastLoadedAt is { } loadedAt
            ? $"Atualizado às {loadedAt:HH:mm} · a cada {AutoRefreshMinutes} min"
            : DescribeIdleStatus();
    }

    private string DescribeIdleStatus() => $"Atualiza sozinho a cada {AutoRefreshMinutes} min";

    /// <summary>
    /// A moeda mudou em Configurações: a página aberta precisa recarregar, porque
    /// preço, patrimônio e resultado de cripto passam a ser exibidos na outra
    /// moeda. As demais recarregam sozinhas ao serem abertas.
    /// </summary>
    private async void OnDisplayCurrencyChanged(object? sender, EventArgs e)
    {
        try
        {
            await CurrentPage.LoadAsync().ConfigureAwait(true);
        }
        catch (Exception exception)
        {
            // A troca de moeda não pode derrubar a shell; o erro aparece na página.
            ToastMessage = $"Não foi possível recarregar a tela: {exception.Message}";
        }
    }

    /// <summary>Uma rodada de verificação de alertas (timer da janela ou botão manual).</summary>
    public async Task CheckAlertsAsync(bool announce = false)
    {
        if (IsCheckingAlerts || _gateway.Email is null)
        {
            return;
        }

        IsCheckingAlerts = true;
        AlertStatus = "Verificando alertas…";

        try
        {
            var summary = await _monitor.RunOnceAsync().ConfigureAwait(true);

            // `Notifications` são os disparos que viraram aviso na área de
            // notificação. Pode haver alerta entregue sem e-mail (servidor sem
            // provedor configurado), e aí `Sent` fica em zero.
            var notified = summary.Notifications?.Count ?? 0;

            AlertStatus = summary switch
            {
                { Failed: > 0 } => $"Falha ao enviar: {summary.LastError}",
                { Sent: > 0 } => $"{summary.Sent} alerta(s) enviado(s) agora.",
                _ when notified > 0 => $"{notified} alerta(s) disparado(s) — notificação enviada.",
                _ => $"Alertas em dia · verificado {DateTimeOffset.Now:HH:mm}"
            };

            if (summary.Sent > 0 || notified > 0 || announce)
            {
                ToastMessage = AlertStatus;
            }
        }
        catch (Exception exception)
        {
            AlertStatus = $"Não foi possível verificar alertas: {exception.Message}";
        }
        finally
        {
            IsCheckingAlerts = false;
        }
    }

    [RelayCommand]
    private async Task SignOutAsync()
    {
        await _gateway.SignOutAsync().ConfigureAwait(true);
        SignedOut?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void DismissToast() => ToastMessage = null;

    private static string BuildInitials(string name)
    {
        var parts = name
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(part => part.Length > 0)
            .Take(2)
            .Select(part => char.ToUpperInvariant(part[0]))
            .ToArray();

        return parts.Length == 0 ? "?" : new string(parts);
    }
}

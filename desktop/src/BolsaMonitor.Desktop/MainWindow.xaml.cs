using System.Windows;
using System.Windows.Threading;

using BolsaMonitor.Desktop.Interop;
using BolsaMonitor.Desktop.ViewModels;

namespace BolsaMonitor.Desktop;

/// <summary>
/// Moldura do app logado.
///
/// Os timers vivem aqui (e não nas ViewModels) porque dependem do
/// `DispatcherTimer` do WPF: assim as ViewModels continuam testáveis e sem
/// dependência de UI.
///
/// São dois, com cadências independentes em `appsettings.json`:
///
///  - **refresh dos dados** (`AutoRefreshMinutes`, 5 por padrão): relê a página
///    aberta e a faixa do dólar, sem tela de carregamento — é o mesmo ritmo que
///    a web usa com `router.refresh()`;
///  - **verificação de alertas** (`AlertPollMinutes`): o cron do servidor já
///    cobre a nuvem, este timer garante o funcionamento com o app como único
///    cliente.
///
/// Com a janela minimizada os dois param: nada está sendo lido na tela, e o
/// navegador também estrangula o refresh da aba em segundo plano. Restaurar a
/// janela relê na hora, que é justamente quando o usuário quer o preço atual.
/// </summary>
public partial class MainWindow : Window
{
    private readonly ShellViewModel _viewModel;
    private readonly DispatcherTimer _alertTimer;
    private readonly DispatcherTimer _refreshTimer;

    public MainWindow(ShellViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;

        InitializeComponent();

        DarkTitleBar.Apply(this);

        _alertTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(viewModel.AlertPollMinutes)
        };

        _alertTimer.Tick += OnAlertTimerTick;

        _refreshTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMinutes(viewModel.AutoRefreshMinutes)
        };

        _refreshTimer.Tick += OnRefreshTimerTick;

        _viewModel.SignedOut += OnSignedOut;
        Loaded += OnLoaded;
        StateChanged += OnWindowStateChanged;
        Closed += OnClosed;
    }

    /// <summary>Verdadeiro quando a janela fechou por logout (o app volta ao login).</summary>
    public bool SignedOut { get; private set; }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await _viewModel.InitializeAsync();

            _alertTimer.Start();
            _refreshTimer.Start();

            // Primeira verificação logo após abrir: um alerta pode ter disparado
            // enquanto o app estava fechado.
            await _viewModel.CheckAlertsAsync();
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                this,
                $"Não foi possível carregar os dados: {exception.Message}",
                "Bolsa Monitor",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private async void OnAlertTimerTick(object? sender, EventArgs e) =>
        await _viewModel.CheckAlertsAsync();

    /// <summary>
    /// Rodada de 5 minutos: a página aberta e a faixa do dólar releem sozinhas.
    /// A ViewModel cuida do estado (o que está digitado não se perde) e decide se
    /// esta rodada deve ser pulada — aqui só disparamos.
    /// </summary>
    private async void OnRefreshTimerTick(object? sender, EventArgs e) =>
        await _viewModel.AutoRefreshAsync();

    /// <summary>
    /// Minimizado ninguém está olhando o preço: os timers param e voltam (com
    /// leitura imediata) quando a janela reaparece.
    /// </summary>
    private async void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized)
        {
            _alertTimer.Stop();
            _refreshTimer.Stop();

            return;
        }

        if (_refreshTimer.IsEnabled)
        {
            return;
        }

        _alertTimer.Start();
        _refreshTimer.Start();

        await _viewModel.AutoRefreshAsync();
    }

    private void OnSignedOut(object? sender, EventArgs e)
    {
        SignedOut = true;
        Close();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _alertTimer.Stop();
        _alertTimer.Tick -= OnAlertTimerTick;

        _refreshTimer.Stop();
        _refreshTimer.Tick -= OnRefreshTimerTick;

        StateChanged -= OnWindowStateChanged;
        _viewModel.SignedOut -= OnSignedOut;
    }
}

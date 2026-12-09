using System.Net.Http;
using System.Windows;

using BolsaMonitor.Core.Alerts;
using BolsaMonitor.Core.Api;
using BolsaMonitor.Core.Data;
using BolsaMonitor.Core.Email;
using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.News;
using BolsaMonitor.Core.Options;
using BolsaMonitor.Core.Persistence;
using BolsaMonitor.Core.Preferences;
using BolsaMonitor.Core.Updates;
using BolsaMonitor.Desktop.Demo;
using BolsaMonitor.Desktop.Notifications;
using BolsaMonitor.Desktop.Updates;
using BolsaMonitor.Desktop.ViewModels;
using BolsaMonitor.Desktop.Views;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BolsaMonitor.Desktop;

/// <summary>
/// Composition root do app.
///
/// Não usamos `StartupUri`: o fluxo de abertura depende da sessão salva — se o
/// token ainda vale, entra direto na shell; senão, mostra o login.
///
/// Há **três** montagens possíveis, escolhidas aqui e em nenhum outro lugar:
///
///  - `--demo`: dados fictícios, sem rede e sem Supabase;
///  - **hospedado** (padrão da release): `ApiBaseUrl` preenchido, dados vindos
///    do servidor do Bolsa Monitor com o token do usuário;
///  - **direto**: `ApiBaseUrl` vazio, o app fala com Brapi/CoinGecko/Yahoo/BCB
///    e envia e-mail com as credenciais do próprio `appsettings.json`.
///
/// A regra que mantém os três honestos: nada acima desta classe sabe de onde o
/// número veio. As ViewModels recebem `IMarketService`/`IMacroService`/
/// `INewsService`/`IUsdRateService`/`IAlertRunner` e pronto.
/// </summary>
public partial class App : Application
{
    private const string DemoSwitch = "--demo";

    private ServiceProvider? _services;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            var options = LoadOptions();
            var isDemo = e.Args.Any(argument =>
                string.Equals(argument, DemoSwitch, StringComparison.OrdinalIgnoreCase));

            _services = BuildServices(options, isDemo);

            if (isDemo)
            {
                // Modo demonstração: identidade fictícia e dados em memória, sem
                // rede. Serve para inspecionar as telas e para testes manuais.
                _services.GetRequiredService<SupabaseGateway>()
                    .UseDemoIdentity("11111111-1111-1111-1111-111111111111", "demo@bolsamonitor.app", "Ana Ribeiro");

                ShowShell();

                return;
            }

            var login = _services.GetRequiredService<LoginViewModel>();

            if (await login.TryRestoreAsync())
            {
                ShowShell();

                return;
            }

            ShowLogin();
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"Não foi possível iniciar o Bolsa Monitor.\n\n{exception.Message}",
                "Bolsa Monitor",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();

        base.OnExit(e);
    }

    private void ShowLogin()
    {
        var viewModel = _services!.GetRequiredService<LoginViewModel>();
        var window = new LoginWindow(viewModel);

        // `ShutdownMode` é `OnExplicitShutdown` (App.xaml) justamente porque
        // aqui a janela de login fecha para dar lugar à shell: com o padrão
        // `OnLastWindowClose` o simples fato de a coleção de janelas ficar
        // vazia por um instante encerrava o processo antes da shell aparecer.
        var authenticated = window.ShowDialog() == true && window.Authenticated;

        if (!authenticated)
        {
            // Fechou o login sem entrar (X ou Alt+F4): aí sim o app termina.
            Shutdown();

            return;
        }

        ShowShell();
    }

    private void ShowShell()
    {
        var viewModel = _services!.GetRequiredService<ShellViewModel>();
        var window = new MainWindow(viewModel);

        MainWindow = window;

        // Logout volta ao login; fechar a janela encerra o app.
        window.Closed += (_, _) =>
        {
            if (!window.SignedOut)
            {
                Shutdown();

                return;
            }

            // O login entra pela fila do Dispatcher: abrir um `ShowDialog` de
            // dentro do `Closed` deixaria a janela nova presa ao fechamento da
            // antiga (e, no caminho inverso, mataria o processo).
            Dispatcher.BeginInvoke(new Action(ShowLogin));
        };

        window.Show();
    }

    /// <summary>
    /// Ordem de precedência, do mais fraco ao mais forte:
    ///
    ///  1. `appsettings.defaults.json` — versionado, só dados públicos; é o que
    ///     faz a release abrir já em modo hospedado, sem arquivo de configuração;
    ///  2. `appsettings.json` — opcional, do usuário; sobrescreve os defaults
    ///     (é aqui que entra um BrapiToken ou um ApiBaseUrl próprio);
    ///  3. variáveis de ambiente com prefixo `BOLSAMONITOR_` — para CI.
    /// </summary>
    private static AppOptions LoadOptions()
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.defaults.json", optional: true, reloadOnChange: false)
            .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
            .AddEnvironmentVariables("BOLSAMONITOR_")
            .Build();

        var options = new AppOptions();
        configuration.Bind(options);

        return options;
    }

    private static ServiceProvider BuildServices(AppOptions options, bool isDemo)
    {
        var services = new ServiceCollection();

        services.AddSingleton(options);
        services.AddSingleton<SessionStore>();

        // Preferências do usuário (moeda da cripto, menu lateral retraído),
        // gravadas em %APPDATA%.
        services.AddSingleton<PreferencesStore>();
        services.AddSingleton<DisplayCurrencyPreference>();
        services.AddSingleton<SidebarPreference>();
        services.AddSingleton<EmailDispatcher>();
        services.AddSingleton<RateTickerViewModel>();

        // Notificação de alerta no Windows (ícone da bandeja + balão). Comum aos
        // três modos — inclusive no demo, onde é o único canal que mostra o
        // disparo sem e-mail configurado.
        services.AddSingleton<IAlertNotifier, WindowsAlertNotifier>();

        // Atualização do app: consulta as releases do GitHub e, quando o usuário
        // manda, baixa e entrega para um script que espera este processo sair —
        // o `.exe` em uso não é substituível.
        services.AddSingleton(new UpdateOptions());
        services.AddSingleton<IUpdateService>(provider => new GitHubUpdateService(
            new HttpClient { Timeout = TimeSpan.FromSeconds(30) },
            provider.GetRequiredService<UpdateOptions>()));
        services.AddSingleton<IUpdateInstaller, WindowsUpdateInstaller>();

        if (isDemo)
        {
            // Demo: identidade fictícia em memória, sem Supabase e sem rede.
            RegisterSupabaseSession(services);
            RegisterDemoData(services);
        }
        else if (options.UseHostedApi)
        {
            // Release: o executável conhece só a URL do Bolsa Monitor. Login,
            // refresh e dados do usuário passam pelo servidor, que é quem tem a
            // chave do Supabase — nada de chave no pacote distribuído.
            services.AddSingleton<ApiAuthGateway>();
            services.AddSingleton<ISessionService>(provider =>
                provider.GetRequiredService<ApiAuthGateway>());

            RegisterHostedData(services);
        }
        else
        {
            RegisterSupabaseSession(services);
            RegisterDirectData(services);
        }

        services.AddTransient<LoginViewModel>();
        services.AddTransient<DashboardViewModel>();
        services.AddTransient<MarketViewModel>();
        services.AddTransient<PortfolioViewModel>();
        services.AddTransient<AlertsViewModel>();
        services.AddTransient<SettingsViewModel>();
        services.AddTransient<ShellViewModel>();

        return services.BuildServiceProvider();
    }

    /// <summary>Cotações fictícias, sem rede nem Supabase.</summary>
    private static void RegisterDemoData(IServiceCollection services)
    {
        services.AddSingleton<IUsdRateService, DemoUsdRateService>();
        services.AddSingleton<IMarketService, DemoMarketService>();
        services.AddSingleton<IMacroService, DemoMacroService>();
        services.AddSingleton<INewsService, DemoNewsService>();
        services.AddSingleton<IPortfolioRepository, DemoPortfolioRepository>();
        services.AddSingleton<IFavoriteRepository, DemoFavoriteRepository>();
        services.AddSingleton<IAlertRepository, DemoAlertRepository>();
        services.AddSingleton<IDividendService, DemoDividendService>();
        services.AddSingleton<IAssetInsightsService, DemoAssetInsightsService>();
        services.AddSingleton<ISmtpSettingsService, DemoSmtpSettingsService>();

        // No demo o monitor roda em memória; nada sai por e-mail.
        services.AddSingleton<AlertMonitor>();
        services.AddSingleton<IAlertRunner>(provider => provider.GetRequiredService<AlertMonitor>());
    }

    /// <summary>Modo direto e demonstração: o Supabase é usado por dentro do app.</summary>
    private static void RegisterSupabaseSession(IServiceCollection services)
    {
        services.AddSingleton<SupabaseGateway>();
        services.AddSingleton<ISessionService>(provider => provider.GetRequiredService<SupabaseGateway>());
    }

    /// <summary>
    /// Release: **tudo** vem do servidor do Bolsa Monitor, autenticado com o
    /// token do próprio usuário.
    ///
    /// Inclui login e dados do usuário (carteira, favoritos, alertas). É o que
    /// permite distribuir o executável sem a URL e a chave do Supabase: quem
    /// conversa com o banco é o servidor, e o cliente carrega só a sessão do
    /// usuário — que é dele, não do mantenedor.
    /// </summary>
    private static void RegisterHostedData(IServiceCollection services)
    {
        services.AddSingleton<ApiClient>(provider => new ApiClient(
            new HttpClient(),
            provider.GetRequiredService<ISessionService>(),
            provider.GetRequiredService<AppOptions>()));

        services.AddSingleton<IUsdRateService, ApiUsdRateService>();
        services.AddSingleton<IMarketService, ApiMarketService>();
        services.AddSingleton<IMacroService, ApiMacroService>();
        services.AddSingleton<INewsService, ApiNewsService>();
        services.AddSingleton<IAlertRunner, ApiAlertRunner>();

        services.AddSingleton<IPortfolioRepository, ApiPortfolioRepository>();
        services.AddSingleton<IFavoriteRepository, ApiFavoriteRepository>();
        services.AddSingleton<IAlertRepository, ApiAlertRepository>();

        // Proventos e ficha de inteligência vêm do servidor: o pacote não consulta provedores externos.
        services.AddSingleton<IDividendService, ApiDividendService>();
        services.AddSingleton<IAssetInsightsService, ApiAssetInsightsService>();
        services.AddSingleton<ISmtpSettingsService, ApiSmtpSettingsService>();
    }

    /// <summary>
    /// Código-fonte: o app consulta Brapi, CoinGecko, Yahoo e o BCB direto, e
    /// envia e-mail com as credenciais do `appsettings.json`.
    /// </summary>
    private static void RegisterDirectData(IServiceCollection services)
    {
        services.AddSingleton(new JsonHttpClient(new HttpClient()));

        // Câmbio USD/BRL: a cripto é consultada sempre em reais e o dólar é
        // derivado desta taxa (uma URL por moeda só, sem 429 ao alternar).
        services.AddSingleton(_ => new UsdBrlRateProvider(new HttpClient()));
        services.AddSingleton(_ => new UsdRateService(new HttpClient()));
        services.AddSingleton<IUsdRateService>(provider => provider.GetRequiredService<UsdRateService>());

        services.AddSingleton<BrapiClient>();
        services.AddSingleton<CoinGeckoClient>();
        services.AddSingleton<IMarketService, MarketService>();
        services.AddSingleton<IPortfolioRepository, PortfolioRepository>();
        services.AddSingleton<IFavoriteRepository, FavoriteRepository>();
        services.AddSingleton<IAlertRepository, AlertRepository>();

        // Proventos: modo direto consulta o Yahoo, como a web faz no servidor.
        services.AddSingleton(_ => new YahooDividendClient(new HttpClient()));
        services.AddSingleton<IDividendService, DividendService>();

        // Yahoo atende índice/câmbio/commodity e é a reserva do câmbio; tem
        // HttpClient próprio porque o host muda em caso de rate limit.
        services.AddSingleton(_ => new YahooClient(new HttpClient()));
        services.AddSingleton<IMacroService>(provider => new MacroClient(
            new HttpClient(),
            provider.GetRequiredService<YahooClient>()));
        services.AddSingleton<INewsService>(_ => new NewsService(new HttpClient()));
        services.AddSingleton<IAssetInsightsService>(_ => new DirectAssetInsightsService(new HttpClient()));

        // Modo direto: o monitor cota, avalia e envia o e-mail aqui mesmo.
        services.AddSingleton<ISmtpSettingsService, DirectSmtpSettingsService>();
        services.AddSingleton<AlertMonitor>();
        services.AddSingleton<IAlertRunner>(provider => provider.GetRequiredService<AlertMonitor>());
    }
}

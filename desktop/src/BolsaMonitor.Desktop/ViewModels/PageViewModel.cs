using System.Net.Http;

using CommunityToolkit.Mvvm.ComponentModel;

namespace BolsaMonitor.Desktop.ViewModels;

/// <summary>
/// Base das páginas navegáveis. Cada página carrega seus próprios dados ao ser
/// exibida — nada de carregar tudo no login e ficar com dados velhos.
///
/// <para>
/// O mesmo <see cref="LoadAsync"/> serve a dois ritmos:
/// </para>
///
///  - **a pedido do usuário** (abrir a tela, clicar em *Atualizar*): a página
///    ocupa a tela (<see cref="IsBusy"/>) e um erro aparece no lugar dos dados;
///  - **automático**, a cada 5 minutos, como o `router.refresh()` da web: a
///    recarga acontece em segundo plano (<see cref="RefreshInBackgroundAsync"/>),
///    sem apagar o que o usuário digitou, sem piscar "carregando" e sem trocar a
///    tela por um erro quando a fonte cai — o valor anterior continua valendo.
/// </para>
/// </summary>
public abstract partial class PageViewModel : ObservableObject
{
    /// <summary>`true` enquanto a recarga corrente é a automática do timer.</summary>
    private bool _isBackgroundLoad;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string? _errorMessage;

    /// <summary>Recarga automática em andamento — usada pelo rodapé da shell.</summary>
    [ObservableProperty]
    private bool _isRefreshing;

    /// <summary>Última leitura concluída com sucesso; alimenta "Atualizado às HH:mm".</summary>
    [ObservableProperty]
    private DateTimeOffset? _lastLoadedAt;

    /// <summary>Disparado quando a tela terminou de carregar sem erro.</summary>
    public event EventHandler? Loaded;

    /// <summary>
    /// Disparado quando uma recarga automática falhou. A tela mantém os dados
    /// anteriores; quem trata (a shell) só informa o motivo num texto discreto.
    /// </summary>
    public event EventHandler<string>? BackgroundRefreshFailed;

    public abstract string Title { get; }

    public abstract string Subtitle { get; }

    /// <summary>Carrega (ou recarrega) os dados da página.</summary>
    public abstract Task LoadAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Recarrega os dados sem tomar conta da tela: é o refresh de 5 minutos,
    /// equivalente ao que a web faz mantendo aba, range do gráfico e formulário.
    ///
    /// Se o usuário estiver no meio de uma ação (<see cref="IsBusy"/>) ou uma
    /// recarga automática já estiver em curso, esta rodada é descartada — a
    /// próxima acontece no intervalo seguinte, com dado mais novo ainda.
    /// </summary>
    public async Task RefreshInBackgroundAsync(CancellationToken cancellationToken = default)
    {
        if (IsBusy || IsRefreshing)
        {
            return;
        }

        IsRefreshing = true;
        _isBackgroundLoad = true;

        try
        {
            await LoadAsync(cancellationToken).ConfigureAwait(true);
        }
        finally
        {
            _isBackgroundLoad = false;
            IsRefreshing = false;
        }
    }

    /// <summary>Executa uma tarefa controlando `IsBusy` e traduzindo exceções em mensagem.</summary>
    protected async Task RunGuardedAsync(Func<Task> action)
    {
        if (IsBusy)
        {
            return;
        }

        var isBackground = _isBackgroundLoad;

        if (!isBackground)
        {
            IsBusy = true;
            ErrorMessage = null;
        }

        try
        {
            await action().ConfigureAwait(true);

            LastLoadedAt = DateTimeOffset.Now;
            Loaded?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception exception)
        {
            var message = DescribeFailure(exception);

            if (isBackground)
            {
                BackgroundRefreshFailed?.Invoke(this, message);
            }
            else
            {
                ErrorMessage = message;
            }
        }
        finally
        {
            if (!isBackground)
            {
                IsBusy = false;
            }
        }
    }

    /// <summary>
    /// Mensagens de mercado já vêm prontas para o usuário; o resto recebe um
    /// texto genérico com o motivo, para não mostrar stack trace.
    /// </summary>
    private static string DescribeFailure(Exception exception) => exception switch
    {
        BolsaMonitor.Core.Market.MarketDataException market => market.Message,
        InvalidOperationException invalid => invalid.Message,
        HttpRequestException => "Falha de conexão. Verifique sua internet.",
        TaskCanceledException => "A consulta demorou demais. Tente novamente.",
        _ => $"Algo deu errado: {exception.Message}"
    };
}

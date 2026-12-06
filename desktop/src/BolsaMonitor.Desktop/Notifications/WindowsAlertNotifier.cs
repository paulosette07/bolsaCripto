using System.Drawing;
using System.Windows.Forms;

using BolsaMonitor.Core.Alerts;

using WpfApplication = System.Windows.Application;

namespace BolsaMonitor.Desktop.Notifications;

/// <summary>
/// Notificação do sistema no Windows, entregue pelo ícone da bandeja.
///
/// Por que `NotifyIcon` e não o WinRT (`ToastNotificationManager`): o app é
/// **unpackaged** — não tem identidade de pacote nem atalho no Menu Iniciar, que
/// é o que o WinRT exige para registrar um AUMID. O caminho nativo (`Shell_NotifyIcon`
/// com `NIIF_INFO`) funciona em qualquer versão e é o mesmo que o Windows usa
/// para transformar o balão em notificação na Central de Ações.
///
/// O ícone fica visível enquanto o app roda (é um monitor de cotações, ficar na
/// bandeja é coerente) e o duplo clique traz a janela de volta.
///
/// Nunca lança: um aviso que não aparece é constrangedor, mas derrubar a rodada
/// de alertas por causa disso seria pior.
/// </summary>
public sealed class WindowsAlertNotifier : IAlertNotifier, IDisposable
{
    private const string AppName = "Bolsa Monitor";
    private const int BalloonTimeoutMilliseconds = 10_000;

    /// <summary>O `NotifyIcon` não é thread-safe; o timer e a UI disputam a criação.</summary>
    private readonly object _gate = new();

    private NotifyIcon? _icon;
    private bool _disposed;

    /// <summary>
    /// Chamado do thread que estiver rodando — normalmente o de fundo da rodada
    /// de alertas. O balão só pode ser criado/mostrado no thread da interface.
    /// </summary>
    public void Notify(AlertNotification notification)
    {
        var dispatcher = WpfApplication.Current?.Dispatcher;

        if (dispatcher is null)
        {
            return;
        }

        if (dispatcher.CheckAccess())
        {
            Show(notification);
        }
        else
        {
            dispatcher.BeginInvoke(new Action(() => Show(notification)));
        }
    }

    private void Show(AlertNotification notification)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            var icon = EnsureIcon();

            icon.BalloonTipTitle = notification.Title;
            icon.BalloonTipText = notification.Body;
            icon.BalloonTipIcon = ToolTipIcon.Info;
            icon.ShowBalloonTip(BalloonTimeoutMilliseconds);
        }
        catch
        {
            // Sem bandeja, sem balão — o aviso também está na tela de Alertas.
        }
    }

    private NotifyIcon EnsureIcon()
    {
        lock (_gate)
        {
            if (_icon is not null)
            {
                return _icon;
            }

            var icon = new NotifyIcon
            {
                Icon = LoadIcon(),
                Text = AppName,
                Visible = true
            };

            icon.DoubleClick += OnIconDoubleClick;

            _icon = icon;

            return icon;
        }
    }

    /// <summary>Duplo clique no ícone da bandeja traz a janela principal de volta.</summary>
    private static void OnIconDoubleClick(object? sender, EventArgs e)
    {
        var application = WpfApplication.Current;

        if (application?.MainWindow is not { } window)
        {
            return;
        }

        window.Show();
        window.WindowState = System.Windows.WindowState.Normal;
        window.Activate();
    }

    /// <summary>Ícone do próprio executável; sem ele, o ícone padrão do Windows.</summary>
    private static Icon LoadIcon()
    {
        try
        {
            var executable = Environment.ProcessPath;

            if (!string.IsNullOrEmpty(executable))
            {
                var extracted = Icon.ExtractAssociatedIcon(executable);

                if (extracted is not null)
                {
                    return extracted;
                }
            }
        }
        catch
        {
            // Executável em local sem permissão de leitura: cai no padrão.
        }

        return SystemIcons.Application;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            if (_icon is not null)
            {
                _icon.DoubleClick -= OnIconDoubleClick;
                _icon.Visible = false;
                _icon.Dispose();
                _icon = null;
            }
        }
    }
}

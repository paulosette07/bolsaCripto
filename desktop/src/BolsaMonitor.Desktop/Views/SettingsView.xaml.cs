using System.Windows;
using System.Windows.Controls;

using BolsaMonitor.Desktop.ViewModels;

namespace BolsaMonitor.Desktop.Views;

/// <summary>
/// Configurações — o code-behind só faz a ponte segura do `PasswordBox` de SMTP
/// (que não é bindável no WPF por design) para o ViewModel.
/// </summary>
public partial class SettingsView : UserControl
{
    private SettingsViewModel? _attachedViewModel;

    public SettingsView()
    {
        InitializeComponent();

        DataContextChanged += OnDataContextChanged;
        Unloaded += OnUnloaded;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        Detach();

        if (e.NewValue is SettingsViewModel vm)
        {
            _attachedViewModel = vm;
            _attachedViewModel.SmtpPasswordCleared += OnSmtpPasswordCleared;
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e) => Detach();

    private void Detach()
    {
        if (_attachedViewModel is not null)
        {
            _attachedViewModel.SmtpPasswordCleared -= OnSmtpPasswordCleared;
            _attachedViewModel = null;
        }
    }

    private void OnSmtpPasswordChanged(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox box && DataContext is SettingsViewModel vm)
        {
            vm.SmtpPassword = box.Password;
        }
    }

    private void OnSmtpPasswordCleared(object? sender, EventArgs e)
    {
        if (SmtpPasswordInput.Password.Length > 0)
        {
            SmtpPasswordInput.Clear();
        }
    }
}

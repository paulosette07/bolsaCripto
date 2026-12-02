using System.Windows.Controls;

namespace BolsaMonitor.Desktop.Views;

/// <summary>
/// Configurações — sem code-behind além do `InitializeComponent`: toda a lógica
/// (gravar a moeda, ler o câmbio) vive no ViewModel.
/// </summary>
public partial class SettingsView : UserControl
{
    public SettingsView() => InitializeComponent();
}

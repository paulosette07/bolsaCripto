using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

using BolsaMonitor.Desktop.ViewModels;

namespace BolsaMonitor.Desktop.Views;

/// <summary>
/// Campo de texto com dropdown flutuante de ativos (B3 + cripto).
///
/// Cuida apenas de teclado, clique fora, rolagem e desativação da janela para
/// que o Popup nunca fique solto pela tela nem engula o primeiro clique no botão
/// ao lado.
/// </summary>
public partial class AssetSearchBox : UserControl
{
    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.Register(
        nameof(Placeholder),
        typeof(string),
        typeof(AssetSearchBox),
        new PropertyMetadata("Busque por PETR4, VALE3, HGLG11 ou BTC…"));

    public static readonly DependencyProperty InputCasingProperty = DependencyProperty.Register(
        nameof(InputCasing),
        typeof(CharacterCasing),
        typeof(AssetSearchBox),
        new PropertyMetadata(CharacterCasing.Normal));

    public static readonly DependencyProperty SubmitCommandProperty = DependencyProperty.Register(
        nameof(SubmitCommand),
        typeof(ICommand),
        typeof(AssetSearchBox),
        new PropertyMetadata(null));

    private Window? _hostWindow;
    private ScrollViewer? _hostScrollViewer;

    public AssetSearchBox()
    {
        InitializeComponent();

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public string Placeholder
    {
        get => (string)GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }

    public CharacterCasing InputCasing
    {
        get => (CharacterCasing)GetValue(InputCasingProperty);
        set => SetValue(InputCasingProperty, value);
    }

    public ICommand? SubmitCommand
    {
        get => (ICommand?)GetValue(SubmitCommandProperty);
        set => SetValue(SubmitCommandProperty, value);
    }

    private AssetSearchViewModel? ViewModel => DataContext as AssetSearchViewModel;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _hostWindow = Window.GetWindow(this);

        if (_hostWindow is not null)
        {
            _hostWindow.PreviewMouseDown += OnHostWindowPreviewMouseDown;
            _hostWindow.Deactivated += OnHostWindowDismiss;
            _hostWindow.LocationChanged += OnHostWindowDismiss;
            _hostWindow.SizeChanged += OnHostWindowDismiss;
        }

        _hostScrollViewer = FindAncestor<ScrollViewer>(this);

        if (_hostScrollViewer is not null)
        {
            _hostScrollViewer.ScrollChanged += OnHostScrollChanged;
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_hostWindow is not null)
        {
            _hostWindow.PreviewMouseDown -= OnHostWindowPreviewMouseDown;
            _hostWindow.Deactivated -= OnHostWindowDismiss;
            _hostWindow.LocationChanged -= OnHostWindowDismiss;
            _hostWindow.SizeChanged -= OnHostWindowDismiss;
            _hostWindow = null;
        }

        if (_hostScrollViewer is not null)
        {
            _hostScrollViewer.ScrollChanged -= OnHostScrollChanged;
            _hostScrollViewer = null;
        }

        ViewModel?.Close();
    }

    private void OnHostWindowPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (ViewModel is not { IsOpen: true } vm)
        {
            return;
        }

        // Cliques dentro do campo de texto mantêm o dropdown aberto.
        if (e.OriginalSource is DependencyObject source && IsDescendantOf(source, InputGrid))
        {
            return;
        }

        vm.Close();
    }

    private void OnHostWindowDismiss(object? sender, EventArgs e) => ViewModel?.Close();

    private void OnHostScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (Math.Abs(e.VerticalChange) > 0.5 || Math.Abs(e.HorizontalChange) > 0.5)
        {
            ViewModel?.Close();
        }
    }

    private void OnInputGotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) =>
        ViewModel?.ReopenIfRelevant();

    private void OnInputPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (ViewModel is not { } vm)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Down:
                if (vm.IsOpen && vm.HasSuggestions)
                {
                    vm.MoveHighlight(1);
                    e.Handled = true;
                }
                break;

            case Key.Up:
                if (vm.IsOpen && vm.HasSuggestions)
                {
                    vm.MoveHighlight(-1);
                    e.Handled = true;
                }
                break;

            case Key.Escape:
                if (vm.IsOpen)
                {
                    vm.Close();
                    e.Handled = true;
                }
                break;

            case Key.Enter:
                if (vm.SelectHighlightedOrFirst())
                {
                    e.Handled = true;

                    return;
                }

                if (SubmitCommand is { } command && command.CanExecute(null))
                {
                    command.Execute(null);
                    e.Handled = true;
                }
                break;
        }
    }

    private void OnSuggestionMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: AssetSearchItem item })
        {
            ViewModel?.SelectItem(item);
            e.Handled = true;
        }
    }

    private static T? FindAncestor<T>(DependencyObject current) where T : DependencyObject
    {
        var parent = VisualTreeHelper.GetParent(current);

        while (parent is not null)
        {
            if (parent is T typed)
            {
                return typed;
            }

            parent = VisualTreeHelper.GetParent(parent);
        }

        return null;
    }

    private static bool IsDescendantOf(DependencyObject source, DependencyObject ancestor)
    {
        DependencyObject? current = source;

        while (current is not null)
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }

            current = current is Visual or Visual3D
                ? VisualTreeHelper.GetParent(current) ?? LogicalTreeHelper.GetParent(current)
                : LogicalTreeHelper.GetParent(current);
        }

        return false;
    }
}

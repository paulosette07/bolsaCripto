using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

using BolsaMonitor.Core.Formatting;
using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Desktop.Charts;

/// <summary>
/// Controle composto do gráfico financeiro interativo: barra de resumo do período,
/// controles de análise (Área/Linha, Média Móvel, Log, Régua, Zoom) e o canvas vetorial.
/// </summary>
public partial class InteractivePriceChart : UserControl
{
    public static readonly DependencyProperty PointsProperty = DependencyProperty.Register(
        nameof(Points),
        typeof(IReadOnlyList<HistoryPoint>),
        typeof(InteractivePriceChart),
        new PropertyMetadata(null, OnDataPropertyChanged));

    public static readonly DependencyProperty CurrencyProperty = DependencyProperty.Register(
        nameof(Currency),
        typeof(DisplayCurrency),
        typeof(InteractivePriceChart),
        new PropertyMetadata(DisplayCurrency.Brl, OnDataPropertyChanged));

    public static readonly DependencyProperty ChartHeightProperty = DependencyProperty.Register(
        nameof(ChartHeight),
        typeof(double),
        typeof(InteractivePriceChart),
        new PropertyMetadata(340.0, OnChartHeightChanged));

    public static readonly DependencyProperty ShowToolsProperty = DependencyProperty.Register(
        nameof(ShowTools),
        typeof(bool),
        typeof(InteractivePriceChart),
        new PropertyMetadata(true, OnLayoutOptionChanged));

    public static readonly DependencyProperty ShowHintProperty = DependencyProperty.Register(
        nameof(ShowHint),
        typeof(bool),
        typeof(InteractivePriceChart),
        new PropertyMetadata(true, OnLayoutOptionChanged));

    public static readonly DependencyProperty HoverCommandProperty = DependencyProperty.Register(
        nameof(HoverCommand),
        typeof(ICommand),
        typeof(InteractivePriceChart),
        new PropertyMetadata(null));

    private readonly string _styleGroupName = $"chart-style-{Guid.NewGuid():N}";

    public InteractivePriceChart()
    {
        InitializeComponent();

        AreaStyleRadio.GroupName = _styleGroupName;
        LineStyleRadio.GroupName = _styleGroupName;

        ChartCanvas.HoverChanged += OnCanvasHoverChanged;
        ChartCanvas.ViewStateChanged += OnCanvasViewStateChanged;
    }

    public event EventHandler<ChartHoverInfo?>? HoverChanged;

    public IReadOnlyList<HistoryPoint>? Points
    {
        get => (IReadOnlyList<HistoryPoint>?)GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    public DisplayCurrency Currency
    {
        get => (DisplayCurrency)GetValue(CurrencyProperty);
        set => SetValue(CurrencyProperty, value);
    }

    public double ChartHeight
    {
        get => (double)GetValue(ChartHeightProperty);
        set => SetValue(ChartHeightProperty, value);
    }

    public bool ShowTools
    {
        get => (bool)GetValue(ShowToolsProperty);
        set => SetValue(ShowToolsProperty, value);
    }

    public bool ShowHint
    {
        get => (bool)GetValue(ShowHintProperty);
        set => SetValue(ShowHintProperty, value);
    }

    public ICommand? HoverCommand
    {
        get => (ICommand?)GetValue(HoverCommandProperty);
        set => SetValue(HoverCommandProperty, value);
    }

    private static void OnDataPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var control = (InteractivePriceChart)d;
        control.ChartCanvas.SetData(control.Points, control.Currency);
        control.RefreshSummaryBar();
    }

    private static void OnChartHeightChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var control = (InteractivePriceChart)d;
        control.ChartCanvas.Height = Math.Max(140, (double)e.NewValue);
    }

    private static void OnLayoutOptionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var control = (InteractivePriceChart)d;
        control.ToolsPanel.Visibility = control.ShowTools ? Visibility.Visible : Visibility.Collapsed;
        control.HintText.Visibility = control.ShowHint ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnCanvasHoverChanged(object? sender, ChartHoverInfo? info)
    {
        HoverChanged?.Invoke(this, info);

        if (HoverCommand is { } command && command.CanExecute(info))
        {
            command.Execute(info);
        }
    }

    private void OnCanvasViewStateChanged(object? sender, EventArgs e)
    {
        RefreshSummaryBar();
    }

    private void RefreshSummaryBar()
    {
        var summary = ChartCanvas.VisibleSummary;

        if (summary is null)
        {
            PeriodChangeBadge.Visibility = Visibility.Collapsed;
            StatsPanel.Visibility = Visibility.Collapsed;
            ResetZoomButton.Visibility = Visibility.Collapsed;
            ClearMeasureButton.Visibility = Visibility.Collapsed;
            return;
        }

        var s = summary.Value;
        var isUp = s.IsPositive;
        var softKey = isUp ? "UpSoftBrush" : "DownSoftBrush";
        var toneKey = isUp ? "UpBrush" : "DownBrush";

        PeriodChangeBadge.Background = (Brush)FindResource(softKey);
        PeriodChangeText.Foreground = (Brush)FindResource(toneKey);
        PeriodChangeText.Text =
            $"{BrlFormat.Percent(s.ChangePercent)} · {BrlFormat.SignedCurrency(s.ChangeValue, Currency)}";
        PeriodChangeBadge.Visibility = Visibility.Visible;

        OpenStatText.Text = BrlFormat.Price(s.Open, Currency);
        HighStatText.Text = BrlFormat.Price(s.High, Currency);
        LowStatText.Text = BrlFormat.Price(s.Low, Currency);
        StatsPanel.Visibility = Visibility.Visible;

        MaToggle.Content = $"MM {ChartCanvas.MovingAveragePeriod}";

        if (ChartCanvas.IsZoomed)
        {
            ResetZoomButton.Content = $"{ChartCanvas.ZoomFactor.ToString("0.#", BrlFormat.Culture)}x · Resetar";
            ResetZoomButton.Visibility = Visibility.Visible;
        }
        else
        {
            ResetZoomButton.Visibility = Visibility.Collapsed;
        }

        ClearMeasureButton.Visibility = ChartCanvas.HasMeasurement ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnStyleChanged(object sender, RoutedEventArgs e)
    {
        if (ChartCanvas is null)
        {
            return;
        }

        ChartCanvas.ChartStyle = LineStyleRadio.IsChecked == true
            ? PriceChartStyle.Line
            : PriceChartStyle.Area;
    }

    private void OnMaToggleClick(object sender, RoutedEventArgs e)
    {
        ChartCanvas.ShowMovingAverage = MaToggle.IsChecked == true;
    }

    private void OnLogToggleClick(object sender, RoutedEventArgs e)
    {
        ChartCanvas.UseLogScale = LogToggle.IsChecked == true;
    }

    private void OnMeasureToggleClick(object sender, RoutedEventArgs e)
    {
        ChartCanvas.MeasureMode = MeasureToggle.IsChecked == true;
    }

    private void OnZoomInClick(object sender, RoutedEventArgs e) => ChartCanvas.ZoomIn();

    private void OnZoomOutClick(object sender, RoutedEventArgs e) => ChartCanvas.ZoomOut();

    private void OnResetZoomClick(object sender, RoutedEventArgs e) => ChartCanvas.ResetZoom();

    private void OnClearMeasureClick(object sender, RoutedEventArgs e) => ChartCanvas.ClearMeasurement();
}

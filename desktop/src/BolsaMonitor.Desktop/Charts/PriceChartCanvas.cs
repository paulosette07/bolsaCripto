using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

using BolsaMonitor.Core.Charts;
using BolsaMonitor.Core.Formatting;
using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Desktop.Charts;

/// <summary>
/// Superfície vetorial (DirectX/WPF) do gráfico financeiro interativo.
///
/// Implementa o conjunto de interações esperado em plataformas grandes
/// (TradingView, Google Finance, Yahoo Finance, CoinGecko):
/// - Crosshair vertical + horizontal travado no ponto mais próximo com ponto luminoso
/// - Pílulas flutuantes nos eixos Y (preço) e X (data/hora) + badge do preço atual
/// - Cartão HUD flutuante (auto-invertido nas bordas) com preço, variação e MM
/// - Linha pontilhada de abertura do período + marcadores de Máx e Mín visíveis
/// - Zoom suave com a roda do mouse ancorado no cursor e pan por arraste quando ampliado
/// - Medição de trecho (arraste ou modo régua) com faixa sombreada e variação % / valor / duração
/// - Alternância Área/Linha, Média Móvel (SMA) e escala logarítmica
/// </summary>
public sealed class PriceChartCanvas : FrameworkElement
{
    private const double LeftMargin = 10;
    private const double TopMargin = 16;
    private const double BottomMargin = 28;
    private const double RightMargin = 92;
    private const int MinVisiblePoints = 6;

    // Paleta alinhada ao Theme.xaml
    private static readonly Color UpColor = (Color)ColorConverter.ConvertFromString("#10B981");
    private static readonly Color DownColor = (Color)ColorConverter.ConvertFromString("#EF4444");
    private static readonly Color MaColor = (Color)ColorConverter.ConvertFromString("#F59E0B");
    private static readonly Color PlotBgColor = (Color)ColorConverter.ConvertFromString("#0E1210");
    private static readonly Color PlotBorderColor = (Color)ColorConverter.ConvertFromString("#1C2621");
    private static readonly Color GridLineColor = (Color)ColorConverter.ConvertFromString("#1A2621");
    private static readonly Color VGridLineColor = (Color)ColorConverter.ConvertFromString("#151E1A");
    private static readonly Color RefLineColor = (Color)ColorConverter.ConvertFromString("#384A42");
    private static readonly Color CrosshairColor = (Color)ColorConverter.ConvertFromString("#62756D");
    private static readonly Color AxisTextColor = (Color)ColorConverter.ConvertFromString("#768780");
    private static readonly Color InkColor = (Color)ColorConverter.ConvertFromString("#E7EFEA");
    private static readonly Color InkMutedColor = (Color)ColorConverter.ConvertFromString("#9BA9A3");
    private static readonly Color PillBgColor = (Color)ColorConverter.ConvertFromString("#1E2623");
    private static readonly Color PillBorderColor = (Color)ColorConverter.ConvertFromString("#3A4D44");
    private static readonly Color TooltipBgColor = (Color)ColorConverter.ConvertFromString("#F0141A17");
    private static readonly Color TooltipBorderColor = (Color)ColorConverter.ConvertFromString("#33463D");
    private static readonly Color DarkPillTextColor = (Color)ColorConverter.ConvertFromString("#04140E");
    private static readonly Color CanvasHoleColor = (Color)ColorConverter.ConvertFromString("#121614");

    private static readonly SolidColorBrush PlotBgBrush = FrozenBrush(PlotBgColor);
    private static readonly SolidColorBrush AxisTextBrush = FrozenBrush(AxisTextColor);
    private static readonly SolidColorBrush InkBrush = FrozenBrush(InkColor);
    private static readonly SolidColorBrush InkMutedBrush = FrozenBrush(InkMutedColor);
    private static readonly SolidColorBrush UpBrush = FrozenBrush(UpColor);
    private static readonly SolidColorBrush DownBrush = FrozenBrush(DownColor);
    private static readonly SolidColorBrush MaBrush = FrozenBrush(MaColor);
    private static readonly SolidColorBrush PillBgBrush = FrozenBrush(PillBgColor);
    private static readonly SolidColorBrush TooltipBgBrush = FrozenBrush(TooltipBgColor);
    private static readonly SolidColorBrush DarkPillTextBrush = FrozenBrush(DarkPillTextColor);
    private static readonly SolidColorBrush WhiteBrush = FrozenBrush(Colors.White);
    private static readonly SolidColorBrush CanvasHoleBrush = FrozenBrush(CanvasHoleColor);
    private static readonly SolidColorBrush UpBandBrush = FrozenBrush(Color.FromArgb(36, UpColor.R, UpColor.G, UpColor.B));
    private static readonly SolidColorBrush DownBandBrush = FrozenBrush(Color.FromArgb(36, DownColor.R, DownColor.G, DownColor.B));
    private static readonly SolidColorBrush UpHaloBrush = FrozenBrush(Color.FromArgb(64, UpColor.R, UpColor.G, UpColor.B));
    private static readonly SolidColorBrush DownHaloBrush = FrozenBrush(Color.FromArgb(64, DownColor.R, DownColor.G, DownColor.B));

    private static readonly Pen PlotBorderPen = FrozenPen(PlotBorderColor, 1.0);
    private static readonly Pen GridPen = FrozenPen(GridLineColor, 1.0);
    private static readonly Pen VGridPen = FrozenPen(VGridLineColor, 1.0);
    private static readonly Pen PillBorderPen = FrozenPen(PillBorderColor, 1.0);
    private static readonly Pen TooltipBorderPen = FrozenPen(TooltipBorderColor, 1.0);
    private static readonly Pen RefLinePen = FrozenDashedPen(RefLineColor, 1.0, new[] { 3.0, 4.0 });
    private static readonly Pen CrosshairPen = FrozenDashedPen(CrosshairColor, 1.0, new[] { 4.0, 4.0 });
    private static readonly Pen UpLinePen = FrozenPen(UpColor, 2.0);
    private static readonly Pen DownLinePen = FrozenPen(DownColor, 2.0);
    private static readonly Pen UpLiveDashPen = FrozenDashedPen(Color.FromArgb(145, UpColor.R, UpColor.G, UpColor.B), 1.0, new[] { 3.0, 3.0 });
    private static readonly Pen DownLiveDashPen = FrozenDashedPen(Color.FromArgb(145, DownColor.R, DownColor.G, DownColor.B), 1.0, new[] { 3.0, 3.0 });
    private static readonly Pen UpMeasurePen = FrozenPen(Color.FromArgb(190, UpColor.R, UpColor.G, UpColor.B), 1.2);
    private static readonly Pen DownMeasurePen = FrozenPen(Color.FromArgb(190, DownColor.R, DownColor.G, DownColor.B), 1.2);
    private static readonly Pen UpMeasureDashPen = FrozenDashedPen(Color.FromArgb(190, UpColor.R, UpColor.G, UpColor.B), 1.2, new[] { 4.0, 3.0 });
    private static readonly Pen DownMeasureDashPen = FrozenDashedPen(Color.FromArgb(190, DownColor.R, DownColor.G, DownColor.B), 1.2, new[] { 4.0, 3.0 });
    private static readonly Pen MaPen = FrozenPen(Color.FromArgb(215, MaColor.R, MaColor.G, MaColor.B), 1.4);
    private static readonly Pen HoleRingPen = FrozenPen(CanvasHoleColor, 2.0);

    private static readonly Typeface UiTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface UiSemiBoldTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Typeface MonoTypeface = new(new FontFamily("Cascadia Mono, Consolas, Courier New"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface MonoBoldTypeface = new(new FontFamily("Cascadia Mono, Consolas, Courier New"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private IReadOnlyList<HistoryPoint> _points = Array.Empty<HistoryPoint>();
    private decimal?[] _movingAverage = Array.Empty<decimal?>();
    private int _movingAveragePeriod = 20;
    private DisplayCurrency _currency = DisplayCurrency.Brl;
    private PriceChartStyle _chartStyle = PriceChartStyle.Area;
    private bool _showMovingAverage;
    private bool _useLogScale;
    private bool _measureMode;

    private int _windowStart;
    private int _windowEnd;
    private int? _hoverIndex;
    private Point? _hoverMousePoint;

    private bool _isPanning;
    private double _panStartX;
    private int _panOriginStart;
    private int _panOriginEnd;

    private bool _isMeasuring;
    private Point _measureStartMouse;
    private int? _measureStartIndex;
    private int? _measureEndIndex;

    public PriceChartCanvas()
    {
        Focusable = true;
        ClipToBounds = true;
        Cursor = Cursors.Cross;
        SnapsToDevicePixels = true;
    }

    public event EventHandler<ChartHoverInfo?>? HoverChanged;

    public event EventHandler? ViewStateChanged;

    public IReadOnlyList<HistoryPoint> Points => _points;

    public DisplayCurrency Currency => _currency;

    public PriceChartStyle ChartStyle
    {
        get => _chartStyle;
        set
        {
            if (_chartStyle != value)
            {
                _chartStyle = value;
                InvalidateVisual();
            }
        }
    }

    public bool ShowMovingAverage
    {
        get => _showMovingAverage;
        set
        {
            if (_showMovingAverage != value)
            {
                _showMovingAverage = value;
                InvalidateVisual();
                NotifyHover();
            }
        }
    }

    public bool UseLogScale
    {
        get => _useLogScale;
        set
        {
            if (_useLogScale != value)
            {
                _useLogScale = value;
                InvalidateVisual();
            }
        }
    }

    public bool MeasureMode
    {
        get => _measureMode;
        set
        {
            if (_measureMode != value)
            {
                _measureMode = value;
                UpdateCursor();
                InvalidateVisual();
            }
        }
    }

    public bool IsZoomed => _points.Count > 1 && (_windowStart > 0 || _windowEnd < _points.Count - 1);

    public double ZoomFactor =>
        _points.Count <= 1 || VisibleCount <= 0
            ? 1.0
            : (double)_points.Count / VisibleCount;

    public int VisibleCount => _points.Count == 0 ? 0 : Math.Max(0, _windowEnd - _windowStart + 1);

    public bool HasMeasurement =>
        _measureStartIndex.HasValue &&
        _measureEndIndex.HasValue &&
        _measureStartIndex.Value != _measureEndIndex.Value;

    public PriceChartSummary? VisibleSummary =>
        PriceChartMath.ComputeSummary(_points, _windowStart, _windowEnd);

    public int MovingAveragePeriod => _movingAveragePeriod;

    public void SetData(IReadOnlyList<HistoryPoint>? points, DisplayCurrency currency)
    {
        _points = points ?? Array.Empty<HistoryPoint>();
        _currency = currency;
        _windowStart = 0;
        _windowEnd = Math.Max(0, _points.Count - 1);
        _movingAveragePeriod = PriceChartMath.ResolveMovingAveragePeriod(_points.Count);
        _movingAverage = PriceChartMath.ComputeMovingAverage(_points, _movingAveragePeriod);
        _hoverIndex = null;
        _hoverMousePoint = null;
        _measureStartIndex = null;
        _measureEndIndex = null;
        _isMeasuring = false;
        _isPanning = false;

        UpdateCursor();
        InvalidateVisual();
        HoverChanged?.Invoke(this, null);
        ViewStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ZoomIn() => ApplyZoom(0.72, 0.5);

    public void ZoomOut() => ApplyZoom(1.38, 0.5);

    public void ResetZoom()
    {
        if (_points.Count == 0)
        {
            return;
        }

        _windowStart = 0;
        _windowEnd = _points.Count - 1;
        UpdateCursor();
        InvalidateVisual();
        ViewStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ClearMeasurement()
    {
        if (_measureStartIndex is null && _measureEndIndex is null)
        {
            return;
        }

        _measureStartIndex = null;
        _measureEndIndex = null;
        _isMeasuring = false;
        InvalidateVisual();
        ViewStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private Rect GetPlotRect()
    {
        var width = Math.Max(10, ActualWidth - LeftMargin - RightMargin);
        var height = Math.Max(10, ActualHeight - TopMargin - BottomMargin);

        return new Rect(LeftMargin, TopMargin, width, height);
    }

    private void ApplyZoom(double factor, double anchorRatio)
    {
        if (_points.Count <= 2)
        {
            return;
        }

        var next = PriceChartMath.ZoomWindow(
            _points.Count,
            _windowStart,
            _windowEnd,
            anchorRatio,
            factor,
            MinVisiblePoints);

        if (next.StartIndex == _windowStart && next.EndIndex == _windowEnd)
        {
            return;
        }

        _windowStart = next.StartIndex;
        _windowEnd = next.EndIndex;

        if (_hoverMousePoint.HasValue)
        {
            _hoverIndex = MapXToIndex(_hoverMousePoint.Value.X, GetPlotRect());
        }

        UpdateCursor();
        InvalidateVisual();
        NotifyHover();
        ViewStateChanged?.Invoke(this, EventArgs.Empty);
    }

    private int MapXToIndex(double x, Rect plot)
    {
        if (_points.Count <= 1 || _windowEnd <= _windowStart)
        {
            return _windowStart;
        }

        var ratio = Math.Clamp((x - plot.Left) / plot.Width, 0.0, 1.0);
        var offset = (int)Math.Round(ratio * (_windowEnd - _windowStart));

        return Math.Clamp(_windowStart + offset, _windowStart, _windowEnd);
    }

    private double IndexToX(int index, Rect plot)
    {
        var span = _windowEnd - _windowStart;

        if (span <= 0)
        {
            return plot.Left + (plot.Width / 2.0);
        }

        var ratio = (double)(index - _windowStart) / span;

        return plot.Left + (ratio * plot.Width);
    }

    private double PriceToY(double price, double minY, double maxY, bool effectiveLog, Rect plot)
    {
        double ratio;

        if (effectiveLog)
        {
            var clamped = Math.Max(price, minY);
            var logMin = Math.Log10(minY);
            var logMax = Math.Log10(maxY);
            ratio = Math.Abs(logMax - logMin) < 1e-9
                ? 0.5
                : (Math.Log10(clamped) - logMin) / (logMax - logMin);
        }
        else
        {
            ratio = Math.Abs(maxY - minY) < 1e-9
                ? 0.5
                : (price - minY) / (maxY - minY);
        }

        return plot.Bottom - (Math.Clamp(ratio, 0.0, 1.0) * plot.Height);
    }

    private void UpdateCursor()
    {
        if (_isPanning)
        {
            Cursor = Cursors.ScrollWE;
        }
        else if (_measureMode || _isMeasuring)
        {
            Cursor = Cursors.Cross;
        }
        else if (IsZoomed)
        {
            Cursor = Cursors.Hand;
        }
        else
        {
            Cursor = Cursors.Cross;
        }
    }

    private void NotifyHover()
    {
        if (!_hoverIndex.HasValue || _points.Count == 0)
        {
            HoverChanged?.Invoke(this, null);
            return;
        }

        var idx = Math.Clamp(_hoverIndex.Value, 0, _points.Count - 1);
        var point = _points[idx];
        var refPrice = _points[_windowStart].Price;
        var deltaValue = point.Price - refPrice;
        var deltaPercent = refPrice > 0m ? (deltaValue / refPrice) * 100m : 0m;
        var includeTime = HasIntradayResolution();
        var visibleSpan = GetVisibleTimeSpan();
        var formattedTs = PriceChartMath.FormatCrosshairTimestamp(point.Timestamp, visibleSpan, includeTime);
        var maValue = _showMovingAverage && idx < _movingAverage.Length ? _movingAverage[idx] : null;

        HoverChanged?.Invoke(
            this,
            new ChartHoverInfo(
                point.Price,
                point.Timestamp,
                refPrice,
                deltaValue,
                deltaPercent,
                maValue,
                _movingAveragePeriod,
                formattedTs,
                _currency));
    }

    private TimeSpan GetVisibleTimeSpan()
    {
        if (_points.Count < 2 || _windowEnd <= _windowStart)
        {
            return TimeSpan.Zero;
        }

        return TimeSpan.FromMilliseconds(Math.Max(0, _points[_windowEnd].Timestamp - _points[_windowStart].Timestamp));
    }

    private bool HasIntradayResolution()
    {
        if (_points.Count < 2 || _windowEnd <= _windowStart)
        {
            return false;
        }

        var avgStepMs = (double)(_points[_windowEnd].Timestamp - _points[_windowStart].Timestamp) /
                        Math.Max(1, _windowEnd - _windowStart);

        // Pontos espaçados em menos de 18 horas mostram hora:minuto no crosshair.
        return avgStepMs < TimeSpan.FromHours(18).TotalMilliseconds;
    }

    // ============================ Eventos de entrada ============================

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);

        if (_points.Count <= 2)
        {
            return;
        }

        var pos = e.GetPosition(this);
        var plot = GetPlotRect();
        var anchor = Math.Clamp((pos.X - plot.Left) / plot.Width, 0.0, 1.0);
        var factor = e.Delta > 0 ? 0.80 : 1.25;

        ApplyZoom(factor, anchor);
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        Focus();

        if (_points.Count < 2)
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            ClearMeasurement();
            ResetZoom();
            e.Handled = true;
            return;
        }

        var pos = e.GetPosition(this);
        var plot = GetPlotRect();

        if (!plot.Contains(pos))
        {
            return;
        }

        var shiftPressed = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
        var shouldMeasure = _measureMode || shiftPressed || !IsZoomed;

        if (shouldMeasure)
        {
            _isMeasuring = true;
            _measureStartMouse = pos;
            var startIdx = MapXToIndex(pos.X, plot);
            _measureStartIndex = startIdx;
            _measureEndIndex = startIdx;
            CaptureMouse();
            UpdateCursor();
            InvalidateVisual();
            ViewStateChanged?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            _isPanning = true;
            _panStartX = pos.X;
            _panOriginStart = _windowStart;
            _panOriginEnd = _windowEnd;
            CaptureMouse();
            UpdateCursor();
        }

        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        if (_points.Count == 0)
        {
            return;
        }

        var pos = e.GetPosition(this);
        var plot = GetPlotRect();

        if (_isPanning && e.LeftButton == MouseButtonState.Pressed)
        {
            var span = Math.Max(1, _panOriginEnd - _panOriginStart);
            var pixelsPerPoint = plot.Width / span;
            var deltaPoints = (int)Math.Round((_panStartX - pos.X) / Math.Max(0.5, pixelsPerPoint));
            var panned = PriceChartMath.PanWindow(_points.Count, _panOriginStart, _panOriginEnd, deltaPoints);

            if (panned.StartIndex != _windowStart || panned.EndIndex != _windowEnd)
            {
                _windowStart = panned.StartIndex;
                _windowEnd = panned.EndIndex;
                InvalidateVisual();
                ViewStateChanged?.Invoke(this, EventArgs.Empty);
            }

            return;
        }

        if (_isMeasuring && e.LeftButton == MouseButtonState.Pressed)
        {
            var endIdx = MapXToIndex(pos.X, plot);

            if (_measureEndIndex != endIdx)
            {
                _measureEndIndex = endIdx;
                _hoverIndex = endIdx;
                _hoverMousePoint = pos;
                InvalidateVisual();
                NotifyHover();
                ViewStateChanged?.Invoke(this, EventArgs.Empty);
            }

            return;
        }

        if (pos.X >= plot.Left - 8 && pos.X <= plot.Right + 8 && pos.Y >= plot.Top - 8 && pos.Y <= plot.Bottom + 8)
        {
            var idx = MapXToIndex(pos.X, plot);
            _hoverMousePoint = pos;

            if (_hoverIndex != idx)
            {
                _hoverIndex = idx;
                NotifyHover();
            }

            InvalidateVisual();
        }
        else if (_hoverIndex.HasValue)
        {
            _hoverIndex = null;
            _hoverMousePoint = null;
            InvalidateVisual();
            HoverChanged?.Invoke(this, null);
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);

        if (_isPanning)
        {
            _isPanning = false;
            ReleaseMouseCapture();
            UpdateCursor();
            e.Handled = true;
            return;
        }

        if (_isMeasuring)
        {
            var pos = e.GetPosition(this);
            _isMeasuring = false;
            ReleaseMouseCapture();

            // Clique simples sem arrastar limpa a medição anterior.
            if (Math.Abs(pos.X - _measureStartMouse.X) < 8 ||
                _measureStartIndex == _measureEndIndex)
            {
                _measureStartIndex = null;
                _measureEndIndex = null;
            }

            UpdateCursor();
            InvalidateVisual();
            ViewStateChanged?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);

        if (_isPanning || _isMeasuring)
        {
            return;
        }

        if (_hoverIndex.HasValue || _hoverMousePoint.HasValue)
        {
            _hoverIndex = null;
            _hoverMousePoint = null;
            InvalidateVisual();
            HoverChanged?.Invoke(this, null);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (_points.Count == 0)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Escape:
                if (HasMeasurement)
                {
                    ClearMeasurement();
                }
                else if (IsZoomed)
                {
                    ResetZoom();
                }
                e.Handled = true;
                break;

            case Key.Add:
            case Key.OemPlus:
                ZoomIn();
                e.Handled = true;
                break;

            case Key.Subtract:
            case Key.OemMinus:
                ZoomOut();
                e.Handled = true;
                break;

            case Key.Left:
                StepHover(-1);
                e.Handled = true;
                break;

            case Key.Right:
                StepHover(1);
                e.Handled = true;
                break;
        }
    }

    private void StepHover(int delta)
    {
        if (_points.Count == 0)
        {
            return;
        }

        var current = _hoverIndex ?? _windowEnd;
        var next = Math.Clamp(current + delta, _windowStart, _windowEnd);
        _hoverIndex = next;
        InvalidateVisual();
        NotifyHover();
    }

    // ============================ Renderização Vetorial ============================

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        if (ActualWidth < 40 || ActualHeight < 40)
        {
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var plot = GetPlotRect();

        // 1. Fundo sutil do gráfico (dá profundidade sem brigar com o cartão)
        dc.DrawRoundedRectangle(PlotBgBrush, PlotBorderPen, plot, 8, 8);

        if (_points.Count == 0)
        {
            var emptyText = CreateText("Sem histórico disponível para este período.", UiTypeface, 12, InkMutedBrush, dpi);
            dc.DrawText(
                emptyText,
                new Point(
                    plot.Left + (plot.Width - emptyText.Width) / 2.0,
                    plot.Top + (plot.Height - emptyText.Height) / 2.0));
            return;
        }

        var summary = PriceChartMath.ComputeSummary(_points, _windowStart, _windowEnd);

        if (summary is null)
        {
            return;
        }

        // Inclui a média móvel no cálculo da escala vertical quando ativa
        var minPrice = (double)summary.Value.Low;
        var maxPrice = (double)summary.Value.High;

        if (_showMovingAverage)
        {
            for (var i = _windowStart; i <= _windowEnd; i++)
            {
                if (_movingAverage[i] is { } ma)
                {
                    var val = (double)ma;
                    if (val < minPrice) minPrice = val;
                    if (val > maxPrice) maxPrice = val;
                }
            }
        }

        var effectiveLog = _useLogScale && minPrice > 0 && maxPrice > 0;
        var (minY, maxY) = PriceChartMath.ComputeYBounds(minPrice, maxPrice, effectiveLog, paddingRatio: 0.10);

        var isUp = summary.Value.IsPositive;
        var accentColor = isUp ? UpColor : DownColor;
        var accentBrush = isUp ? UpBrush : DownBrush;
        var linePen = isUp ? UpLinePen : DownLinePen;
        var liveDashPen = isUp ? UpLiveDashPen : DownLiveDashPen;

        // 2. Grade horizontal + eixo Y à direita (padrão TradingView / Yahoo / Binance)
        var yTicks = PriceChartMath.ComputeNiceTicks(minY, maxY, targetCount: 6, logarithmic: effectiveLog);

        foreach (var tick in yTicks)
        {
            var y = SnapHalf(PriceToY(tick, minY, maxY, effectiveLog, plot));

            if (y < plot.Top + 6 || y > plot.Bottom - 6)
            {
                continue;
            }

            dc.DrawLine(GridPen, new Point(plot.Left + 1, y), new Point(plot.Right - 1, y));

            var label = CreateText(PriceChartMath.FormatAxisPrice(tick), MonoTypeface, 10.5, AxisTextBrush, dpi);
            dc.DrawText(label, new Point(plot.Right + 8, y - label.Height / 2.0));
        }

        // 3. Grade vertical sutil + eixo X adaptativo
        DrawXAxisTicks(dc, plot, dpi);

        // 4. Linha pontilhada de referência na abertura do período visível
        var openY = SnapHalf(PriceToY((double)summary.Value.Open, minY, maxY, effectiveLog, plot));
        dc.DrawLine(RefLinePen, new Point(plot.Left + 1, openY), new Point(plot.Right - 1, openY));

        // 5. Área com gradiente vertical + linha principal (clipadas dentro do plot)
        dc.PushClip(new RectangleGeometry(plot, 8, 8));
        {
            DrawPriceCurve(dc, plot, minY, maxY, effectiveLog, accentColor, linePen);

            if (_showMovingAverage)
            {
                DrawMovingAverageCurve(dc, plot, minY, maxY, effectiveLog);
            }

            // 6. Faixa de medição (se ativa)
            if (HasMeasurement)
            {
                DrawMeasurementOverlay(dc, plot, minY, maxY, effectiveLog, dpi);
            }

            // 7. Marcadores de Máxima e Mínima do período visível
            DrawPeakTroughBadges(dc, plot, summary.Value, minY, maxY, effectiveLog, dpi);
        }
        dc.Pop();

        // 8. Linha tracejada + pílula colorida do preço mais recente no eixo Y (estilo TradingView)
        var latestPrice = summary.Value.Close;
        var latestY = SnapHalf(PriceToY((double)latestPrice, minY, maxY, effectiveLog, plot));
        dc.DrawLine(liveDashPen, new Point(plot.Left + 1, latestY), new Point(plot.Right, latestY));
        DrawRightAxisPill(
            dc,
            plot,
            latestY,
            PriceChartMath.FormatAxisPrice((double)latestPrice),
            accentBrush,
            null,
            isUp ? DarkPillTextBrush : WhiteBrush,
            dpi);

        // 9. Crosshair interativo + pílulas nos eixos + cartão HUD flutuante
        if (_hoverIndex.HasValue)
        {
            DrawCrosshairAndTooltip(
                dc,
                plot,
                _hoverIndex.Value,
                summary.Value,
                minY,
                maxY,
                effectiveLog,
                accentBrush,
                isUp,
                dpi);
        }
    }

    private void DrawXAxisTicks(DrawingContext dc, Rect plot, double dpi)
    {
        var count = _windowEnd - _windowStart + 1;

        if (count <= 0)
        {
            return;
        }

        var visibleSpan = GetVisibleTimeSpan();
        var maxLabels = Math.Clamp((int)(plot.Width / 115.0), 3, 8);
        var step = Math.Max(1, (int)Math.Ceiling((double)Math.Max(1, count - 1) / Math.Max(1, maxLabels - 1)));
        var lastDrawnRight = double.NegativeInfinity;

        for (var idx = _windowStart; idx <= _windowEnd; idx += step)
        {
            var x = IndexToX(idx, plot);
            var text = PriceChartMath.FormatAxisTimestamp(_points[idx].Timestamp, visibleSpan);
            var ft = CreateText(text, MonoTypeface, 10, AxisTextBrush, dpi);
            var labelX = Math.Clamp(x - ft.Width / 2.0, plot.Left, plot.Right - ft.Width);

            if (labelX < lastDrawnRight + 14)
            {
                continue;
            }

            if (idx > _windowStart && idx < _windowEnd)
            {
                var snappedX = SnapHalf(x);
                dc.DrawLine(VGridPen, new Point(snappedX, plot.Top + 1), new Point(snappedX, plot.Bottom - 1));
            }

            dc.DrawText(ft, new Point(labelX, plot.Bottom + 7));
            lastDrawnRight = labelX + ft.Width;
        }

        // Garante o último rótulo (data mais recente) se houver espaço livre
        if (count > 1)
        {
            var lastX = IndexToX(_windowEnd, plot);
            var lastText = PriceChartMath.FormatAxisTimestamp(_points[_windowEnd].Timestamp, visibleSpan);
            var ft = CreateText(lastText, MonoTypeface, 10, AxisTextBrush, dpi);
            var labelX = Math.Clamp(lastX - ft.Width, plot.Left, plot.Right - ft.Width);

            if (labelX > lastDrawnRight + 10)
            {
                dc.DrawText(ft, new Point(labelX, plot.Bottom + 7));
            }
        }
    }

    private void DrawPriceCurve(
        DrawingContext dc,
        Rect plot,
        double minY,
        double maxY,
        bool effectiveLog,
        Color accentColor,
        Pen linePen)
    {
        var count = _windowEnd - _windowStart + 1;

        if (count == 1)
        {
            var x = IndexToX(_windowStart, plot);
            var y = PriceToY((double)_points[_windowStart].Price, minY, maxY, effectiveLog, plot);
            dc.DrawEllipse(new SolidColorBrush(accentColor), null, new Point(x, y), 4, 4);
            return;
        }

        var lineGeo = new StreamGeometry();
        double firstX = 0;
        double lastX = 0;
        double topCurveY = plot.Bottom;

        using (var ctx = lineGeo.Open())
        {
            for (var i = _windowStart; i <= _windowEnd; i++)
            {
                var x = IndexToX(i, plot);
                var y = PriceToY((double)_points[i].Price, minY, maxY, effectiveLog, plot);

                if (y < topCurveY)
                {
                    topCurveY = y;
                }

                if (i == _windowStart)
                {
                    firstX = x;
                    ctx.BeginFigure(new Point(x, y), isFilled: false, isClosed: false);
                }
                else
                {
                    ctx.LineTo(new Point(x, y), isStroked: true, isSmoothJoin: true);
                }

                lastX = x;
            }
        }

        lineGeo.Freeze();

        if (_chartStyle == PriceChartStyle.Area)
        {
            var areaGeo = new StreamGeometry();

            using (var ctx = areaGeo.Open())
            {
                var startY = PriceToY((double)_points[_windowStart].Price, minY, maxY, effectiveLog, plot);
                ctx.BeginFigure(new Point(firstX, plot.Bottom), isFilled: true, isClosed: true);
                ctx.LineTo(new Point(firstX, startY), isStroked: false, isSmoothJoin: false);

                for (var i = _windowStart + 1; i <= _windowEnd; i++)
                {
                    var x = IndexToX(i, plot);
                    var y = PriceToY((double)_points[i].Price, minY, maxY, effectiveLog, plot);
                    ctx.LineTo(new Point(x, y), isStroked: false, isSmoothJoin: false);
                }

                ctx.LineTo(new Point(lastX, plot.Bottom), isStroked: false, isSmoothJoin: false);
            }

            areaGeo.Freeze();

            var gradient = new LinearGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                StartPoint = new Point(0, Math.Max(plot.Top, topCurveY)),
                EndPoint = new Point(0, plot.Bottom)
            };
            gradient.GradientStops.Add(new GradientStop(Color.FromArgb(74, accentColor.R, accentColor.G, accentColor.B), 0.0));
            gradient.GradientStops.Add(new GradientStop(Color.FromArgb(22, accentColor.R, accentColor.G, accentColor.B), 0.65));
            gradient.GradientStops.Add(new GradientStop(Color.FromArgb(0, accentColor.R, accentColor.G, accentColor.B), 1.0));
            gradient.Freeze();

            dc.DrawGeometry(gradient, null, areaGeo);
        }

        dc.DrawGeometry(null, linePen, lineGeo);
    }

    private void DrawMovingAverageCurve(
        DrawingContext dc,
        Rect plot,
        double minY,
        double maxY,
        bool effectiveLog)
    {
        var maGeo = new StreamGeometry();
        var started = false;

        using (var ctx = maGeo.Open())
        {
            for (var i = _windowStart; i <= _windowEnd; i++)
            {
                if (_movingAverage[i] is not { } maValue)
                {
                    continue;
                }

                var pt = new Point(
                    IndexToX(i, plot),
                    PriceToY((double)maValue, minY, maxY, effectiveLog, plot));

                if (!started)
                {
                    ctx.BeginFigure(pt, isFilled: false, isClosed: false);
                    started = true;
                }
                else
                {
                    ctx.LineTo(pt, isStroked: true, isSmoothJoin: true);
                }
            }
        }

        if (started)
        {
            maGeo.Freeze();
            dc.DrawGeometry(null, MaPen, maGeo);
        }
    }

    private void DrawPeakTroughBadges(
        DrawingContext dc,
        Rect plot,
        PriceChartSummary summary,
        double minY,
        double maxY,
        bool effectiveLog,
        double dpi)
    {
        if (summary.High == summary.Low || _windowEnd - _windowStart < 3)
        {
            return;
        }

        // Máxima
        var highX = IndexToX(summary.HighIndex, plot);
        var highY = PriceToY((double)summary.High, minY, maxY, effectiveLog, plot);
        dc.DrawEllipse(UpBrush, HoleRingPen, new Point(highX, highY), 3.2, 3.2);
        DrawExtremeTag(dc, plot, highX, highY, $"Máx {PriceChartMath.FormatAxisPrice((double)summary.High)}", above: true, dpi);

        // Mínima
        var lowX = IndexToX(summary.LowIndex, plot);
        var lowY = PriceToY((double)summary.Low, minY, maxY, effectiveLog, plot);
        dc.DrawEllipse(DownBrush, HoleRingPen, new Point(lowX, lowY), 3.2, 3.2);
        DrawExtremeTag(dc, plot, lowX, lowY, $"Mín {PriceChartMath.FormatAxisPrice((double)summary.Low)}", above: false, dpi);
    }

    private static void DrawExtremeTag(
        DrawingContext dc,
        Rect plot,
        double anchorX,
        double anchorY,
        string label,
        bool above,
        double dpi)
    {
        var ft = CreateText(label, MonoTypeface, 9.5, InkMutedBrush, dpi);
        var padX = 5.0;
        var padY = 2.0;
        var w = ft.Width + padX * 2;
        var h = ft.Height + padY * 2;

        var x = Math.Clamp(anchorX - w / 2.0, plot.Left + 4, plot.Right - w - 4);
        var y = above
            ? Math.Max(plot.Top + 4, anchorY - h - 6)
            : Math.Min(plot.Bottom - h - 4, anchorY + 6);

        var rect = new Rect(x, y, w, h);
        dc.DrawRoundedRectangle(TooltipBgBrush, PlotBorderPen, rect, 4, 4);
        dc.DrawText(ft, new Point(x + padX, y + padY));
    }

    private void DrawMeasurementOverlay(
        DrawingContext dc,
        Rect plot,
        double minY,
        double maxY,
        bool effectiveLog,
        double dpi)
    {
        if (!_measureStartIndex.HasValue || !_measureEndIndex.HasValue)
        {
            return;
        }

        var measurement = PriceChartMath.MeasureRange(_points, _measureStartIndex.Value, _measureEndIndex.Value);

        if (measurement is null || measurement.Value.FromIndex == measurement.Value.ToIndex)
        {
            return;
        }

        var m = measurement.Value;
        var x1 = Math.Clamp(IndexToX(m.FromIndex, plot), plot.Left, plot.Right);
        var x2 = Math.Clamp(IndexToX(m.ToIndex, plot), plot.Left, plot.Right);
        var y1 = PriceToY((double)m.FromPrice, minY, maxY, effectiveLog, plot);
        var y2 = PriceToY((double)m.ToPrice, minY, maxY, effectiveLog, plot);

        var bandBrush = m.IsPositive ? UpBandBrush : DownBandBrush;
        var borderPen = m.IsPositive ? UpMeasurePen : DownMeasurePen;
        var dashPen = m.IsPositive ? UpMeasureDashPen : DownMeasureDashPen;
        var accentBrush = m.IsPositive ? UpBrush : DownBrush;

        // Faixa sombreada entre os dois instantes
        var bandRect = new Rect(Math.Min(x1, x2), plot.Top, Math.Max(1, Math.Abs(x2 - x1)), plot.Height);
        dc.DrawRectangle(bandBrush, null, bandRect);
        dc.DrawLine(borderPen, new Point(SnapHalf(x1), plot.Top), new Point(SnapHalf(x1), plot.Bottom));
        dc.DrawLine(borderPen, new Point(SnapHalf(x2), plot.Top), new Point(SnapHalf(x2), plot.Bottom));

        // Conector diagonal + pinos nas pontas
        dc.DrawLine(dashPen, new Point(x1, y1), new Point(x2, y2));
        dc.DrawEllipse(accentBrush, HoleRingPen, new Point(x1, y1), 4.2, 4.2);
        dc.DrawEllipse(accentBrush, HoleRingPen, new Point(x2, y2), 4.2, 4.2);

        // Cartão flutuante com a variação medida
        var includeTime = HasIntradayResolution();
        var visibleSpan = GetVisibleTimeSpan();
        var fromLabel = PriceChartMath.FormatAxisTimestamp(m.FromTimestamp, visibleSpan);
        var toLabel = PriceChartMath.FormatAxisTimestamp(m.ToTimestamp, visibleSpan);
        var durationText = PriceChartMath.FormatDuration(m.Duration);

        var line1 = CreateText(
            $"{BrlFormat.Percent(m.DeltaPercent)}  ({BrlFormat.SignedCurrency(m.DeltaValue, _currency)})",
            MonoBoldTypeface,
            12,
            accentBrush,
            dpi);

        var line2 = CreateText(
            $"{BrlFormat.Price(m.FromPrice, _currency)} → {BrlFormat.Price(m.ToPrice, _currency)}",
            MonoTypeface,
            10.5,
            InkBrush,
            dpi);

        var line3 = CreateText(
            $"{fromLabel} → {toLabel} · {durationText}",
            UiTypeface,
            10.5,
            InkMutedBrush,
            dpi);

        var padX = 10.0;
        var padY = 8.0;
        var cardW = Math.Max(line1.Width, Math.Max(line2.Width, line3.Width)) + padX * 2;
        var cardH = line1.Height + line2.Height + line3.Height + padY * 2 + 6;

        var centerX = (x1 + x2) / 2.0;
        var cardX = Math.Clamp(centerX - cardW / 2.0, plot.Left + 8, plot.Right - cardW - 8);
        var cardY = plot.Top + 10;

        var cardRect = new Rect(cardX, cardY, cardW, cardH);
        dc.DrawRoundedRectangle(TooltipBgBrush, borderPen, cardRect, 8, 8);

        var textY = cardY + padY;
        dc.DrawText(line1, new Point(cardX + padX, textY));
        textY += line1.Height + 3;
        dc.DrawText(line2, new Point(cardX + padX, textY));
        textY += line2.Height + 3;
        dc.DrawText(line3, new Point(cardX + padX, textY));
    }

    private void DrawCrosshairAndTooltip(
        DrawingContext dc,
        Rect plot,
        int hoverIndex,
        PriceChartSummary summary,
        double minY,
        double maxY,
        bool effectiveLog,
        Brush accentBrush,
        bool isUp,
        double dpi)
    {
        var idx = Math.Clamp(hoverIndex, _windowStart, _windowEnd);
        var point = _points[idx];
        var x = IndexToX(idx, plot);
        var y = PriceToY((double)point.Price, minY, maxY, effectiveLog, plot);
        var sx = SnapHalf(x);
        var sy = SnapHalf(y);

        // Linhas guia vertical e horizontal
        dc.DrawLine(CrosshairPen, new Point(sx, plot.Top + 1), new Point(sx, plot.Bottom - 1));
        dc.DrawLine(CrosshairPen, new Point(plot.Left + 1, sy), new Point(plot.Right - 1, sy));

        // Ponto ativo na média móvel (se habilitada)
        decimal? maValue = null;

        if (_showMovingAverage && idx < _movingAverage.Length && _movingAverage[idx] is { } ma)
        {
            maValue = ma;
            var maY = PriceToY((double)ma, minY, maxY, effectiveLog, plot);
            dc.DrawEllipse(MaBrush, HoleRingPen, new Point(x, maY), 3.5, 3.5);
        }

        // Halo + ponto ativo na curva de preço
        dc.DrawEllipse(isUp ? UpHaloBrush : DownHaloBrush, null, new Point(x, y), 9.0, 9.0);
        dc.DrawEllipse(accentBrush, HoleRingPen, new Point(x, y), 4.5, 4.5);

        // Pílula de preço no eixo Y (direita)
        DrawRightAxisPill(
            dc,
            plot,
            y,
            PriceChartMath.FormatAxisPrice((double)point.Price),
            PillBgBrush,
            PillBorderPen,
            InkBrush,
            dpi);

        // Pílula de data/hora no eixo X (base)
        var includeTime = HasIntradayResolution();
        var visibleSpan = GetVisibleTimeSpan();
        var tsText = PriceChartMath.FormatCrosshairTimestamp(point.Timestamp, visibleSpan, includeTime);
        var xPillText = CreateText(tsText, MonoTypeface, 10, InkBrush, dpi);
        var xPillW = xPillText.Width + 14;
        var xPillH = xPillText.Height + 6;
        var xPillX = Math.Clamp(x - xPillW / 2.0, plot.Left, plot.Right - xPillW);
        var xPillY = plot.Bottom + 4;

        dc.DrawRoundedRectangle(PillBgBrush, PillBorderPen, new Rect(xPillX, xPillY, xPillW, xPillH), 4, 4);
        dc.DrawText(xPillText, new Point(xPillX + 7, xPillY + 3));

        // Cartão HUD flutuante (oculto apenas durante uma medição ativa para não poluir)
        if (_isMeasuring || HasMeasurement)
        {
            return;
        }

        var deltaValue = point.Price - summary.Open;
        var deltaPercent = summary.Open > 0m ? (deltaValue / summary.Open) * 100m : 0m;
        var deltaBrush = deltaValue >= 0m ? UpBrush : DownBrush;

        var dateFt = CreateText(tsText, UiSemiBoldTypeface, 10.5, InkMutedBrush, dpi);
        var priceFt = CreateText(BrlFormat.Price(point.Price, _currency), MonoBoldTypeface, 13.5, InkBrush, dpi);
        var deltaFt = CreateText(
            $"{BrlFormat.Percent(deltaPercent)}  {BrlFormat.SignedCurrency(deltaValue, _currency)}",
            MonoTypeface,
            11,
            deltaBrush,
            dpi);

        FormattedText? maFt = null;

        if (maValue.HasValue)
        {
            maFt = CreateText(
                $"MM {_movingAveragePeriod}  {BrlFormat.Price(maValue.Value, _currency)}",
                MonoTypeface,
                10.5,
                MaBrush,
                dpi);
        }

        var padX = 11.0;
        var padY = 8.0;
        var contentW = Math.Max(dateFt.Width, Math.Max(priceFt.Width, deltaFt.Width));

        if (maFt is not null)
        {
            contentW = Math.Max(contentW, maFt.Width);
        }

        var boxW = contentW + padX * 2;
        var boxH = dateFt.Height + priceFt.Height + deltaFt.Height + padY * 2 + 6 + (maFt is not null ? maFt.Height + 4 : 0);

        // Posiciona à direita do crosshair e inverte automaticamente perto da borda direita
        var offsetX = 14.0;
        var boxX = x + offsetX + boxW <= plot.Right - 6
            ? x + offsetX
            : Math.Max(plot.Left + 6, x - offsetX - boxW);

        var boxY = Math.Clamp(y - boxH / 2.0, plot.Top + 8, plot.Bottom - boxH - 8);
        var boxRect = new Rect(boxX, boxY, boxW, boxH);

        dc.DrawRoundedRectangle(TooltipBgBrush, TooltipBorderPen, boxRect, 8, 8);

        var curY = boxY + padY;
        dc.DrawText(dateFt, new Point(boxX + padX, curY));
        curY += dateFt.Height + 3;
        dc.DrawText(priceFt, new Point(boxX + padX, curY));
        curY += priceFt.Height + 3;
        dc.DrawText(deltaFt, new Point(boxX + padX, curY));

        if (maFt is not null)
        {
            curY += deltaFt.Height + 4;
            dc.DrawText(maFt, new Point(boxX + padX, curY));
        }
    }

    private static void DrawRightAxisPill(
        DrawingContext dc,
        Rect plot,
        double centerY,
        string text,
        Brush fill,
        Pen? border,
        Brush foreground,
        double dpi)
    {
        var ft = CreateText(text, MonoBoldTypeface, 10.5, foreground, dpi);
        var pillW = Math.Max(ft.Width + 12, RightMargin - 10);
        var pillH = ft.Height + 6;
        var pillX = plot.Right + 4;
        var pillY = Math.Clamp(centerY - pillH / 2.0, plot.Top, plot.Bottom - pillH);

        dc.DrawRoundedRectangle(fill, border, new Rect(pillX, pillY, pillW, pillH), 4, 4);
        dc.DrawText(ft, new Point(pillX + 6, pillY + 3));
    }

    private static FormattedText CreateText(string text, Typeface typeface, double size, Brush brush, double dpi) =>
        new(
            text,
            BrlFormat.Culture,
            FlowDirection.LeftToRight,
            typeface,
            size,
            brush,
            dpi);

    private static double SnapHalf(double value) => Math.Floor(value) + 0.5;

    private static SolidColorBrush FrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Pen FrozenPen(Color color, double thickness)
    {
        var pen = new Pen(FrozenBrush(color), thickness)
        {
            LineJoin = PenLineJoin.Round,
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        pen.Freeze();
        return pen;
    }

    private static Pen FrozenDashedPen(Color color, double thickness, double[] dashes)
    {
        var pen = new Pen(FrozenBrush(color), thickness)
        {
            DashStyle = new DashStyle(dashes, 0)
        };
        pen.Freeze();
        return pen;
    }
}

using BolsaMonitor.Core.Charts;
using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Tests;

public sealed class PriceChartMathTests
{
    private static HistoryPoint[] SampleSeries(params decimal[] prices)
    {
        var baseTime = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);

        return prices
            .Select((price, index) => new HistoryPoint(
                baseTime.AddDays(index).ToUnixTimeMilliseconds(),
                price))
            .ToArray();
    }

    [Fact]
    public void ComputeSummary_CalculatesOpenCloseHighLowAndVariationForWindow()
    {
        var points = SampleSeries(100m, 120m, 95m, 110m, 80m);

        var summary = PriceChartMath.ComputeSummary(points, 1, 3);

        Assert.NotNull(summary);
        Assert.Equal(120m, summary.Value.Open);
        Assert.Equal(110m, summary.Value.Close);
        Assert.Equal(120m, summary.Value.High);
        Assert.Equal(1, summary.Value.HighIndex);
        Assert.Equal(95m, summary.Value.Low);
        Assert.Equal(2, summary.Value.LowIndex);
        Assert.Equal(-10m, summary.Value.ChangeValue);
        Assert.False(summary.Value.IsPositive);
        Assert.Equal(-8.33m, Math.Round(summary.Value.ChangePercent, 2));
    }

    [Fact]
    public void ComputeSummary_ReturnsNullForEmptySeries()
    {
        Assert.Null(PriceChartMath.ComputeSummary(Array.Empty<HistoryPoint>(), 0, 0));
    }

    [Fact]
    public void ComputeMovingAverage_AlignsWithPointsAndLeavesLeadingNulls()
    {
        var points = SampleSeries(10m, 20m, 30m, 40m, 50m);

        var sma = PriceChartMath.ComputeMovingAverage(points, 3);

        Assert.Equal(5, sma.Length);
        Assert.Null(sma[0]);
        Assert.Null(sma[1]);
        Assert.Equal(20m, sma[2]);
        Assert.Equal(30m, sma[3]);
        Assert.Equal(40m, sma[4]);
    }

    [Fact]
    public void ComputeNiceTicks_ProducesCleanOrderedIntervalsInsideBounds()
    {
        var ticks = PriceChartMath.ComputeNiceTicks(40_120, 71_950, targetCount: 6);

        Assert.InRange(ticks.Count, 4, 9);

        for (var i = 1; i < ticks.Count; i++)
        {
            Assert.True(ticks[i] > ticks[i - 1]);
            Assert.True(ticks[i] >= 40_120 && ticks[i] <= 71_950);
        }
    }

    [Fact]
    public void ComputeNiceTicks_SupportsLogarithmicScale()
    {
        var ticks = PriceChartMath.ComputeNiceTicks(100, 10_000, targetCount: 5, logarithmic: true);

        Assert.True(ticks.Count >= 3);

        for (var i = 1; i < ticks.Count; i++)
        {
            Assert.True(ticks[i] > ticks[i - 1]);
        }
    }

    [Fact]
    public void ZoomWindow_NarrowsAroundAnchorAndClampsToMinVisiblePoints()
    {
        var zoomed = PriceChartMath.ZoomWindow(
            totalCount: 100,
            currentStart: 0,
            currentEnd: 99,
            anchorRatio: 0.75,
            zoomFactor: 0.5,
            minVisiblePoints: 6);

        Assert.Equal(50, zoomed.Count);
        Assert.InRange(zoomed.StartIndex, 30, 45);
        Assert.InRange(zoomed.EndIndex, 79, 94);

        var extreme = PriceChartMath.ZoomWindow(100, zoomed.StartIndex, zoomed.EndIndex, 0.5, 0.01, minVisiblePoints: 6);
        Assert.Equal(6, extreme.Count);
    }

    [Fact]
    public void PanWindow_PreservesWindowWidthAndClampsAtEdges()
    {
        var pannedRight = PriceChartMath.PanWindow(100, 20, 49, 25);
        Assert.Equal(45, pannedRight.StartIndex);
        Assert.Equal(74, pannedRight.EndIndex);
        Assert.Equal(30, pannedRight.Count);

        var clampedRight = PriceChartMath.PanWindow(100, 45, 74, 200);
        Assert.Equal(70, clampedRight.StartIndex);
        Assert.Equal(99, clampedRight.EndIndex);

        var clampedLeft = PriceChartMath.PanWindow(100, 10, 39, -50);
        Assert.Equal(0, clampedLeft.StartIndex);
        Assert.Equal(29, clampedLeft.EndIndex);
    }

    [Fact]
    public void MeasureRange_OrdersIndicesAndComputesSignedDeltaAndDuration()
    {
        var points = SampleSeries(50m, 60m, 40m, 75m);

        // Arraste da direita para a esquerda também deve medir cronologicamente (do mais antigo ao mais recente).
        var measurement = PriceChartMath.MeasureRange(points, indexA: 3, indexB: 1);

        Assert.NotNull(measurement);
        Assert.Equal(1, measurement.Value.FromIndex);
        Assert.Equal(3, measurement.Value.ToIndex);
        Assert.Equal(60m, measurement.Value.FromPrice);
        Assert.Equal(75m, measurement.Value.ToPrice);
        Assert.Equal(15m, measurement.Value.DeltaValue);
        Assert.Equal(25m, measurement.Value.DeltaPercent);
        Assert.Equal(TimeSpan.FromDays(2), measurement.Value.Duration);
        Assert.True(measurement.Value.IsPositive);
    }

    [Fact]
    public void FormatDuration_ProducesPortugueseLabels()
    {
        Assert.Equal("30 min", PriceChartMath.FormatDuration(TimeSpan.FromMinutes(30)));
        Assert.Equal("3h 15min", PriceChartMath.FormatDuration(TimeSpan.FromHours(3) + TimeSpan.FromMinutes(15)));
        Assert.Equal("1 dia", PriceChartMath.FormatDuration(TimeSpan.FromDays(1)));
        Assert.Equal("14 dias", PriceChartMath.FormatDuration(TimeSpan.FromDays(14)));
        Assert.Equal("3 meses", PriceChartMath.FormatDuration(TimeSpan.FromDays(92)));
    }
}

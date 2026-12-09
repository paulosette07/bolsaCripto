using System.Globalization;

using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Charts;

/// <summary>Janela visível (índices inclusivos) dentro de uma série de histórico.</summary>
public readonly record struct ChartWindow(int StartIndex, int EndIndex)
{
    public int Count => EndIndex >= StartIndex ? EndIndex - StartIndex + 1 : 0;
}

/// <summary>Estatísticas do recorte visível do gráfico (abertura, máxima, mínima e variação).</summary>
public readonly record struct PriceChartSummary(
    decimal Open,
    decimal Close,
    decimal High,
    decimal Low,
    int HighIndex,
    int LowIndex,
    decimal ChangeValue,
    decimal ChangePercent)
{
    public bool IsPositive => ChangeValue >= 0m;
}

/// <summary>Resultado da medição interativa entre dois pontos do gráfico (arraste / régua).</summary>
public readonly record struct RangeMeasurement(
    int FromIndex,
    int ToIndex,
    long FromTimestamp,
    long ToTimestamp,
    decimal FromPrice,
    decimal ToPrice,
    decimal DeltaValue,
    decimal DeltaPercent,
    TimeSpan Duration)
{
    public bool IsPositive => DeltaValue >= 0m;
}

/// <summary>
/// Cálculos puros para o gráfico interativo de preço: resumo do período, média móvel,
/// escala de eixo "limpa", zoom/pan ancorado no cursor, medição entre dois pontos e
/// formatação contextual de datas.
///
/// Mantido no Core sem dependência de WPF para ser 100% coberto por testes unitários.
/// </summary>
public static class PriceChartMath
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Calcula abertura, fechamento, máxima, mínima e variação da janela visível.</summary>
    public static PriceChartSummary? ComputeSummary(
        IReadOnlyList<HistoryPoint> points,
        int startIndex,
        int endIndex)
    {
        if (points.Count == 0)
        {
            return null;
        }

        var start = Math.Clamp(startIndex, 0, points.Count - 1);
        var end = Math.Clamp(endIndex, start, points.Count - 1);

        var open = points[start].Price;
        var close = points[end].Price;
        var high = open;
        var low = open;
        var highIndex = start;
        var lowIndex = start;

        for (var i = start + 1; i <= end; i++)
        {
            var price = points[i].Price;

            if (price > high)
            {
                high = price;
                highIndex = i;
            }

            if (price < low)
            {
                low = price;
                lowIndex = i;
            }
        }

        var changeValue = close - open;
        var changePercent = open > 0m ? (changeValue / open) * 100m : 0m;

        return new PriceChartSummary(
            open,
            close,
            high,
            low,
            highIndex,
            lowIndex,
            changeValue,
            changePercent);
    }

    /// <summary>Escolhe a janela da média móvel conforme a densidade da série.</summary>
    public static int ResolveMovingAveragePeriod(int pointCount) => pointCount switch
    {
        >= 40 => 20,
        >= 16 => 7,
        >= 6 => 5,
        _ => 3
    };

    /// <summary>
    /// Média móvel simples (SMA) alinhada aos índices da série.
    /// Posições anteriores ao período completo ficam como `null`.
    /// </summary>
    public static decimal?[] ComputeMovingAverage(IReadOnlyList<HistoryPoint> points, int period)
    {
        var result = new decimal?[points.Count];

        if (points.Count == 0 || period < 2 || points.Count < period)
        {
            return result;
        }

        decimal rollingSum = 0m;

        for (var i = 0; i < points.Count; i++)
        {
            rollingSum += points[i].Price;

            if (i >= period)
            {
                rollingSum -= points[i - period].Price;
            }

            if (i >= period - 1)
            {
                result[i] = rollingSum / period;
            }
        }

        return result;
    }

    /// <summary>
    /// Calcula uma faixa vertical com folga confortável para linha, área e rótulos
    /// de máxima/mínima não colarem na borda.
    /// </summary>
    public static (double Min, double Max) ComputeYBounds(
        double minPrice,
        double maxPrice,
        bool logarithmic,
        double paddingRatio = 0.08)
    {
        if (logarithmic && minPrice > 0 && maxPrice > 0)
        {
            var logMin = Math.Log10(minPrice);
            var logMax = Math.Log10(maxPrice);

            if (Math.Abs(logMax - logMin) < 1e-6)
            {
                return (Math.Pow(10, logMin - 0.03), Math.Pow(10, logMax + 0.03));
            }

            var logPad = (logMax - logMin) * paddingRatio;

            return (Math.Pow(10, logMin - logPad), Math.Pow(10, logMax + logPad));
        }

        if (Math.Abs(maxPrice - minPrice) < 1e-9)
        {
            var pad = minPrice == 0 ? 1.0 : Math.Abs(minPrice) * 0.05;

            return (minPrice - pad, maxPrice + pad);
        }

        var slack = (maxPrice - minPrice) * paddingRatio;
        var lower = minPrice - slack;

        // Preço nunca é negativo: só cruza o zero se a série original já for <= 0.
        if (minPrice > 0 && lower < 0)
        {
            lower = 0;
        }

        return (lower, maxPrice + slack);
    }

    /// <summary>
    /// Gera marcas "redondas" para o eixo Y (estilo TradingView / Google Finance),
    /// usando múltiplos de 1, 2, 2.5 ou 5 na potência de 10 adequada.
    /// </summary>
    public static IReadOnlyList<double> ComputeNiceTicks(
        double min,
        double max,
        int targetCount = 5,
        bool logarithmic = false)
    {
        if (targetCount < 2 || max <= min || double.IsNaN(min) || double.IsNaN(max))
        {
            return Array.Empty<double>();
        }

        if (logarithmic && min > 0 && max > 0)
        {
            return ComputeNiceLogTicks(min, max, targetCount);
        }

        var span = max - min;
        var roughStep = span / Math.Max(1, targetCount - 1);
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(roughStep)));
        var residual = roughStep / magnitude;

        var niceFactor = residual switch
        {
            <= 1.2 => 1.0,
            <= 2.2 => 2.0,
            <= 3.5 => 2.5,
            <= 7.0 => 5.0,
            _ => 10.0
        };

        var step = niceFactor * magnitude;
        var first = Math.Ceiling(min / step) * step;
        var ticks = new List<double>(targetCount + 3);

        for (var value = first; value <= max + (step * 1e-6); value += step)
        {
            // Evita "-0" por arredondamento de ponto flutuante.
            var cleaned = Math.Abs(value) < step * 1e-9 ? 0.0 : value;
            ticks.Add(cleaned);

            if (ticks.Count > 24)
            {
                break;
            }
        }

        return ticks;
    }

    private static IReadOnlyList<double> ComputeNiceLogTicks(double min, double max, int targetCount)
    {
        var logMin = Math.Log10(min);
        var logMax = Math.Log10(max);
        var ticks = new List<double>(targetCount + 2);

        for (var i = 0; i < targetCount; i++)
        {
            var t = targetCount == 1 ? 0.5 : (double)i / (targetCount - 1);
            var raw = Math.Pow(10, logMin + (logMax - logMin) * t);
            var magnitude = Math.Pow(10, Math.Floor(Math.Log10(raw)) - 1);
            var rounded = Math.Round(raw / magnitude) * magnitude;

            if (rounded >= min && rounded <= max && (ticks.Count == 0 || rounded > ticks[^1] * 1.001))
            {
                ticks.Add(rounded);
            }
        }

        return ticks;
    }

    /// <summary>
    /// Aplica zoom na janela visível mantendo o ponto sob o cursor (`anchorRatio`)
    /// fixo na tela — o mesmo comportamento de zoom do TradingView.
    /// `zoomFactor &lt; 1` aproxima; `zoomFactor &gt; 1` afasta.
    /// </summary>
    public static ChartWindow ZoomWindow(
        int totalCount,
        int currentStart,
        int currentEnd,
        double anchorRatio,
        double zoomFactor,
        int minVisiblePoints = 6)
    {
        if (totalCount <= 1)
        {
            return new ChartWindow(0, Math.Max(0, totalCount - 1));
        }

        var minSpan = Math.Min(totalCount, Math.Max(2, minVisiblePoints));
        var start = Math.Clamp(currentStart, 0, totalCount - 1);
        var end = Math.Clamp(currentEnd, start, totalCount - 1);
        var currentSpan = Math.Max(1, end - start + 1);

        var clampedAnchor = Math.Clamp(anchorRatio, 0.0, 1.0);
        var anchorIndex = start + (end - start) * clampedAnchor;

        var targetSpan = (int)Math.Round(currentSpan * zoomFactor);

        // Garante que um clique de zoom realmente altere a janela mesmo em séries curtas.
        if (targetSpan == currentSpan)
        {
            targetSpan = zoomFactor < 1.0 ? currentSpan - 1 : currentSpan + 1;
        }

        targetSpan = Math.Clamp(targetSpan, minSpan, totalCount);

        var newStart = (int)Math.Round(anchorIndex - (targetSpan - 1) * clampedAnchor);
        var newEnd = newStart + targetSpan - 1;

        if (newStart < 0)
        {
            newStart = 0;
            newEnd = targetSpan - 1;
        }
        else if (newEnd > totalCount - 1)
        {
            newEnd = totalCount - 1;
            newStart = newEnd - targetSpan + 1;
        }

        return new ChartWindow(newStart, newEnd);
    }

    /// <summary>Desloca a janela visível horizontalmente sem alterar o nível de zoom.</summary>
    public static ChartWindow PanWindow(int totalCount, int currentStart, int currentEnd, int deltaPoints)
    {
        if (totalCount <= 1)
        {
            return new ChartWindow(0, Math.Max(0, totalCount - 1));
        }

        var start = Math.Clamp(currentStart, 0, totalCount - 1);
        var end = Math.Clamp(currentEnd, start, totalCount - 1);
        var width = end - start;

        var newStart = Math.Clamp(start + deltaPoints, 0, totalCount - 1 - width);

        return new ChartWindow(newStart, newStart + width);
    }

    /// <summary>Mede a variação de preço e o tempo decorrido entre dois pontos quaisquer.</summary>
    public static RangeMeasurement? MeasureRange(
        IReadOnlyList<HistoryPoint> points,
        int indexA,
        int indexB)
    {
        if (points.Count == 0)
        {
            return null;
        }

        var a = Math.Clamp(indexA, 0, points.Count - 1);
        var b = Math.Clamp(indexB, 0, points.Count - 1);
        var fromIndex = Math.Min(a, b);
        var toIndex = Math.Max(a, b);

        var from = points[fromIndex];
        var to = points[toIndex];
        var deltaValue = to.Price - from.Price;
        var deltaPercent = from.Price > 0m ? (deltaValue / from.Price) * 100m : 0m;
        var duration = TimeSpan.FromMilliseconds(Math.Max(0, to.Timestamp - from.Timestamp));

        return new RangeMeasurement(
            fromIndex,
            toIndex,
            from.Timestamp,
            to.Timestamp,
            from.Price,
            to.Price,
            deltaValue,
            deltaPercent,
            duration);
    }

    /// <summary>Formata o eixo Y de forma compacta, respeitando a magnitude do ativo.</summary>
    public static string FormatAxisPrice(double value)
    {
        var abs = Math.Abs(value);

        return abs switch
        {
            >= 10_000 => value.ToString("N0", PtBr),
            >= 1_000 => value.ToString("N0", PtBr),
            >= 1 => value.ToString("N2", PtBr),
            >= 0.01 => value.ToString("N4", PtBr),
            _ => value.ToString("N6", PtBr)
        };
    }

    /// <summary>Rótulo do eixo X adaptado automaticamente ao intervalo visível (inclusive com zoom).</summary>
    public static string FormatAxisTimestamp(long unixMilliseconds, TimeSpan visibleSpan)
    {
        var moment = DateTimeOffset.FromUnixTimeMilliseconds(unixMilliseconds).ToLocalTime();

        if (visibleSpan.TotalHours <= 36)
        {
            return moment.ToString("HH:mm", PtBr);
        }

        if (visibleSpan.TotalDays <= 10)
        {
            return moment.ToString("dd/MM HH:mm", PtBr);
        }

        if (visibleSpan.TotalDays <= 380)
        {
            return moment.ToString("dd/MM", PtBr);
        }

        return moment.ToString("MMM/yy", PtBr);
    }

    /// <summary>Data/hora completa para tooltip e pílula do eixo X no crosshair.</summary>
    public static string FormatCrosshairTimestamp(long unixMilliseconds, TimeSpan stepOrSpan, bool includeTime)
    {
        var moment = DateTimeOffset.FromUnixTimeMilliseconds(unixMilliseconds).ToLocalTime();

        return includeTime
            ? moment.ToString("dd/MM/yyyy · HH:mm", PtBr)
            : moment.ToString("dd/MM/yyyy", PtBr);
    }

    /// <summary>Duração legível em português para o cartão de medição de trecho.</summary>
    public static string FormatDuration(TimeSpan duration)
    {
        if (duration.TotalMinutes < 60)
        {
            var minutes = Math.Max(1, (int)Math.Round(duration.TotalMinutes));

            return $"{minutes} min";
        }

        if (duration.TotalHours < 24)
        {
            var hours = (int)duration.TotalHours;
            var minutes = duration.Minutes;

            return minutes > 0 ? $"{hours}h {minutes}min" : $"{hours}h";
        }

        if (duration.TotalDays < 60)
        {
            var days = (int)Math.Round(duration.TotalDays);

            return days == 1 ? "1 dia" : $"{days} dias";
        }

        if (duration.TotalDays < 365)
        {
            var months = Math.Max(1, (int)Math.Round(duration.TotalDays / 30.4375));

            return months == 1 ? "1 mês" : $"{months} meses";
        }

        var years = duration.TotalDays / 365.25;

        return years.ToString("0.#", PtBr) + (years < 1.5 ? " ano" : " anos");
    }
}

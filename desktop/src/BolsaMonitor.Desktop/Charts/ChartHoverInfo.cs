using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Desktop.Charts;

/// <summary>Estilo de desenho da série principal.</summary>
public enum PriceChartStyle
{
    Area,
    Line
}

/// <summary>
/// Dados do ponto sob o cursor no gráfico, enviados ao ViewModel para atualizar
/// o cabeçalho em tempo real (como Google Finance, Coinbase e TradingView).
/// </summary>
public sealed record ChartHoverInfo(
    decimal Price,
    long Timestamp,
    decimal ReferencePrice,
    decimal DeltaValue,
    decimal DeltaPercent,
    decimal? MovingAverage,
    int MovingAveragePeriod,
    string FormattedTimestamp,
    DisplayCurrency Currency);

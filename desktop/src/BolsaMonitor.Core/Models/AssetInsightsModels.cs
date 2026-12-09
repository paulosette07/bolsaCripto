namespace BolsaMonitor.Core.Models;

/// <summary>Notícia específica de uma empresa ou criptomoeda.</summary>
public sealed record AssetNewsItem(
    string Id,
    string Title,
    string Url,
    string Source,
    DateTimeOffset? PublishedAt);

/// <summary>Consenso de analistas (recomendação, preço-alvo e distribuição de votos).</summary>
public sealed record AnalystConsensus(
    string? RecommendationKey,
    decimal? RecommendationMean,
    int? AnalystCount,
    decimal? TargetLow,
    decimal? TargetMean,
    decimal? TargetHigh,
    decimal? UpsidePercent,
    int StrongBuy,
    int Buy,
    int Hold,
    int Sell,
    int StrongSell)
{
    public int TotalVotes => StrongBuy + Buy + Hold + Sell + StrongSell;
}

/// <summary>Indicadores fundamentalistas, faixa 52s, perfil e consenso de uma ação/FII.</summary>
public sealed record StockFundamentals(
    decimal? MarketCap,
    decimal? DividendYield,
    decimal? PayoutRatio,
    decimal? PeRatio,
    decimal? PriceToBook,
    decimal? EvToEbitda,
    decimal? Roe,
    decimal? ProfitMargin,
    decimal? RevenueGrowth,
    decimal? DebtToEquity,
    decimal? Eps,
    decimal? Beta,
    decimal? FiftyTwoWeekLow,
    decimal? FiftyTwoWeekHigh,
    decimal? DayLow,
    decimal? DayHigh,
    decimal? Volume,
    string? Sector,
    string? Industry,
    int? Employees,
    string? Website,
    string? Summary,
    AnalystConsensus? Analysts);

/// <summary>Tokenomics, extremos históricos, desempenho e sentimento de uma criptomoeda.</summary>
public sealed record CryptoInsights(
    int? MarketCapRank,
    decimal? MarketCap,
    decimal? FullyDilutedValuation,
    decimal? Volume24h,
    decimal? VolumeToMarketCap,
    decimal? CirculatingSupply,
    decimal? TotalSupply,
    decimal? MaxSupply,
    decimal? SupplyIssuedPercent,
    decimal? Ath,
    decimal? AthChangePercent,
    string? AthDate,
    decimal? Atl,
    decimal? AtlChangePercent,
    string? AtlDate,
    decimal? Change7d,
    decimal? Change30d,
    decimal? Change1y,
    decimal? SentimentUpPercent,
    decimal? SentimentDownPercent,
    int? FearGreedValue,
    string? FearGreedLabel,
    IReadOnlyList<string> Categories,
    string? GenesisDate,
    string? Website,
    string? Summary);

/// <summary>Ficha completa de inteligência de um ativo (espelha `web/lib/market/insights-types.ts`).</summary>
public sealed record AssetInsights(
    string Ticker,
    AssetType AssetType,
    string Currency,
    StockFundamentals? Stock,
    CryptoInsights? Crypto,
    IReadOnlyList<AssetNewsItem> News,
    DateTimeOffset UpdatedAt);

public static class AssetInsightsLabels
{
    public static string RecommendationLabel(string? key) => (key ?? string.Empty).ToLowerInvariant() switch
    {
        "strong_buy" or "strongbuy" => "Compra forte",
        "buy" => "Compra",
        "hold" => "Manter",
        "underperform" or "sell" => "Venda",
        "strong_sell" or "strongsell" => "Venda forte",
        _ => "Sem consenso"
    };

    /// <summary>Retorna +1 para alta/compra, -1 para queda/venda, 0 para neutro/manter.</summary>
    public static int RecommendationTone(string? key) => (key ?? string.Empty).ToLowerInvariant() switch
    {
        "strong_buy" or "strongbuy" or "buy" => 1,
        "underperform" or "sell" or "strong_sell" or "strongsell" => -1,
        _ => 0
    };

    public static string FearGreedLabelPtBr(string? classification) => (classification ?? string.Empty).ToLowerInvariant() switch
    {
        "extreme fear" => "Medo extremo",
        "fear" => "Medo",
        "neutral" => "Neutro",
        "greed" => "Ganância",
        "extreme greed" => "Ganância extrema",
        _ => string.IsNullOrWhiteSpace(classification) ? "Neutro" : classification.Trim()
    };
}

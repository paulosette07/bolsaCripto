using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Desktop.Demo;

/// <summary>
/// Dados demonstrativos de fundamentos, consenso de especialistas, sentimento e
/// notícias específicas para o modo <c>--demo</c> (sem rede).
/// </summary>
public sealed class DemoAssetInsightsService : IAssetInsightsService
{
    private const decimal DemoUsdRate = 5.4m;

    public Task<AssetInsights?> GetAsync(
        AssetRef asset,
        DisplayCurrency currency,
        decimal? currentPrice,
        string? assetName,
        CancellationToken cancellationToken = default)
    {
        var ticker = asset.Ticker.Trim().ToUpperInvariant();
        var now = DateTimeOffset.UtcNow;

        if (asset.AssetType == AssetType.Crypto)
        {
            return Task.FromResult<AssetInsights?>(BuildCryptoDemo(ticker, currency, now));
        }

        return Task.FromResult<AssetInsights?>(BuildStockDemo(ticker, currentPrice ?? 38.42m, now));
    }

    private static AssetInsights BuildStockDemo(string ticker, decimal price, DateTimeOffset now)
    {
        var isFii = ticker.EndsWith("11", StringComparison.Ordinal);

        var stock = ticker switch
        {
            "VALE3" => new StockFundamentals(
                MarketCap: 249_380_000_000m,
                DividendYield: 8.15m,
                PayoutRatio: 44.20m,
                PeRatio: 7.42m,
                PriceToBook: 1.28m,
                EvToEbitda: 4.15m,
                Roe: 18.60m,
                ProfitMargin: 21.40m,
                RevenueGrowth: 4.80m,
                DebtToEquity: 41.20m,
                Eps: 8.34m,
                Beta: 0.92m,
                FiftyTwoWeekLow: 52.10m,
                FiftyTwoWeekHigh: 74.80m,
                DayLow: 60.95m,
                DayHigh: 62.40m,
                Volume: 28_400_000m,
                Sector: "Materiais Básicos",
                Industry: "Mineração e Metais",
                Employees: 66_800,
                Website: "https://vale.com",
                Summary: "Uma das maiores produtoras mundiais de minério de ferro, pelotas e níquel, com logística integrada de ferrovias e portos no Brasil e atuação global.",
                Analysts: new AnalystConsensus(
                    RecommendationKey: "buy",
                    RecommendationMean: 1.75m,
                    AnalystCount: 11,
                    TargetLow: 62.00m,
                    TargetMean: 76.50m,
                    TargetHigh: 89.00m,
                    UpsidePercent: Math.Round((76.50m - price) / price * 100m, 2),
                    StrongBuy: 4,
                    Buy: 5,
                    Hold: 2,
                    Sell: 0,
                    StrongSell: 0)),

            _ when isFii => new StockFundamentals(
                MarketCap: 5_480_000_000m,
                DividendYield: 9.85m,
                PayoutRatio: 95.00m,
                PeRatio: null,
                PriceToBook: 1.02m,
                EvToEbitda: null,
                Roe: null,
                ProfitMargin: null,
                RevenueGrowth: null,
                DebtToEquity: null,
                Eps: null,
                Beta: 0.45m,
                FiftyTwoWeekLow: 148.20m,
                FiftyTwoWeekHigh: 169.90m,
                DayLow: 161.40m,
                DayHigh: 163.10m,
                Volume: 92_500m,
                Sector: "Imobiliário",
                Industry: "Fundo Imobiliário (FII)",
                Employees: null,
                Website: null,
                Summary: "Fundo de investimento imobiliário focado na aquisição e exploração comercial de galpões logísticos de alto padrão e contratos atípicos de longo prazo.",
                Analysts: null),

            _ => new StockFundamentals(
                MarketCap: 512_400_000_000m,
                DividendYield: 14.80m,
                PayoutRatio: 45.00m,
                PeRatio: 4.12m,
                PriceToBook: 1.14m,
                EvToEbitda: 3.18m,
                Roe: 28.40m,
                ProfitMargin: 23.80m,
                RevenueGrowth: 6.20m,
                DebtToEquity: 68.50m,
                Eps: 9.32m,
                Beta: 1.08m,
                FiftyTwoWeekLow: 31.20m,
                FiftyTwoWeekHigh: 42.95m,
                DayLow: 37.90m,
                DayHigh: 38.85m,
                Volume: 41_250_000m,
                Sector: "Energia",
                Industry: "Petróleo, Gás e Biocombustíveis",
                Employees: 46_730,
                Website: "https://petrobras.com.br",
                Summary: "Empresa integrada de energia focada na exploração e produção de petróleo e gás em águas profundas e ultraprofundas (pré-sal), refino, transporte e comercialização.",
                Analysts: new AnalystConsensus(
                    RecommendationKey: "buy",
                    RecommendationMean: 1.54m,
                    AnalystCount: 12,
                    TargetLow: 36.00m,
                    TargetMean: 46.80m,
                    TargetHigh: 55.00m,
                    UpsidePercent: Math.Round((46.80m - price) / price * 100m, 2),
                    StrongBuy: 3,
                    Buy: 7,
                    Hold: 2,
                    Sell: 0,
                    StrongSell: 0))
        };

        var news = new[]
        {
            new AssetNewsItem(
                $"demo-{ticker}-1",
                $"{ticker}: analistas mantêm recomendação de compra após revisão de fluxo de caixa",
                "https://www.infomoney.com.br",
                "InfoMoney",
                now.AddHours(-2)),
            new AssetNewsItem(
                $"demo-{ticker}-2",
                $"O que esperar dos próximos dividendos de {ticker} segundo relatórios de bancos",
                "https://valor.globo.com",
                "Valor Econômico",
                now.AddHours(-6)),
            new AssetNewsItem(
                $"demo-{ticker}-3",
                $"Mercado acompanha guidance operacional e disciplina de capital de {ticker}",
                "https://www.bloomberglinea.com.br",
                "Bloomberg Línea",
                now.AddDays(-1))
        };

        return new AssetInsights(ticker, AssetType.Stock, "BRL", stock, null, news, now);
    }

    private static AssetInsights BuildCryptoDemo(string ticker, DisplayCurrency currency, DateTimeOffset now)
    {
        var scale = currency == DisplayCurrency.Usd ? 1m / DemoUsdRate : 1m;

        var crypto = ticker switch
        {
            "ETH" => new CryptoInsights(
                MarketCapRank: 2,
                MarketCap: Math.Round(2_280_000_000_000m * scale, 2),
                FullyDilutedValuation: Math.Round(2_280_000_000_000m * scale, 2),
                Volume24h: Math.Round(112_000_000_000m * scale, 2),
                VolumeToMarketCap: 4.91m,
                CirculatingSupply: 120_420_000m,
                TotalSupply: 120_420_000m,
                MaxSupply: null,
                SupplyIssuedPercent: null,
                Ath: Math.Round(26_400m * scale, 2),
                AthChangePercent: -28.25m,
                AthDate: "2021-11-10",
                Atl: Math.Round(2.35m * scale, 2),
                AtlChangePercent: 805_800m,
                AtlDate: "2015-10-20",
                Change7d: 3.85m,
                Change30d: -6.40m,
                Change1y: 29.10m,
                SentimentUpPercent: 71.2m,
                SentimentDownPercent: 28.8m,
                FearGreedValue: 58,
                FearGreedLabel: "Ganância",
                Categories: new[] { "Layer 1 (L1)", "Smart Contract Platform", "Proof of Stake" },
                GenesisDate: "2015-07-30",
                Website: "https://ethereum.org",
                Summary: "Plataforma descentralizada líder em contratos inteligentes, finanças descentralizadas (DeFi) e ecossistema de segundas camadas (Layer 2)."),

            _ => new CryptoInsights(
                MarketCapRank: 1,
                MarketCap: Math.Round(12_120_000_000_000m * scale, 2),
                FullyDilutedValuation: Math.Round(12_860_000_000_000m * scale, 2),
                Volume24h: Math.Round(218_500_000_000m * scale, 2),
                VolumeToMarketCap: 1.80m,
                CirculatingSupply: 19_980_000m,
                TotalSupply: 19_980_000m,
                MaxSupply: 21_000_000m,
                SupplyIssuedPercent: 95.14m,
                Ath: Math.Round(680_800m * scale, 2),
                AthChangePercent: -10.04m,
                AthDate: "2025-10-06",
                Atl: Math.Round(365m * scale, 2),
                AtlChangePercent: 167_700m,
                AtlDate: "2013-07-06",
                Change7d: 4.18m,
                Change30d: -8.35m,
                Change1y: 42.60m,
                SentimentUpPercent: 68.4m,
                SentimentDownPercent: 31.6m,
                FearGreedValue: 58,
                FearGreedLabel: "Ganância",
                Categories: new[] { "Layer 1 (L1)", "Proof of Work (PoW)", "Reserva de Valor" },
                GenesisDate: "2009-01-03",
                Website: "https://bitcoin.org",
                Summary: "Primeira e maior rede monetária descentralizada do mundo, com política monetária auditável e oferta máxima limitada a 21 milhões de unidades.")
        };

        var news = new[]
        {
            new AssetNewsItem(
                $"demo-{ticker}-1",
                $"{ticker}: fluxo institucional em ETFs volta a acelerar nesta semana",
                "https://www.infomoney.com.br",
                "InfoMoney",
                now.AddHours(-1)),
            new AssetNewsItem(
                $"demo-{ticker}-2",
                $"Análise on-chain aponta queda de reservas de {ticker} em corretoras",
                "https://portaldobitcoin.uol.com.br",
                "Portal do Bitcoin",
                now.AddHours(-5)),
            new AssetNewsItem(
                $"demo-{ticker}-3",
                $"O que os estrategistas globais projetam para {ticker} no próximo trimestre",
                "https://exame.com/future-of-money/",
                "Exame",
                now.AddDays(-1))
        };

        return new AssetInsights(ticker, AssetType.Crypto, currency.ToCode(), null, crypto, news, now);
    }
}

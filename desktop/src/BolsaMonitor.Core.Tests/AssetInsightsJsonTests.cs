using BolsaMonitor.Core.Api;
using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Tests;

public sealed class AssetInsightsJsonTests
{
    [Fact]
    public void Parse_StockPayload_DeserializesFundamentalsAnalystsAndNews()
    {
        const string json = """
        {
          "ticker": "PETR4",
          "assetType": "stock",
          "currency": "BRL",
          "stock": {
            "marketCap": 554600890368,
            "dividendYield": 8.69,
            "payoutRatio": 33.39,
            "peRatio": 3.69,
            "priceToBook": 1.04,
            "evToEbitda": 3.06,
            "roe": 30.24,
            "profitMargin": 23.8,
            "revenueGrowth": 5.2,
            "debtToEquity": 65.1,
            "eps": 10.42,
            "beta": 1.05,
            "fiftyTwoWeekLow": 31.1,
            "fiftyTwoWeekHigh": 43.2,
            "dayLow": 38.0,
            "dayHigh": 38.9,
            "volume": 42000000,
            "sector": "Energia",
            "industry": "Oil & Gas Integrated",
            "employees": 46730,
            "website": "https://petrobras.com.br",
            "summary": "Empresa integrada de energia.",
            "analysts": {
              "recommendationKey": "buy",
              "recommendationMean": 1.54,
              "analystCount": 12,
              "targetLow": 44.0,
              "targetMean": 57.03,
              "targetHigh": 68.0,
              "upsidePercent": 21.5,
              "strongBuy": 3,
              "buy": 8,
              "hold": 2,
              "sell": 0,
              "strongSell": 0
            }
          },
          "crypto": null,
          "news": [
            {
              "id": "https://example.com/1",
              "title": "Petrobras anuncia novos investimentos",
              "url": "https://example.com/1",
              "source": "InfoMoney",
              "publishedAt": "2026-12-08T15:30:00.000Z"
            }
          ],
          "updatedAt": "2026-12-08T18:00:00.000Z"
        }
        """;

        var parsed = AssetInsightsJson.Parse(json);

        Assert.NotNull(parsed);
        Assert.Equal("PETR4", parsed!.Ticker);
        Assert.Equal(AssetType.Stock, parsed.AssetType);
        Assert.NotNull(parsed.Stock);
        Assert.Null(parsed.Crypto);
        Assert.Equal(8.69m, parsed.Stock!.DividendYield);
        Assert.Equal(30.24m, parsed.Stock.Roe);
        Assert.Equal("Energia", parsed.Stock.Sector);
        Assert.NotNull(parsed.Stock.Analysts);
        Assert.Equal("buy", parsed.Stock.Analysts!.RecommendationKey);
        Assert.Equal(12, parsed.Stock.Analysts.AnalystCount);
        Assert.Equal(57.03m, parsed.Stock.Analysts.TargetMean);
        Assert.Equal(13, parsed.Stock.Analysts.TotalVotes);
        Assert.Single(parsed.News);
        Assert.Equal("InfoMoney", parsed.News[0].Source);
    }

    [Fact]
    public void Parse_CryptoPayload_DeserializesTokenomicsSentimentAndFearGreed()
    {
        const string json = """
        {
          "ticker": "BTC",
          "assetType": "crypto",
          "currency": "USD",
          "stock": null,
          "crypto": {
            "marketCapRank": 1,
            "marketCap": 945000000000,
            "fullyDilutedValuation": 985000000000,
            "volume24h": 34000000000,
            "volumeToMarketCap": 3.6,
            "circulatingSupply": 20122909,
            "totalSupply": 20122909,
            "maxSupply": 21000000,
            "supplyIssuedPercent": 95.82,
            "ath": 126080,
            "athChangePercent": -62.8,
            "athDate": "2025-10-06",
            "atl": 67.81,
            "atlChangePercent": 69000,
            "atlDate": "2013-07-06",
            "change7d": 2.4,
            "change30d": -11.2,
            "change1y": 18.5,
            "sentimentUpPercent": 64.39,
            "sentimentDownPercent": 35.61,
            "fearGreedValue": 24,
            "fearGreedLabel": "Medo extremo",
            "categories": ["Layer 1 (L1)", "Proof of Work"],
            "genesisDate": "2009-01-03",
            "website": "https://bitcoin.org",
            "summary": "Rede monetaria descentralizada."
          },
          "news": [],
          "updatedAt": "2026-12-08T18:00:00.000Z"
        }
        """;

        var parsed = AssetInsightsJson.Parse(json);

        Assert.NotNull(parsed);
        Assert.Equal("BTC", parsed!.Ticker);
        Assert.Equal(AssetType.Crypto, parsed.AssetType);
        Assert.Equal("USD", parsed.Currency);
        Assert.Null(parsed.Stock);
        Assert.NotNull(parsed.Crypto);
        Assert.Equal(1, parsed.Crypto!.MarketCapRank);
        Assert.Equal(95.82m, parsed.Crypto.SupplyIssuedPercent);
        Assert.Equal(64.39m, parsed.Crypto.SentimentUpPercent);
        Assert.Equal(24, parsed.Crypto.FearGreedValue);
        Assert.Equal("Medo extremo", parsed.Crypto.FearGreedLabel);
        Assert.Equal(2, parsed.Crypto.Categories.Count);
    }

    [Fact]
    public void Labels_TranslateRecommendationsAndFearGreedToPortuguese()
    {
        Assert.Equal("Compra forte", AssetInsightsLabels.RecommendationLabel("strong_buy"));
        Assert.Equal("Manter", AssetInsightsLabels.RecommendationLabel("hold"));
        Assert.Equal(1, AssetInsightsLabels.RecommendationTone("buy"));
        Assert.Equal(-1, AssetInsightsLabels.RecommendationTone("sell"));
        Assert.Equal("Medo extremo", AssetInsightsLabels.FearGreedLabelPtBr("Extreme Fear"));
        Assert.Equal("Ganância", AssetInsightsLabels.FearGreedLabelPtBr("Greed"));
    }
}

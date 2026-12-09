using System.Globalization;
using System.Text.Json;

using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Api;

/// <summary>Desserializa o payload de <c>GET /api/app/asset-insights</c>.</summary>
public static class AssetInsightsJson
{
    public static AssetInsights? Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var ticker = ReadString(root, "ticker");

        if (string.IsNullOrWhiteSpace(ticker))
        {
            return null;
        }

        var assetType = AssetTypeExtensions.FromDbValue(ReadString(root, "assetType"));
        var currency = ReadString(root, "currency") ?? "BRL";
        var updatedAt = ReadDateTimeOffset(root, "updatedAt") ?? DateTimeOffset.UtcNow;

        var stock = root.TryGetProperty("stock", out var stockEl) && stockEl.ValueKind == JsonValueKind.Object
            ? ParseStock(stockEl)
            : null;

        var crypto = root.TryGetProperty("crypto", out var cryptoEl) && cryptoEl.ValueKind == JsonValueKind.Object
            ? ParseCrypto(cryptoEl)
            : null;

        var news = ParseNews(root);

        return new AssetInsights(ticker, assetType, currency, stock, crypto, news, updatedAt);
    }

    private static StockFundamentals ParseStock(JsonElement el)
    {
        AnalystConsensus? analysts = null;

        if (el.TryGetProperty("analysts", out var a) && a.ValueKind == JsonValueKind.Object)
        {
            analysts = new AnalystConsensus(
                ReadString(a, "recommendationKey"),
                ReadDecimal(a, "recommendationMean"),
                ReadInt(a, "analystCount"),
                ReadDecimal(a, "targetLow"),
                ReadDecimal(a, "targetMean"),
                ReadDecimal(a, "targetHigh"),
                ReadDecimal(a, "upsidePercent"),
                ReadInt(a, "strongBuy") ?? 0,
                ReadInt(a, "buy") ?? 0,
                ReadInt(a, "hold") ?? 0,
                ReadInt(a, "sell") ?? 0,
                ReadInt(a, "strongSell") ?? 0);
        }

        return new StockFundamentals(
            ReadDecimal(el, "marketCap"),
            ReadDecimal(el, "dividendYield"),
            ReadDecimal(el, "payoutRatio"),
            ReadDecimal(el, "peRatio"),
            ReadDecimal(el, "priceToBook"),
            ReadDecimal(el, "evToEbitda"),
            ReadDecimal(el, "roe"),
            ReadDecimal(el, "profitMargin"),
            ReadDecimal(el, "revenueGrowth"),
            ReadDecimal(el, "debtToEquity"),
            ReadDecimal(el, "eps"),
            ReadDecimal(el, "beta"),
            ReadDecimal(el, "fiftyTwoWeekLow"),
            ReadDecimal(el, "fiftyTwoWeekHigh"),
            ReadDecimal(el, "dayLow"),
            ReadDecimal(el, "dayHigh"),
            ReadDecimal(el, "volume"),
            ReadString(el, "sector"),
            ReadString(el, "industry"),
            ReadInt(el, "employees"),
            ReadString(el, "website"),
            ReadString(el, "summary"),
            analysts);
    }

    private static CryptoInsights ParseCrypto(JsonElement el)
    {
        var categories = new List<string>();

        if (el.TryGetProperty("categories", out var cats) && cats.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in cats.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    var text = item.GetString()?.Trim();
                    if (!string.IsNullOrEmpty(text))
                    {
                        categories.Add(text);
                    }
                }
            }
        }

        return new CryptoInsights(
            ReadInt(el, "marketCapRank"),
            ReadDecimal(el, "marketCap"),
            ReadDecimal(el, "fullyDilutedValuation"),
            ReadDecimal(el, "volume24h"),
            ReadDecimal(el, "volumeToMarketCap"),
            ReadDecimal(el, "circulatingSupply"),
            ReadDecimal(el, "totalSupply"),
            ReadDecimal(el, "maxSupply"),
            ReadDecimal(el, "supplyIssuedPercent"),
            ReadDecimal(el, "ath"),
            ReadDecimal(el, "athChangePercent"),
            ReadString(el, "athDate"),
            ReadDecimal(el, "atl"),
            ReadDecimal(el, "atlChangePercent"),
            ReadString(el, "atlDate"),
            ReadDecimal(el, "change7d"),
            ReadDecimal(el, "change30d"),
            ReadDecimal(el, "change1y"),
            ReadDecimal(el, "sentimentUpPercent"),
            ReadDecimal(el, "sentimentDownPercent"),
            ReadInt(el, "fearGreedValue"),
            ReadString(el, "fearGreedLabel"),
            categories,
            ReadString(el, "genesisDate"),
            ReadString(el, "website"),
            ReadString(el, "summary"));
    }

    private static IReadOnlyList<AssetNewsItem> ParseNews(JsonElement root)
    {
        if (!root.TryGetProperty("news", out var newsEl) || newsEl.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<AssetNewsItem>();
        }

        var items = new List<AssetNewsItem>();

        foreach (var item in newsEl.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var title = ReadString(item, "title");
            var url = ReadString(item, "url");

            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(url))
            {
                continue;
            }

            items.Add(new AssetNewsItem(
                ReadString(item, "id") ?? url,
                title,
                url,
                ReadString(item, "source") ?? "Notícia",
                ReadDateTimeOffset(item, "publishedAt")));
        }

        return items;
    }

    private static string? ReadString(JsonElement el, string name) =>
        el.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString()
            : null;

    private static decimal? ReadDecimal(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.Number)
        {
            return null;
        }

        return prop.TryGetDecimal(out var dec) ? dec : (decimal)prop.GetDouble();
    }

    private static int? ReadInt(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.Number)
        {
            return null;
        }

        return prop.TryGetInt32(out var val) ? val : (int)Math.Round(prop.GetDouble());
    }

    private static DateTimeOffset? ReadDateTimeOffset(JsonElement el, string name)
    {
        var raw = ReadString(el, name);

        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return DateTimeOffset.TryParse(
            raw,
            CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind,
            out var parsed)
            ? parsed
            : null;
    }
}

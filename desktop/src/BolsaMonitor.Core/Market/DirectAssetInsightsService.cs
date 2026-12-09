using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Models;
using BolsaMonitor.Core.News;

namespace BolsaMonitor.Core.Market;

/// <summary>
/// Modo direto (sem ApiBaseUrl): consulta notícias do ativo diretamente via RSS
/// do Google News. Mantém o modo direto funcional sem exigir chaves extras.
/// </summary>
public sealed class DirectAssetInsightsService : IAssetInsightsService
{
    private const string UserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";

    private readonly HttpClient _http;

    public DirectAssetInsightsService(HttpClient http)
    {
        _http = http;
    }

    public async Task<AssetInsights?> GetAsync(
        AssetRef asset,
        DisplayCurrency currency,
        decimal? currentPrice,
        string? assetName,
        CancellationToken cancellationToken = default)
    {
        var news = await FetchAssetNewsAsync(asset, assetName, cancellationToken).ConfigureAwait(false);

        return new AssetInsights(
            asset.Ticker.Trim().ToUpperInvariant(),
            asset.AssetType,
            currency.ToCode(),
            null,
            null,
            news,
            DateTimeOffset.UtcNow);
    }

    private async Task<IReadOnlyList<AssetNewsItem>> FetchAssetNewsAsync(
        AssetRef asset,
        string? assetName,
        CancellationToken cancellationToken)
    {
        var ticker = asset.Ticker.Trim().ToUpperInvariant();
        var query = asset.AssetType == AssetType.Crypto
            ? $"\"{assetName ?? ticker}\" OR \"{ticker}\" (cripto OR criptomoeda)"
            : $"\"{ticker}\" OR \"{assetName ?? ticker}\" (ações OR bolsa OR B3 OR dividendos)";

        var url = $"https://news.google.com/rss/search?q={Uri.EscapeDataString(query)}&hl=pt-BR&gl=BR&ceid=BR:pt-419";

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.TryAddWithoutValidation("User-Agent", UserAgent);
            using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                return Array.Empty<AssetNewsItem>();
            }

            var xml = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var parsed = RssParser.Parse(xml, "Google News", NewsScope.Economia);

            return parsed
                .OrderByDescending(item => item.PublishedAt ?? DateTimeOffset.MinValue)
                .Take(6)
                .Select(item =>
                {
                    var suffix = $" - {item.Source}";
                    var title = item.Title.EndsWith(suffix, StringComparison.Ordinal)
                        ? item.Title[..^suffix.Length].Trim()
                        : item.Title;

                    return new AssetNewsItem(item.Url, title, item.Url, item.Source, item.PublishedAt);
                })
                .ToList();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return Array.Empty<AssetNewsItem>();
        }
    }
}

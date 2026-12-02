using System.Globalization;
using System.Text.Json;

using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Market;

/// <summary>
/// Proventos de um papel da B3 pelo Yahoo Finance — usado no **modo direto**.
///
/// O endpoint `chart` com `events=div` devolve a série de dividendos junto do
/// histórico; é o único que ainda responde sem crumb/cookie. Mesma URL e mesmos
/// hosts de `getYahooDividends` em `web/lib/market/yahoo.ts`.
///
/// Dois anos de janela bastam: serviram para somar 12 meses de proventos e
/// inferir a cadência (mensal, trimestral, semestral ou anual).
/// </summary>
public sealed class YahooDividendClient
{
    private static readonly string[] Hosts =
    {
        "https://query2.finance.yahoo.com",
        "https://query1.finance.yahoo.com"
    };

    /// <summary>Com User-Agent de browser o CDN libera; com UA genérico vem 429.</summary>
    private const string BrowserUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";

    /// <summary>Sufixo do Yahoo para papéis negociados na B3.</summary>
    private const string B3Suffix = ".SA";

    private readonly HttpClient _httpClient;

    public YahooDividendClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
        _httpClient.Timeout = TimeSpan.FromSeconds(20);
    }

    /// <summary>
    /// Pagamentos conhecidos, do mais recente para o mais antigo.
    /// Lança <see cref="MarketDataException"/> quando nenhum host responde.
    /// </summary>
    public async Task<IReadOnlyList<DividendPayment>> GetDividendsAsync(
        string ticker,
        CancellationToken cancellationToken = default)
    {
        var symbol = ToYahooSymbol(ticker);
        JsonDocument? document = null;
        Exception? lastError = null;

        foreach (var host in Hosts)
        {
            try
            {
                document = await GetChartAsync(host, symbol, cancellationToken).ConfigureAwait(false);

                break;
            }
            catch (Exception exception) when (
                exception is HttpRequestException or TaskCanceledException or MarketDataException)
            {
                // Host limitado por rate limit (ou símbolo ausente): tenta o próximo.
                lastError = exception;

                if (exception is MarketDataException market && market.Message.Contains("não encontrado"))
                {
                    throw;
                }
            }
        }

        if (document is null)
        {
            throw new MarketDataException("Não foi possível consultar proventos.", lastError);
        }

        using (document)
        {
            return ReadDividends(document.RootElement);
        }
    }

    private async Task<JsonDocument> GetChartAsync(
        string host,
        string symbol,
        CancellationToken cancellationToken)
    {
        var url = $"{host}/v8/finance/chart/{Uri.EscapeDataString(symbol)}" +
                  "?range=2y&interval=1mo&events=div";

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("accept", "application/json");
        request.Headers.TryAddWithoutValidation("user-agent", BrowserUserAgent);

        using var response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Yahoo respondeu HTTP {(int)response.StatusCode}.");
        }

        await using var stream = await response.Content
            .ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);

        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// `chart.result[0].events.dividends` é um mapa `epoch -> { amount, date }`.
    /// Entradas sem data ou com valor zero são descartadas: bonificação vazia não
    /// é provento.
    /// </summary>
    private static IReadOnlyList<DividendPayment> ReadDividends(JsonElement root)
    {
        if (!root.TryGetProperty("chart", out var chart) ||
            !chart.TryGetProperty("result", out var results) ||
            results.ValueKind != JsonValueKind.Array ||
            results.GetArrayLength() == 0)
        {
            return Array.Empty<DividendPayment>();
        }

        var result = results[0];

        if (!result.TryGetProperty("events", out var events) ||
            !events.TryGetProperty("dividends", out var dividends) ||
            dividends.ValueKind != JsonValueKind.Object)
        {
            return Array.Empty<DividendPayment>();
        }

        var payments = new List<DividendPayment>();

        foreach (var entry in dividends.EnumerateObject())
        {
            var item = entry.Value;

            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var amount = ReadDecimal(item, "amount");
            var seconds = ReadLong(item, "date");

            if (amount is null or <= 0m || seconds is null)
            {
                continue;
            }

            try
            {
                var date = DateOnly.FromDateTime(
                    DateTimeOffset.FromUnixTimeSeconds(seconds.Value).UtcDateTime);

                payments.Add(new DividendPayment(date, amount.Value));
            }
            catch (ArgumentOutOfRangeException)
            {
                // Timestamp absurdo da fonte: ignora em vez de derrubar a ficha.
            }
        }

        return payments
            .OrderByDescending(payment => payment.Date)
            .ToList();
    }

    private static string ToYahooSymbol(string ticker)
    {
        var symbol = ticker.Trim().ToUpperInvariant();

        return symbol.EndsWith(B3Suffix, StringComparison.Ordinal) ? symbol : symbol + B3Suffix;
    }

    private static decimal? ReadDecimal(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetDecimal(out var parsed) => parsed,
            JsonValueKind.String when decimal.TryParse(
                value.GetString(),
                NumberStyles.Any,
                CultureInfo.InvariantCulture,
                out var parsed) => parsed,
            _ => null
        };
    }

    private static long? ReadLong(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) &&
        value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt64(out var parsed)
            ? parsed
            : null;
}

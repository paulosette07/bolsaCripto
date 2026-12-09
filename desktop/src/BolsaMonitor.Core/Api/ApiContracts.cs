using System.Text.Json.Serialization;

namespace BolsaMonitor.Core.Api;

/// <summary>
/// Espelho dos payloads de `/api/app/*` do servidor web.
///
/// São DTOs "burros" de propósito: só descrevem o JSON. A conversão para os
/// modelos de domínio (e as decisões de descarte) ficam em <see cref="ApiJson"/>,
/// que é pura e testável sem rede.
/// </summary>
internal sealed record QuotesPayload(
    List<QuotePayload>? Quotes,
    string? Currency,
    string? Error);

internal sealed record QuotePayload(
    string? Ticker,
    string? AssetType,
    string? CryptoId,
    string? Name,
    decimal? Price,
    decimal? ChangePercent,
    decimal? ChangeValue,
    decimal? PreviousClose,
    string? Currency,
    string? LogoUrl,
    string? UpdatedAt);

internal sealed record HistoryPayload(
    string? Ticker,
    string? AssetType,
    string? CryptoId,
    string? Currency,
    List<HistoryPointPayload>? Points,
    string? Error);

internal sealed record HistoryPointPayload(long? Timestamp, decimal? Price);

internal sealed record SearchPayload(List<SearchItemPayload>? Results, string? Error);

internal sealed record SearchItemPayload(
    string? Ticker,
    string? AssetType,
    string? CryptoId,
    string? Name,
    string? LogoUrl);

internal sealed record MacroPayload(
    List<MacroQuotePayload>? Quotes,
    List<MacroRatePayload>? Rates);

internal sealed record MacroQuotePayload(
    string? Id,
    string? Label,
    string? Subtitle,
    decimal? Value,
    string? Unit,
    decimal? ChangePercent,
    decimal? ChangeValue,
    decimal? DayLow,
    decimal? DayHigh,
    decimal? UsdPerOunce,
    string? UpdatedAt);

internal sealed record MacroRatePayload(
    string? Id,
    string? Label,
    decimal? Value,
    string? ReferenceDate,
    string? Note);

internal sealed record NewsPayload(List<NewsItemPayload>? Items, string? Error);

internal sealed record NewsItemPayload(
    string? Title,
    string? Url,
    string? Source,
    string? PublishedAt,
    string? Scope,
    string? Summary);

internal sealed record DividendPayload(
    string? Ticker,
    decimal? TrailingTwelveMonths,
    decimal? DividendYield,
    int? PaymentsLastYear,
    string? Frequency,
    decimal? AveragePayment,
    DividendPaymentPayload? LastPayment,
    string? EstimatedNextPayment,
    List<DividendPaymentPayload>? History,
    bool? HasDividends,
    string? Error);

internal sealed record DividendPaymentPayload(string? Date, decimal? Amount);

internal sealed record AlertCheckPayload(
    bool? Ok,
    int? AlertsChecked,
    int? ConditionsMet,
    int? EmailsSent,
    int? EmailsFailed,
    // Disparos entregues aos clientes quando o servidor não envia e-mail.
    int? NotificationsQueued,
    int? AlertsWithoutQuote,
    // Quais alertas dispararam — é daqui que sai a notificação do Windows.
    List<AlertTriggerPayload>? Triggered,
    List<string>? Errors,
    string? Error);

internal sealed record AlertTriggerPayload(
    string? Ticker,
    string? AssetType,
    string? AssetName,
    string? Condition,
    decimal? TargetPrice,
    decimal? CurrentPrice,
    string? Currency,
    string? TriggeredAt);

internal sealed record SessionPayload(
    string? AccessToken,
    string? RefreshToken,
    long? ExpiresAt,
    SessionUserPayload? User,
    string? Error,
    bool? EmailNotConfirmed);

internal sealed record SessionUserPayload(string? Id, string? Email, string? FullName);

internal sealed record PortfolioListPayload(
    List<PortfolioItemPayload>? Positions,
    PortfolioItemPayload? Position,
    string? Error);

internal sealed record PortfolioItemPayload(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("user_id")] string? UserId,
    [property: JsonPropertyName("ticker")] string? Ticker,
    [property: JsonPropertyName("asset_type")] string? AssetType,
    [property: JsonPropertyName("crypto_id")] string? CryptoId,
    [property: JsonPropertyName("quantity")] decimal? Quantity,
    [property: JsonPropertyName("avg_price")] decimal? AvgPrice,
    [property: JsonPropertyName("notes")] string? Notes,
    [property: JsonPropertyName("created_at")] string? CreatedAt,
    [property: JsonPropertyName("updated_at")] string? UpdatedAt);

internal sealed record FavoritesListPayload(
    List<FavoriteItemPayload>? Favorites,
    bool? Favorited,
    string? Error);

internal sealed record FavoriteItemPayload(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("user_id")] string? UserId,
    [property: JsonPropertyName("ticker")] string? Ticker,
    [property: JsonPropertyName("asset_type")] string? AssetType,
    [property: JsonPropertyName("crypto_id")] string? CryptoId,
    [property: JsonPropertyName("created_at")] string? CreatedAt);

internal sealed record AlertsListPayload(
    List<AlertItemPayload>? Alerts,
    AlertItemPayload? Alert,
    string? Error);

internal sealed record AlertItemPayload(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("user_id")] string? UserId,
    [property: JsonPropertyName("ticker")] string? Ticker,
    [property: JsonPropertyName("asset_type")] string? AssetType,
    [property: JsonPropertyName("crypto_id")] string? CryptoId,
    [property: JsonPropertyName("condition")] string? Condition,
    [property: JsonPropertyName("target_price")] decimal? TargetPrice,
    [property: JsonPropertyName("target_currency")] string? TargetCurrency,
    [property: JsonPropertyName("is_active")] bool? IsActive,
    [property: JsonPropertyName("is_triggered")] bool? IsTriggered,
    [property: JsonPropertyName("cooldown_minutes")] int? CooldownMinutes,
    [property: JsonPropertyName("last_notified_at")] string? LastNotifiedAt,
    [property: JsonPropertyName("last_checked_price")] decimal? LastCheckedPrice,
    [property: JsonPropertyName("created_at")] string? CreatedAt,
    [property: JsonPropertyName("updated_at")] string? UpdatedAt);

internal sealed record AlertEventsListPayload(
    List<AlertEventItemPayload>? Events,
    string? Error);

internal sealed record AlertEventItemPayload(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("alert_id")] string? AlertId,
    [property: JsonPropertyName("user_id")] string? UserId,
    [property: JsonPropertyName("ticker")] string? Ticker,
    [property: JsonPropertyName("asset_type")] string? AssetType,
    [property: JsonPropertyName("condition")] string? Condition,
    [property: JsonPropertyName("target_price")] decimal? TargetPrice,
    [property: JsonPropertyName("target_currency")] string? TargetCurrency,
    [property: JsonPropertyName("price_at_trigger")] decimal? PriceAtTrigger,
    [property: JsonPropertyName("sent_via")] string? SentVia,
    [property: JsonPropertyName("provider")] string? Provider,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("error_message")] string? ErrorMessage,
    [property: JsonPropertyName("created_at")] string? CreatedAt);

internal sealed record FxPayload(
    decimal? Rate,
    decimal? ChangePercent,
    string? ReferenceDate,
    string? Source,
    [property: JsonPropertyName("fetchedAt")] string? FetchedAt);

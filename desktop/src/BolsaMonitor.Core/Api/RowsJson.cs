using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Api;

/// <summary>
/// Contrato das rotas de dados do usuário (`/api/app/portfolio`, `/favorites`,
/// `/alerts`): o JSON do servidor vira as linhas que as ViewModels já conhecem.
///
/// As chaves continuam as colunas do banco (`asset_type`, `avg_price`…), de
/// propósito: é o formato que o servidor devolve e o que os testes conferem.
/// Qualquer renomeação sem mudar os dois lados quebra aqui, não na tela.
///
/// Entrada inconsistente é descartada em vez de virar linha zerada — mesma
/// regra dos demais parsers do app.
/// </summary>
public static class RowsJson
{
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /* ---------------------------------------------------------------- carteira */

    public static IReadOnlyList<PortfolioRow> ParsePositions(string json)
    {
        var payload = Deserialize<PortfolioListPayload>(json);

        return (payload.Positions ?? [])
            .Select(ToPortfolioRow)
            .Where(row => row is not null)
            .Select(row => row!)
            .ToList();
    }

    public static PortfolioRow ParseSavedPosition(string json)
    {
        var payload = Deserialize<PortfolioListPayload>(json);

        return ToPortfolioRow(payload.Position)
            ?? throw new MarketDataException(payload.Error ?? "O servidor não confirmou a posição.");
    }

    public static string BuildPositionBody(
        string ticker,
        AssetType assetType,
        string? cryptoId,
        decimal quantity,
        decimal? avgPrice,
        string? notes) =>
        JsonSerializer.Serialize(
            new
            {
                ticker = ticker.Trim().ToUpperInvariant(),
                assetType = assetType.ToDbValue(),
                cryptoId,
                quantity,
                avgPrice,
                notes
            },
            WriteOptions);

    public static string BuildPositionUpdateBody(decimal quantity, decimal? avgPrice) =>
        JsonSerializer.Serialize(new { quantity, avgPrice }, WriteOptions);

    /* ---------------------------------------------------------------- favoritos */

    public static IReadOnlyList<FavoriteRow> ParseFavorites(string json)
    {
        var payload = Deserialize<FavoritesListPayload>(json);

        return (payload.Favorites ?? [])
            .Select(ToFavoriteRow)
            .Where(row => row is not null)
            .Select(row => row!)
            .ToList();
    }

    public static bool ParseFavorited(string json)
    {
        var payload = Deserialize<FavoritesListPayload>(json);

        return payload.Favorited
            ?? throw new MarketDataException(payload.Error ?? "O servidor não confirmou o favorito.");
    }

    public static string BuildFavoriteToggleBody(AssetRef asset) =>
        JsonSerializer.Serialize(
            new
            {
                ticker = asset.Ticker.Trim().ToUpperInvariant(),
                assetType = asset.AssetType.ToDbValue(),
                cryptoId = asset.CryptoId
            },
            WriteOptions);

    /* ------------------------------------------------------------------ alertas */

    public static IReadOnlyList<PriceAlertRow> ParseAlerts(string json)
    {
        var payload = Deserialize<AlertsListPayload>(json);

        return (payload.Alerts ?? [])
            .Select(ToAlertRow)
            .Where(row => row is not null)
            .Select(row => row!)
            .ToList();
    }

    public static PriceAlertRow ParseSavedAlert(string json)
    {
        var payload = Deserialize<AlertsListPayload>(json);

        return ToAlertRow(payload.Alert)
            ?? throw new MarketDataException(payload.Error ?? "O servidor não confirmou o alerta.");
    }

    public static string BuildAlertBody(NewAlert alert) =>
        JsonSerializer.Serialize(
            new
            {
                ticker = alert.Ticker.Trim().ToUpperInvariant(),
                assetType = alert.AssetType.ToDbValue(),
                cryptoId = alert.CryptoId,
                condition = alert.Condition,
                targetPrice = alert.TargetPrice,
                targetCurrency = alert.TargetCurrency.ToCode(),
                cooldownMinutes = alert.CooldownMinutes
            },
            WriteOptions);

    public static string BuildActiveBody(bool isActive) =>
        JsonSerializer.Serialize(new { isActive }, WriteOptions);

    public static IReadOnlyList<AlertEventRow> ParseAlertEvents(string json)
    {
        var payload = Deserialize<AlertEventsListPayload>(json);

        return (payload.Events ?? [])
            .Select(ToAlertEventRow)
            .Where(row => row is not null)
            .Select(row => row!)
            .ToList();
    }

    /* ------------------------------------------------------------------ mapping */

    private static PortfolioRow? ToPortfolioRow(PortfolioItemPayload? item)
    {
        var ticker = item?.Ticker?.Trim().ToUpperInvariant();

        if (string.IsNullOrEmpty(ticker) || item?.Quantity is not { } quantity)
        {
            return null;
        }

        return new PortfolioRow
        {
            Id = ParseGuid(item.Id),
            UserId = ParseGuid(item.UserId),
            Ticker = ticker,
            AssetType = AssetTypeExtensions.FromDbValue(item.AssetType).ToDbValue(),
            CryptoId = NullIfBlank(item.CryptoId),
            Quantity = quantity,
            AvgPrice = item.AvgPrice,
            Notes = NullIfBlank(item.Notes),
            CreatedAt = ParseTimestamp(item.CreatedAt) ?? DateTimeOffset.UtcNow,
            UpdatedAt = ParseTimestamp(item.UpdatedAt) ?? DateTimeOffset.UtcNow
        };
    }

    private static FavoriteRow? ToFavoriteRow(FavoriteItemPayload? item)
    {
        var ticker = item?.Ticker?.Trim().ToUpperInvariant();

        if (string.IsNullOrEmpty(ticker))
        {
            return null;
        }

        return new FavoriteRow
        {
            Id = ParseGuid(item!.Id),
            UserId = ParseGuid(item.UserId),
            Ticker = ticker,
            AssetType = AssetTypeExtensions.FromDbValue(item.AssetType).ToDbValue(),
            CryptoId = NullIfBlank(item.CryptoId),
            CreatedAt = ParseTimestamp(item.CreatedAt) ?? DateTimeOffset.UtcNow
        };
    }

    private static PriceAlertRow? ToAlertRow(AlertItemPayload? item)
    {
        var ticker = item?.Ticker?.Trim().ToUpperInvariant();

        if (string.IsNullOrEmpty(ticker) || item?.TargetPrice is not { } targetPrice)
        {
            return null;
        }

        return new PriceAlertRow
        {
            Id = ParseGuid(item.Id),
            UserId = ParseGuid(item.UserId),
            Ticker = ticker,
            AssetType = AssetTypeExtensions.FromDbValue(item.AssetType).ToDbValue(),
            CryptoId = NullIfBlank(item.CryptoId),
            Condition = string.IsNullOrWhiteSpace(item.Condition) ? "above" : item.Condition!,
            TargetPrice = targetPrice,
            TargetCurrency = NormalizeCurrency(item.TargetCurrency, item.AssetType),
            IsActive = item.IsActive ?? true,
            IsTriggered = item.IsTriggered ?? false,
            CooldownMinutes = item.CooldownMinutes ?? 60,
            LastNotifiedAt = ParseTimestamp(item.LastNotifiedAt),
            LastCheckedPrice = item.LastCheckedPrice,
            CreatedAt = ParseTimestamp(item.CreatedAt) ?? DateTimeOffset.UtcNow,
            UpdatedAt = ParseTimestamp(item.UpdatedAt) ?? DateTimeOffset.UtcNow
        };
    }

    private static AlertEventRow? ToAlertEventRow(AlertEventItemPayload? item)
    {
        var ticker = item?.Ticker?.Trim().ToUpperInvariant();

        if (string.IsNullOrEmpty(ticker) || item?.PriceAtTrigger is not { } price)
        {
            return null;
        }

        return new AlertEventRow
        {
            Id = ParseGuid(item.Id),
            AlertId = ParseNullableGuid(item.AlertId),
            UserId = ParseGuid(item.UserId),
            Ticker = ticker,
            AssetType = AssetTypeExtensions.FromDbValue(item.AssetType).ToDbValue(),
            Condition = string.IsNullOrWhiteSpace(item.Condition) ? "above" : item.Condition!,
            TargetPrice = item.TargetPrice ?? 0m,
            TargetCurrency = NormalizeCurrency(item.TargetCurrency, item.AssetType),
            PriceAtTrigger = price,
            SentVia = string.IsNullOrWhiteSpace(item.SentVia) ? "cron" : item.SentVia!,
            Provider = NullIfBlank(item.Provider),
            Status = string.IsNullOrWhiteSpace(item.Status) ? "sent" : item.Status!,
            ErrorMessage = NullIfBlank(item.ErrorMessage),
            CreatedAt = ParseTimestamp(item.CreatedAt) ?? DateTimeOffset.UtcNow
        };
    }

    private static T Deserialize<T>(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, ReadOptions)
                ?? throw new MarketDataException("O servidor devolveu uma resposta vazia.");
        }
        catch (JsonException exception)
        {
            throw new MarketDataException("O servidor devolveu um formato inesperado.", exception);
        }
    }

    private static Guid ParseGuid(string? value) =>
        Guid.TryParse(value, out var parsed) ? parsed : Guid.Empty;

    private static Guid? ParseNullableGuid(string? value) =>
        Guid.TryParse(value, out var parsed) ? parsed : null;

    private static DateTimeOffset? ParseTimestamp(string? value) =>
        DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
            out var parsed)
            ? parsed
            : null;

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// Moeda do alvo com a mesma regra do servidor: só cripto pode estar em
    /// dólar; qualquer outra coisa cai em reais. Bancos anteriores à migração
    /// 0003 não mandam o campo — `null` vira `BRL`, exatamente como era antes.
    /// </summary>
    private static string NormalizeCurrency(string? value, string? assetType) =>
        AssetTypeExtensions.FromDbValue(assetType) == AssetType.Crypto &&
        string.Equals(value, "USD", StringComparison.OrdinalIgnoreCase)
            ? "USD"
            : "BRL";
}

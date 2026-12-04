using BolsaMonitor.Core.Api;
using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Models;

using Xunit;

namespace BolsaMonitor.Core.Tests;

/// <summary>
/// Trava o contrato de `/api/app/portfolio`, `/favorites` e `/alerts`.
///
/// As chaves são as colunas do banco (`asset_type`, `avg_price`,
/// `target_price`…): é o que o servidor devolve e o que estas rotas passaram a
/// intermediar quando a chave do Supabase saiu do instalador.
/// </summary>
public sealed class RowsJsonTests
{
    [Fact]
    public void ParsePositions_le_linhas_em_snake_case_com_numerico_em_string()
    {
        const string json = """
            {
              "positions": [
                {
                  "id": "aaaaaaaa-1111-1111-1111-111111111111",
                  "user_id": "bbbbbbbb-2222-2222-2222-222222222222",
                  "ticker": "petr4",
                  "asset_type": "stock",
                  "crypto_id": null,
                  "quantity": "100.00000000",
                  "avg_price": "32.50000000",
                  "notes": "  compra antiga  ",
                  "created_at": "2026-11-01T10:00:00+00:00",
                  "updated_at": "2026-11-02T10:00:00+00:00"
                }
              ]
            }
            """;

        var row = Assert.Single(RowsJson.ParsePositions(json));

        Assert.Equal("PETR4", row.Ticker);
        Assert.Equal("stock", row.AssetType);
        Assert.Equal(100m, row.Quantity);
        Assert.Equal(32.5m, row.AvgPrice);
        Assert.Equal("compra antiga", row.Notes);
        Assert.Equal(Guid.Parse("aaaaaaaa-1111-1111-1111-111111111111"), row.Id);
        Assert.Equal(DateTimeOffset.Parse("2026-11-01T10:00:00Z"), row.CreatedAt);
    }

    [Fact]
    public void ParsePositions_descarta_linha_sem_ticker_ou_sem_quantidade()
    {
        const string json = """
            { "positions": [ { "ticker": "", "quantity": 1 }, { "ticker": "VALE3" }, { "ticker": "ITUB4", "quantity": 5 } ] }
            """;

        var row = Assert.Single(RowsJson.ParsePositions(json));

        Assert.Equal("ITUB4", row.Ticker);
    }

    [Fact]
    public void ParseSavedPosition_falha_quando_o_servidor_nao_confirma()
    {
        var exception = Assert.Throws<MarketDataException>(
            () => RowsJson.ParseSavedPosition("""{ "error": "O banco não confirmou a posição." }"""));

        Assert.Equal("O banco não confirmou a posição.", exception.Message);
    }

    [Fact]
    public void ParseFavorites_e_parseFavorited_le_o_resultado_do_toggle()
    {
        const string list = """
            { "favorites": [ { "id": "aaaaaaaa-1111-1111-1111-111111111111", "ticker": "btc", "asset_type": "crypto", "crypto_id": "bitcoin", "created_at": "2026-11-01T10:00:00Z" } ] }
            """;

        var favorite = Assert.Single(RowsJson.ParseFavorites(list));

        Assert.Equal("BTC", favorite.Ticker);
        Assert.Equal("bitcoin", favorite.CryptoId);
        Assert.Equal(AssetType.Crypto, favorite.ToAssetRef().AssetType);

        Assert.True(RowsJson.ParseFavorited("""{ "favorited": true }"""));
        Assert.False(RowsJson.ParseFavorited("""{ "favorited": false }"""));
    }

    [Fact]
    public void ParseAlerts_le_condicao_preco_alvo_e_estado()
    {
        const string json = """
            {
              "alerts": [
                {
                  "id": "cccccccc-3333-3333-3333-333333333333",
                  "ticker": "VALE3",
                  "asset_type": "stock",
                  "condition": "below",
                  "target_price": "58.40000000",
                  "is_active": false,
                  "cooldown_minutes": 90,
                  "last_notified_at": "2026-11-20T12:00:00Z",
                  "last_checked_price": "59.10000000",
                  "created_at": "2026-11-19T09:00:00Z",
                  "updated_at": "2026-11-20T12:00:00Z"
                }
              ]
            }
            """;

        var alert = Assert.Single(RowsJson.ParseAlerts(json));

        Assert.Equal("VALE3", alert.Ticker);
        Assert.Equal("below", alert.Condition);
        Assert.Equal(58.4m, alert.TargetPrice);
        Assert.False(alert.IsActive);
        Assert.Equal(90, alert.CooldownMinutes);
        Assert.Equal(59.1m, alert.LastCheckedPrice);
        Assert.Equal(DateTimeOffset.Parse("2026-11-20T12:00:00Z"), alert.LastNotifiedAt);
    }

    [Fact]
    public void ParseAlertEvents_le_o_historico()
    {
        const string json = """
            {
              "events": [
                {
                  "id": "dddddddd-4444-4444-4444-444444444444",
                  "alert_id": null,
                  "ticker": "BTC",
                  "asset_type": "crypto",
                  "condition": "above",
                  "target_price": "350000",
                  "price_at_trigger": "351200.50",
                  "sent_via": "cron",
                  "status": "sent",
                  "created_at": "2026-11-21T08:00:00Z"
                }
              ]
            }
            """;

        var alertEvent = Assert.Single(RowsJson.ParseAlertEvents(json));

        Assert.Equal("BTC", alertEvent.Ticker);
        Assert.Equal(351200.50m, alertEvent.PriceAtTrigger);
        Assert.Equal("cron", alertEvent.SentVia);
        Assert.Equal("sent", alertEvent.Status);
        Assert.Null(alertEvent.AlertId);
    }

    [Fact]
    public void BuildPositionBody_normaliza_ticker_e_omite_campos_nulos()
    {
        var body = RowsJson.BuildPositionBody("vale3", AssetType.Stock, null, 10m, null, null);

        Assert.Contains("\"ticker\":\"VALE3\"", body);
        Assert.Contains("\"assetType\":\"stock\"", body);
        Assert.Contains("\"quantity\":10", body);
        Assert.DoesNotContain("avgPrice", body);
    }

    [Fact]
    public void BuildAlertBody_e_BuildFavoriteToggleBody_montam_o_pedido()
    {
        var alert = RowsJson.BuildAlertBody(new NewAlert(
            "btc",
            AssetType.Crypto,
            "bitcoin",
            "above",
            350000m,
            DisplayCurrency.Usd,
            60));

        Assert.Contains("\"assetType\":\"crypto\"", alert);
        Assert.Contains("\"cryptoId\":\"bitcoin\"", alert);
        Assert.Contains("\"condition\":\"above\"", alert);
        Assert.Contains("\"targetPrice\":350000", alert);
        Assert.Contains("\"targetCurrency\":\"USD\"", alert);
        Assert.Contains("\"cooldownMinutes\":60", alert);

        var toggle = RowsJson.BuildFavoriteToggleBody(new AssetRef("petr4", AssetType.Stock, null));

        Assert.Contains("\"ticker\":\"PETR4\"", toggle);

        Assert.Equal("""{"isActive":false}""", RowsJson.BuildActiveBody(false));
    }
}

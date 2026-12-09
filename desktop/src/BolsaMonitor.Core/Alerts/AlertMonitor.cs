using BolsaMonitor.Core.Data;
using BolsaMonitor.Core.Email;
using BolsaMonitor.Core.Formatting;
using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Alerts;

/// <summary>Resumo de uma rodada de verificação.</summary>
public sealed record AlertRunSummary(
    int Checked,
    int Triggered,
    int Sent,
    int Failed,
    string? LastError = null,
    /// <summary>
    /// Disparos com direito a aviso na tela. Vem preenchido tanto do motor local
    /// quanto do servidor (`ApiAlertRunner`), e é daqui que sai a notificação do
    /// Windows.
    /// </summary>
    IReadOnlyList<AlertNotification>? Notifications = null);

/// <summary>
/// Verifica os alertas ativos do usuário logado e envia e-mail quando a
/// condição é atingida.
///
/// O fluxo é o mesmo do servidor: cotar em lote → checar condição → reservar o
/// alerta com UPDATE condicional → enviar → registrar `alert_events`. Se o
/// envio falhar, o claim é desfeito para a próxima rodada tentar de novo.
/// </summary>
public sealed class AlertMonitor : IAlertRunner
{
    private readonly IAlertRepository _alerts;
    private readonly IMarketService _market;
    private readonly IUsdRateService _rates;
    private readonly EmailDispatcher _email;
    private readonly ISessionService _session;
    private readonly IAlertNotifier _notifier;

    public AlertMonitor(
        IAlertRepository alerts,
        IMarketService market,
        IUsdRateService rates,
        EmailDispatcher email,
        ISessionService session,
        IAlertNotifier notifier)
    {
        _alerts = alerts;
        _market = market;
        _rates = rates;
        _email = email;
        _session = session;
        _notifier = notifier;
    }

    public async Task<AlertRunSummary> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        var recipient = _session.Email;

        if (string.IsNullOrWhiteSpace(recipient))
        {
            return new AlertRunSummary(0, 0, 0, 0, "Nenhuma sessão ativa.");
        }

        var activeAlerts = await _alerts.ListActiveAsync(cancellationToken).ConfigureAwait(false);

        if (activeAlerts.Count == 0)
        {
            return new AlertRunSummary(0, 0, 0, 0);
        }

        // Duas contas (ou dois alertas da mesma conta) podem pedir o mesmo
        // ativo. O mapa de cotações é indexado por `Stock:PETR4`, então repetir
        // o ref estourava `ToDictionary` na primeira cotação duplicada. A
        // deduplicação é aqui porque é aqui que os alertas viram pedido.
        var assets = activeAlerts
            .Select(alert => alert.ToAssetRef())
            .DistinctBy(asset => $"{asset.AssetType}:{asset.Ticker.ToUpperInvariant()}")
            .ToList();

        var quotes = await _market
            .GetQuoteMapAsync(assets, cancellationToken)
            .ConfigureAwait(false);

        // Um câmbio só atende todos os alertas em dólar desta rodada. Sem ele,
        // esses alertas são pulados (nunca comparados em moeda errada).
        var needsUsd = activeAlerts.Any(alert => alert.TargetDisplayCurrency == DisplayCurrency.Usd);
        var usdBrl = needsUsd
            ? (await _rates.GetAsync(cancellationToken).ConfigureAwait(false))?.Rate
            : null;

        var now = DateTimeOffset.UtcNow;
        var triggered = 0;
        var sent = 0;
        var failed = 0;
        string? lastError = null;
        var notifications = new List<AlertNotification>();

        foreach (var alert in activeAlerts)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var assetType = AssetTypeExtensions.FromDbValue(alert.AssetType);
            var key = $"{assetType}:{alert.Ticker.ToUpperInvariant()}";

            if (!quotes.TryGetValue(key, out var quote))
            {
                continue;
            }

            // Preço na moeda do alvo: é o que faz "BTC acima de US$ 90.000"
            // valer em dólar mesmo que a cotação venha em reais.
            var priceInTarget = MoneyConverter.ConvertFromCode(
                quote.Price,
                quote.Currency,
                alert.TargetDisplayCurrency,
                usdBrl);

            if (priceInTarget is not { } currentPrice)
            {
                continue;
            }

            await _alerts.RecordCheckedPriceAsync(alert.Id, currentPrice, cancellationToken).ConfigureAwait(false);

            if (!AlertEvaluator.IsConditionMet(alert.Condition, alert.TargetPrice, currentPrice))
            {
                if (alert.IsTriggered)
                {
                    await _alerts.ResetTriggeredAsync(alert.Id, cancellationToken).ConfigureAwait(false);
                }

                continue;
            }

            if (!AlertEvaluator.ShouldTrigger(
                    alert.IsTriggered,
                    alert.Condition,
                    alert.TargetPrice,
                    currentPrice,
                    alert.LastNotifiedAt,
                    alert.CooldownMinutes,
                    now))
            {
                continue;
            }

            triggered++;

            var cutoff = AlertEvaluator.CooldownCutoff(alert.CooldownMinutes, now);
            var claimed = await _alerts.TryClaimAsync(alert.Id, cutoff, cancellationToken).ConfigureAwait(false);

            if (!claimed)
            {
                // Outro processo (cron da web / GitHub Actions) já avisou.
                continue;
            }

            var notification = new AlertNotification(
                alert.Ticker,
                assetType,
                quote.Name,
                alert.Condition,
                alert.TargetPrice,
                currentPrice,
                alert.TargetDisplayCurrency);

            var message = AlertEmailBuilder.Build(recipient, alert, currentPrice, _session.FullName);
            var result = await _email.SendAsync(message, cancellationToken).ConfigureAwait(false);

            if (result.Success)
            {
                sent++;
                Publish(notifications, notification);
            }
            else if (!_email.IsConfigured)
            {
                // Sem provedor de e-mail não há como entregar pelo correio — a
                // notificação do sistema passa a ser o canal. E, como não deu
                // errado, o claim fica de pé: devolvê-lo faria o mesmo alerta
                // avisar de novo a cada rodada, ignorando o cooldown.
                Publish(notifications, notification);
            }
            else
            {
                failed++;
                lastError = result.Error;

                await _alerts
                    .ReleaseClaimAsync(alert.Id, alert.LastNotifiedAt, cancellationToken)
                    .ConfigureAwait(false);
            }

            await _alerts.InsertEventAsync(
                new AlertEventRow
                {
                    AlertId = alert.Id,
                    UserId = alert.UserId,
                    Ticker = alert.Ticker,
                    AssetType = alert.AssetType,
                    Condition = alert.Condition,
                    TargetPrice = alert.TargetPrice,
                    TargetCurrency = alert.TargetCurrency,
                    PriceAtTrigger = currentPrice,
                    SentVia = "desktop",
                    Provider = result.Provider,
                    Status = result.Success ? "sent" : "failed",
                    ErrorMessage = result.Error,
                    CreatedAt = DateTimeOffset.UtcNow
                },
                cancellationToken).ConfigureAwait(false);
        }

        return new AlertRunSummary(activeAlerts.Count, triggered, sent, failed, lastError, notifications);
    }

    /// <summary>Entrega o aviso na tela e guarda no resumo da rodada.</summary>
    private void Publish(List<AlertNotification> collected, AlertNotification notification)
    {
        collected.Add(notification);
        _notifier.Notify(notification);
    }
}

import 'server-only';

import { getQuotes } from '@/lib/market';
import { getUsdBrlRate } from '@/lib/market/fx';
import { toMarketErrorMessage } from '@/lib/market/http';
import type { AssetRef, Currency } from '@/lib/market/types';
import { convertAmountOrNull } from '@/lib/money';
import { getEmailSender, isEmailConfigured, renderAlertEmail } from '@/lib/email';
import { sendWithSmtpConfig } from '@/lib/email/smtp';
import { getActiveUserSmtpMap } from '@/lib/email/user-smtp';
import type { AlertCondition, AlertSentVia } from '@/lib/types/database';
import { toNumber } from '@/lib/format';
import { createAdminClient } from '@/lib/supabase/admin';

/**
 * Motor de verificação de alertas.
 *
 * Usado por dois clientes independentes — o cron da Vercel e o app desktop —
 * por isso é idempotente e concorrente-seguro:
 *
 *  1. lê os alertas ativos;
 *  2. busca preço atual de cada ativo (sem cache);
 *  3. para cada alerta cuja condição foi atingida, tenta o "claim" atômico:
 *     um UPDATE condicional em `last_notified_at`. Só quem consegue atualizar
 *     a linha entrega o aviso. Se o cron e o desktop rodarem no mesmo segundo,
 *     apenas um deles notifica.
 *  4. registra o disparo em `alert_events` (sucesso ou falha).
 *  5. sem provedor de e-mail configurado, o disparo **não** é falha: ele é
 *     gravado com `provider = 'client'` para a notificação do navegador e a do
 *     app Windows, e o claim fica de pé (o cooldown é quem limita a frequência).
 *  6. se o envio de e-mail falhar, devolve `last_notified_at` ao valor anterior
 *     para que a próxima execução tente de novo — não se perde alerta por erro
 *     de SMTP.
 */

/**
 * Um disparo que os clientes podem anunciar.
 *
 * O cron e o desktop compartilham este resumo: o app Windows usa `triggered`
 * para montar a notificação do sistema, sem precisar reconsultar o banco.
 */
export interface AlertTrigger {
  ticker: string;
  assetType: 'stock' | 'crypto';
  assetName: string;
  condition: AlertCondition;
  targetPrice: number;
  currentPrice: number;
  currency: Currency;
  triggeredAt: string;
}

export interface AlertRunSummary {
  alertsChecked: number;
  conditionsMet: number;
  emailsSent: number;
  emailsFailed: number;
  /** Disparos entregues aos clientes porque o servidor não tem provedor de e-mail. */
  notificationsQueued: number;
  alertsWithoutQuote: number;
  triggered: AlertTrigger[];
  errors: string[];
}

export function isConditionMet(
  condition: AlertCondition,
  targetPrice: number,
  currentPrice: number
): boolean {
  return condition === 'above' ? currentPrice >= targetPrice : currentPrice <= targetPrice;
}

/**
 * Verdadeiro quando o alerta já disparou e o preço ainda não recuou para o lado
 * oposto da marca. Usa `is_triggered` (migração 0004) e cai em `last_checked_price`
 * para bancos que ainda não receberam a coluna.
 */
function isAlreadyTriggered(alert: AlertRecord, targetPrice: number): boolean {
  if (typeof alert.is_triggered === 'boolean') {
    return alert.is_triggered;
  }

  if (!alert.last_notified_at) {
    return false;
  }

  const lastChecked = toNumber(alert.last_checked_price ?? null);

  return lastChecked !== null && isConditionMet(alert.condition, targetPrice, lastChecked);
}

interface AlertRecord {
  id: string;
  user_id: string;
  ticker: string;
  asset_type: 'stock' | 'crypto';
  crypto_id: string | null;
  condition: AlertCondition;
  target_price: string;
  /**
   * Moeda do alvo (migração 0003). Ausente em bancos que ainda não rodaram a
   * migração — nesse caso a leitura cai em `BRL`, que é o que era antes.
   */
  target_currency: Currency | null;
  cooldown_minutes: number;
  last_notified_at: string | null;
  last_checked_price?: string | null;
  /** Trava de cruzamento (migração 0004): `true` após disparar até recuar da marca. */
  is_triggered?: boolean | null;
}

interface ProfileRecord {
  id: string;
  email: string;
  full_name: string | null;
}

const MAX_ERRORS_REPORTED = 20;

export interface AlertRunOptions {
  /**
   * Restringe a checagem a um usuário. Usado quando o **app desktop** dispara
   * a verificação: ele só deve mexer nos próprios alertas, mesmo que a rota
   * seja acessível a qualquer conta autenticada.
   */
  userId?: string;
  /** Origem gravada em `alert_events.sent_via` (`cron` por padrão). */
  sentVia?: AlertSentVia;
}

export async function runAlertCheck(options: AlertRunOptions = {}): Promise<AlertRunSummary> {
  const sentVia: AlertSentVia = options.sentVia ?? 'cron';

  const summary: AlertRunSummary = {
    alertsChecked: 0,
    conditionsMet: 0,
    emailsSent: 0,
    emailsFailed: 0,
    notificationsQueued: 0,
    alertsWithoutQuote: 0,
    triggered: [],
    errors: []
  };

  const supabase = createAdminClient();

  const alertsQuery = supabase
    .from('price_alerts')
    .select('*')
    .eq('is_active', true)
    .order('created_at', { ascending: true })
    .limit(500);

  // Sem `userId` a rodada é global (cron); com ele, é a checagem de uma conta.
  const { data: alerts, error: alertsError } = options.userId
    ? await alertsQuery.eq('user_id', options.userId)
    : await alertsQuery;

  if (alertsError) {
    summary.errors.push(`Falha ao ler alertas: ${alertsError.message}`);
    return summary;
  }

  const alertList = (alerts ?? []) as AlertRecord[];
  summary.alertsChecked = alertList.length;

  if (alertList.length === 0) {
    return summary;
  }

  // Emails dos donos dos alertas (uma query só).
  const userIds = [...new Set(alertList.map((alert) => alert.user_id))];
  const { data: profiles, error: profilesError } = await supabase
    .from('profiles')
    .select('id, email, full_name')
    .in('id', userIds);

  if (profilesError) {
    summary.errors.push(`Falha ao ler perfis: ${profilesError.message}`);
    return summary;
  }

  const emailByUserId = new Map<string, string>();
  const nameByUserId = new Map<string, string | null>();

  for (const profile of (profiles ?? []) as ProfileRecord[]) {
    emailByUserId.set(profile.id, profile.email);
    nameByUserId.set(profile.id, profile.full_name);
  }

  // Um único lote de cotações para todos os ativos monitorados.
  const assetRefs: AssetRef[] = alertList.map((alert) => ({
    ticker: alert.ticker,
    assetType: alert.asset_type,
    cryptoId: alert.crypto_id
  }));

  let quotes: Awaited<ReturnType<typeof getQuotes>> = [];

  try {
    quotes = await getQuotes(assetRefs, { noStore: true });
  } catch (error) {
    summary.errors.push(`Falha ao buscar cotações: ${toMarketErrorMessage(error)}`);
    return summary;
  }

  const priceByKey = new Map<string, { price: number; currency: Currency; name: string }>();

  for (const quote of quotes) {
    priceByKey.set(`${quote.assetType}:${quote.ticker.toUpperCase()}`, {
      price: quote.price,
      currency: quote.currency,
      name: quote.name
    });
  }

  // Câmbio só é necessário quando algum alerta está expresso em dólar. A fonte
  // é a mesma que a faixa do topo usa; se ela falhar, esses alertas são pulados
  // (nunca comparados com a moeda errada).
  const needsUsd = alertList.some((alert) => (alert.target_currency ?? 'BRL') === 'USD');
  const usdBrl = needsUsd ? (await getUsdBrlRate()).rate : null;

  const envSender = isEmailConfigured() ? getEmailSender() : null;
  const userSmtpByUserId = await getActiveUserSmtpMap(userIds);

  for (const alert of alertList) {
    const key = `${alert.asset_type}:${alert.ticker.toUpperCase()}`;
    const quote = priceByKey.get(key);

    if (!quote) {
      summary.alertsWithoutQuote += 1;
      continue;
    }

    const targetPrice = toNumber(alert.target_price) ?? 0;
    const targetCurrency: Currency = alert.target_currency ?? 'BRL';

    // Preço de mercado na MESMA moeda do alvo: é isso que faz "BTC acima de
    // US$ 90.000" valer em dólar, sem o usuário converter nada na mão.
    const currentPrice = convertAmountOrNull(quote.price, quote.currency, targetCurrency, usdBrl);

    if (currentPrice === null) {
      // Alerta em dólar sem câmbio disponível: não dá para comparar agora.
      summary.alertsWithoutQuote += 1;
      continue;
    }

    const hasLatchColumn = typeof alert.is_triggered === 'boolean';
    const conditionMet = isConditionMet(alert.condition, targetPrice, currentPrice);

    // Preço do lado oposto da marca: registra a leitura e rearma o alerta
    // (`is_triggered = false`) para disparar de novo quando cruzar novamente.
    if (!conditionMet) {
      const resetUpdate = hasLatchColumn
        ? { last_checked_price: currentPrice, is_triggered: false }
        : { last_checked_price: currentPrice };

      await supabase.from('price_alerts').update(resetUpdate).eq('id', alert.id);

      continue;
    }

    // Condição atingida, mas já disparou nesta travessia e o preço ainda não
    // voltou para o lado oposto: atualiza apenas o último preço observado.
    if (isAlreadyTriggered(alert, targetPrice)) {
      await supabase
        .from('price_alerts')
        .update({ last_checked_price: currentPrice })
        .eq('id', alert.id);

      continue;
    }

    summary.conditionsMet += 1;

    const cutoff = new Date(
      Date.now() - alert.cooldown_minutes * 60_000
    ).toISOString();

    // Claim atômico: só a linha que transicionar `is_triggered: false → true`
    // dentro da janela permitida entrega o aviso.
    const claimUpdate = hasLatchColumn
      ? {
          is_triggered: true,
          last_notified_at: new Date().toISOString(),
          last_checked_price: currentPrice
        }
      : {
          last_notified_at: new Date().toISOString(),
          last_checked_price: currentPrice
        };

    let claimQuery = supabase
      .from('price_alerts')
      .update(claimUpdate)
      .eq('id', alert.id)
      .eq('is_active', true);

    if (hasLatchColumn) {
      claimQuery = claimQuery.eq('is_triggered', false);
    }

    const { data: claimed, error: claimError } = await claimQuery
      .or(`last_notified_at.is.null,last_notified_at.lt.${cutoff}`)
      .select('id');

    if (claimError) {
      summary.errors.push(`Claim falhou para ${alert.ticker}: ${claimError.message}`);
      continue;
    }

    if (!claimed || claimed.length === 0) {
      // Outro processo já notificou (ou o cooldown ainda está ativo).
      continue;
    }

    const triggeredAt = new Date();

    // Todo disparo entra no resumo: é daqui que o app Windows tira o texto da
    // notificação do sistema — mesmo quando o e-mail também sai por SMTP.
    summary.triggered.push({
      ticker: alert.ticker,
      assetType: alert.asset_type,
      assetName: quote.name,
      condition: alert.condition,
      targetPrice,
      currentPrice,
      currency: targetCurrency,
      triggeredAt: triggeredAt.toISOString()
    });

    const userSmtp = userSmtpByUserId.get(alert.user_id);
    const recipient = userSmtp?.recipientEmail || emailByUserId.get(alert.user_id);
    const sender = userSmtp
      ? (payload: Parameters<typeof renderAlertEmail>[0] & { to: string }) => {
          const { subject, html, text } = renderAlertEmail(payload);

          return sendWithSmtpConfig(userSmtp.config, {
            to: payload.to,
            subject,
            html,
            text
          });
        }
      : envSender;

    if (!sender) {
      /**
       * Sem SMTP do usuário nem provedor do servidor: o disparo **não é falha**.
       * Quem entrega é o cliente — a notificação do navegador e a do app leem
       * `alert_events`. A trava `is_triggered` impede novos avisos enquanto o
       * preço não recuar e cruzar a marca novamente.
       */
      summary.notificationsQueued += 1;

      await supabase.from('alert_events').insert({
        alert_id: alert.id,
        user_id: alert.user_id,
        ticker: alert.ticker,
        asset_type: alert.asset_type,
        condition: alert.condition,
        target_price: targetPrice,
        target_currency: targetCurrency,
        price_at_trigger: currentPrice,
        sent_via: sentVia,
        provider: 'client',
        status: 'sent',
        error_message: null
      });

      continue;
    }

    if (!recipient) {
      summary.emailsFailed += 1;

      const reason = 'Perfil sem e-mail cadastrado.';

      if (summary.errors.length < MAX_ERRORS_REPORTED) {
        summary.errors.push(`${alert.ticker}: ${reason}`);
      }

      await supabase.from('alert_events').insert({
        alert_id: alert.id,
        user_id: alert.user_id,
        ticker: alert.ticker,
        asset_type: alert.asset_type,
        condition: alert.condition,
        target_price: targetPrice,
        target_currency: targetCurrency,
        price_at_trigger: currentPrice,
        sent_via: sentVia,
        provider: null,
        status: 'failed',
        error_message: reason
      });

      continue;
    }

    try {
      const result = await sender({
        to: recipient,
        ticker: alert.ticker,
        assetName: quote.name,
        assetType: alert.asset_type,
        condition: alert.condition,
        targetPrice,
        currentPrice,
        currency: targetCurrency,
        triggeredAt
      });

      summary.emailsSent += 1;

      await supabase.from('alert_events').insert({
        alert_id: alert.id,
        user_id: alert.user_id,
        ticker: alert.ticker,
        asset_type: alert.asset_type,
        condition: alert.condition,
        target_price: targetPrice,
        target_currency: targetCurrency,
        price_at_trigger: currentPrice,
        sent_via: sentVia,
        provider: result.provider,
        status: 'sent',
        error_message: null
      });
    } catch (error) {
      summary.emailsFailed += 1;

      const message = error instanceof Error ? error.message : 'Erro desconhecido no envio.';

      if (summary.errors.length < MAX_ERRORS_REPORTED) {
        summary.errors.push(`${alert.ticker}: ${message}`);
      }

      await supabase.from('alert_events').insert({
        alert_id: alert.id,
        user_id: alert.user_id,
        ticker: alert.ticker,
        asset_type: alert.asset_type,
        condition: alert.condition,
        target_price: targetPrice,
        target_currency: targetCurrency,
        price_at_trigger: currentPrice,
        sent_via: sentVia,
        provider: userSmtp ? 'smtp' : null,
        status: 'failed',
        error_message: message
      });
    }
  }

  return summary;
}

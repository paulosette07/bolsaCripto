import 'server-only';

import { getQuotes } from '@/lib/market';
import { getUsdBrlRate } from '@/lib/market/fx';
import { toMarketErrorMessage } from '@/lib/market/http';
import type { AssetRef, Currency } from '@/lib/market/types';
import { convertAmountOrNull } from '@/lib/money';
import { getEmailSender, isEmailConfigured } from '@/lib/email';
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

  const sender = isEmailConfigured() ? getEmailSender() : null;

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

    const conditionMet = isConditionMet(alert.condition, targetPrice, currentPrice);

    // Sempre registra o último preço observado (útil na tela de alertas).
    if (!conditionMet) {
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

    // Claim atômico: só a linha que mudou segue para o envio.
    const { data: claimed, error: claimError } = await supabase
      .from('price_alerts')
      .update({
        last_notified_at: new Date().toISOString(),
        last_checked_price: currentPrice
      })
      .eq('id', alert.id)
      .eq('is_active', true)
      .or(`last_notified_at.is.null,last_notified_at.lt.${cutoff}`)
      .select('id');

    if (claimError) {
      summary.errors.push(`Claim falhou para ${alert.ticker}: ${claimError.message}`);
      continue;
    }

    if (!claimed || claimed.length === 0) {
      // Outro processo já notificou dentro da janela de silêncio.
      continue;
    }

    const triggeredAt = new Date();

    // Todo disparo entra no resumo: é daqui que o app Windows tira o texto da
    // notificação do sistema — o cron não teria outro caminho para avisá-lo.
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

    const recipient = emailByUserId.get(alert.user_id);

    if (!sender) {
      /**
       * Servidor sem provedor de e-mail: o disparo **não é falha**. Quem
       * entrega é o cliente — a notificação do navegador e a do app leem
       * `alert_events`. O claim fica de pé de propósito: é o cooldown do alerta
       * que impede um evento novo a cada verificação de 5 minutos.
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

      // Devolve a janela: sem e-mail, o alerta não deve ficar "gasto".
      await supabase
        .from('price_alerts')
        .update({ last_notified_at: alert.last_notified_at })
        .eq('id', alert.id);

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
        provider: null,
        status: 'failed',
        error_message: message
      });

      // Rollback do claim: a próxima execução tenta novamente.
      await supabase
        .from('price_alerts')
        .update({ last_notified_at: alert.last_notified_at })
        .eq('id', alert.id);
    }
  }

  return summary;
}

/**
 * Texto e tipos das notificações de alerta no navegador.
 *
 * Fica fora dos componentes por dois motivos: dá para testar a formatação sem
 * DOM, e o mesmo texto vale para a notificação do sistema e para o painel de
 * permissão. Nada aqui toca `window` nem o Supabase — é só transformação de
 * dado, então o módulo pode ser importado pelo cliente e pelo servidor.
 */

import { formatPrice } from '@/lib/format';
import type { Currency } from '@/lib/market/types';
import type { AlertCondition } from '@/lib/types/database';

/** Intervalo entre consultas de disparos novos (aba aberta). */
export const ALERT_NOTIFICATION_POLL_MS = 60_000;

/** Quantos disparos a rota devolve por consulta. */
export const ALERT_NOTIFICATION_BATCH = 10;

/**
 * Disparo como a rota `/api/alerts/recent` devolve.
 *
 * Só os campos que a notificação precisa: `numeric` do PostgREST chega como
 * string e `target_currency` pode faltar em bancos anteriores à migração 0003.
 */
export interface RecentAlertEvent {
  id: string;
  ticker: string;
  condition: AlertCondition;
  target_price: string;
  target_currency: Currency | null;
  price_at_trigger: string;
  created_at: string;
}

export interface AlertNotificationCopy {
  title: string;
  body: string;
}

const CONDITION_LABEL: Record<AlertCondition, string> = {
  above: 'acima de',
  below: 'abaixo de'
};

const FALLBACK_CURRENCY: Currency = 'BRL';

/** Converte os `numeric` em string para número, sem inventar valor. */
export function readEventNumbers(event: RecentAlertEvent): {
  target: number | null;
  price: number | null;
  currency: Currency;
} {
  const target = Number.parseFloat(event.target_price);
  const price = Number.parseFloat(event.price_at_trigger);

  return {
    target: Number.isFinite(target) ? target : null,
    price: Number.isFinite(price) ? price : null,
    currency: event.target_currency ?? FALLBACK_CURRENCY
  };
}

/**
 * Título e corpo da notificação.
 *
 * Título: `PETR4 acima de R$ 45,00` — no Windows e no Android o sistema corta o
 * título cedo, então o alvo (o dado que o usuário escolheu) vem antes do preço
 * atual, que fica no corpo.
 */
export function alertNotificationCopy(event: RecentAlertEvent): AlertNotificationCopy {
  const { target, price, currency } = readEventNumbers(event);
  const ticker = event.ticker.toUpperCase();
  const condition = CONDITION_LABEL[event.condition] ?? CONDITION_LABEL.above;

  return {
    title: `${ticker} ${condition} ${formatPrice(target, currency)}`,
    body:
      price === null
        ? 'Preço-alvo atingido.'
        : `Preço atual: ${formatPrice(price, currency)}.`
  };
}

import type { Metadata } from 'next';
import Link from 'next/link';
import { ArrowDownRight, ArrowUpRight, Bell, BellOff, Clock3, Mail } from 'lucide-react';

import { AlertForm } from '@/components/alerts/alert-form';
import { NotificationToggle } from '@/components/alerts/notification-toggle';
import { deleteAlertAction, toggleAlertAction } from '@/app/actions/alerts';
import { Button } from '@/components/ui/button';
import { Card, CardHeader } from '@/components/ui/card';
import { isEmailConfigured } from '@/lib/email';
import { getUserSmtpSettings } from '@/lib/email/user-smtp';
import { formatDateTime, formatPercent, formatPrice, formatRelativeTime, toNumber } from '@/lib/format';
import { getQuoteMap } from '@/lib/market';
import { getUsdBrlRate } from '@/lib/market/fx';
import type { AssetRef, Currency } from '@/lib/market/types';
import { convertAmountOrNull, displayCurrencyFor } from '@/lib/money';
import { getDisplayCurrency } from '@/lib/preferences/display-currency';
import { createClient } from '@/lib/supabase/server';

export const metadata: Metadata = {
  title: 'Alertas'
};

const MAX_EVENTS_SHOWN = 8;

export default async function AlertsPage() {
  const supabase = await createClient();
  const {
    data: { user }
  } = await supabase.auth.getUser();

  if (!user) {
    return null;
  }

  const [{ data: alertRows }, { data: eventRows }, userSmtp] = await Promise.all([
    supabase
      .from('price_alerts')
      .select('*')
      .eq('user_id', user.id)
      .order('created_at', { ascending: false }),
    supabase
      .from('alert_events')
      .select('*')
      .eq('user_id', user.id)
      .order('created_at', { ascending: false })
      .limit(MAX_EVENTS_SHOWN),
    getUserSmtpSettings(user.id)
  ]);

  const hasEmailDelivery = isEmailConfigured() || (userSmtp.configured && userSmtp.enabled);

  const alerts = alertRows ?? [];
  const events = eventRows ?? [];
  const preference = await getDisplayCurrency();

  /**
   * Moeda de um alerta: o que foi gravado na criação (`target_currency`) e, para
   * linhas anteriores à migração 0003, a mesma regra do formulário — cripto na
   * preferência atual, bolsa em reais.
   */
  const currencyOf = (alert: {
    asset_type: 'stock' | 'crypto';
    target_currency?: Currency | null;
  }): Currency =>
    (alert.target_currency as Currency | null) ?? displayCurrencyFor(alert.asset_type, preference);

  // Câmbio só entra em cena quando algum alerta (ou a preferência) está em dólar.
  const needsUsd = preference === 'USD' || alerts.some((alert) => currencyOf(alert) === 'USD');
  const usdBrl = needsUsd ? (await getUsdBrlRate()).rate : null;

  const assetRefs: AssetRef[] = alerts.map((alert) => ({
    ticker: alert.ticker,
    assetType: alert.asset_type,
    cryptoId: alert.crypto_id
  }));

  let quotes: Awaited<ReturnType<typeof getQuoteMap>> = new Map();

  try {
    quotes = await getQuoteMap(assetRefs);
  } catch {
    quotes = new Map();
  }

  return (
    <div className="space-y-6">
      <header>
        <h1 className="text-xl font-semibold tracking-tight text-ink">Alertas de preço</h1>
        <p className="mt-1 text-sm text-ink-muted">
          Avisamos quando o ativo cruza o preço-alvo: e-mail, notificação do navegador e, no app
          para Windows, notificação do sistema. Os alertas são verificados automaticamente pelo
          servidor.
        </p>
      </header>

      {/*
        Sem provedor de e-mail o servidor não manda e-mail — mas não é mais um
        silêncio: o disparo é registrado com `provider = 'client'` e sai pela
        notificação do navegador (aba aberta) e pelo app para Windows. O aviso
        continua na tela porque o e-mail é o canal que sobrevive com o app
        fechado.
      */}
      {!hasEmailDelivery ? (
        <div className="flex items-start gap-2.5 rounded-[10px] border border-line bg-surface-2 px-4 py-3">
          <Mail className="mt-0.5 size-4 shrink-0 text-warn" aria-hidden="true" />
          <p className="text-xs leading-relaxed text-ink-muted">
            <span className="font-medium text-ink">E-mail de alertas ainda não configurado.</span>{' '}
            Os disparos continuam chegando pela notificação do navegador e pelo app para Windows.
            Para receber também por e-mail,{' '}
            <Link href="/configuracoes" className="font-medium text-up underline-offset-2 hover:underline">
              configure seu SMTP em Configurações
            </Link>
            .
          </p>
        </div>
      ) : null}

      <NotificationToggle />

      <div className="grid grid-cols-1 gap-4 xl:grid-cols-[1.6fr_1fr]">
        <Card>
          <CardHeader
            title="Seus alertas"
            description={
              alerts.length === 0
                ? 'Nenhum alerta configurado'
                : `${alerts.filter((alert) => alert.is_active).length} ativos de ${alerts.length}`
            }
          />

          {alerts.length === 0 ? (
            <div className="flex flex-col items-center px-6 py-12 text-center">
              <span className="flex size-11 items-center justify-center rounded-[10px] border border-line bg-canvas text-ink-muted">
                <BellOff className="size-5" aria-hidden="true" strokeWidth={2} />
              </span>
              <p className="mt-4 text-sm font-medium text-ink">Nenhum alerta ainda</p>
              <p className="mt-1 max-w-xs text-xs leading-relaxed text-ink-muted">
                Use o formulário ao lado para ser avisado quando um ativo atingir o preço que você
                definiu.
              </p>
            </div>
          ) : (
            <ul className="divide-y divide-line">
              {alerts.map((alert) => {
                const quote = quotes.get(`${alert.asset_type}:${alert.ticker.toUpperCase()}`);
                const targetCurrency = currencyOf(alert);
                const targetPrice = toNumber(alert.target_price) ?? 0;
                // Preço atual na MESMA moeda do alvo: comparar real com dólar
                // mostraria uma distância que não existe.
                const currentPrice = quote
                  ? convertAmountOrNull(quote.price, quote.currency, targetCurrency, usdBrl)
                  : null;
                const distancePercent =
                  currentPrice !== null && targetPrice > 0
                    ? ((currentPrice - targetPrice) / targetPrice) * 100
                    : null;

                const isAbove = alert.condition === 'above';
                const Icon = isAbove ? ArrowUpRight : ArrowDownRight;

                return (
                  <li key={alert.id} className="px-4 py-3.5 sm:px-5">
                    <div className="flex flex-wrap items-start justify-between gap-3">
                      <div className="min-w-0 flex-1">
                        <div className="flex flex-wrap items-center gap-2">
                          <span className="font-medium text-ink">{alert.ticker}</span>

                          <span className="inline-flex items-center gap-1 rounded-full border border-line px-2 py-0.5 text-[10px] uppercase tracking-wide text-ink-faint">
                            <Icon
                              className={`size-3 ${isAbove ? 'text-up' : 'text-down'}`}
                              aria-hidden="true"
                            />
                            {isAbove ? 'Acima de' : 'Abaixo de'}
                          </span>

                          {!alert.is_active ? (
                            <span className="rounded-full bg-surface-3 px-2 py-0.5 text-[10px] uppercase tracking-wide text-ink-muted">
                              Pausado
                            </span>
                          ) : null}
                        </div>

                        <p className="numeric mt-1 text-sm text-ink">
                          Alvo {formatPrice(targetPrice, targetCurrency)}
                          {currentPrice !== null ? (
                            <span className="text-ink-muted">
                              {' '}
                              · atual {formatPrice(currentPrice, targetCurrency)}
                            </span>
                          ) : (
                            <span className="text-ink-faint"> · sem cotação</span>
                          )}
                        </p>

                        <p className="mt-0.5 flex flex-wrap items-center gap-x-3 gap-y-0.5 text-[11px] text-ink-faint">
                          <span className="inline-flex items-center gap-1">
                            <Clock3 className="size-3" aria-hidden="true" />
                            {alert.last_notified_at
                              ? `último aviso ${formatRelativeTime(alert.last_notified_at)}`
                              : 'nunca avisado'}
                          </span>
                          <span>Criação: {formatDateTime(alert.created_at)}</span>
                          {distancePercent !== null ? (
                            <span className="numeric">
                              Distância: {formatPercent(distancePercent)}
                            </span>
                          ) : null}
                        </p>
                      </div>

                      <div className="flex shrink-0 items-center gap-1.5">
                        <form action={toggleAlertAction}>
                          <input type="hidden" name="id" value={alert.id} />
                          <input
                            type="hidden"
                            name="is_active"
                            value={alert.is_active ? 'false' : 'true'}
                          />
                          <Button type="submit" variant="secondary" size="sm">
                            {alert.is_active ? 'Pausar' : 'Ativar'}
                          </Button>
                        </form>

                        <form action={deleteAlertAction}>
                          <input type="hidden" name="id" value={alert.id} />
                          <Button type="submit" variant="danger" size="sm">
                            Remover
                          </Button>
                        </form>
                      </div>
                    </div>
                  </li>
                );
              })}
            </ul>
          )}
        </Card>

        <Card>
          <CardHeader
            title="Novo alerta"
            description="Avisa 1x ao cruzar o alvo; só dispara de novo se o preço recuar e cruzar novamente"
          />
          <div className="p-4 sm:p-5">
            <AlertForm cryptoCurrency={preference} />
          </div>
        </Card>
      </div>

      <Card>
        <CardHeader
          title="Histórico de disparos"
          description="Prova de que o aviso saiu — e com qual preço"
        />

        {events.length === 0 ? (
          <p className="px-5 py-8 text-center text-sm text-ink-muted">
            Nenhum alerta disparado até agora.
          </p>
        ) : (
          <ul className="divide-y divide-line">
            {events.map((event) => {
              /**
               * `provider = 'client'` marca o disparo que saiu sem e-mail: o
               * servidor detectou a condição e quem avisa é o navegador (ou o
               * app para Windows), não um provedor de e-mail.
               */
              const viaClient = event.provider === 'client';
              const ChannelIcon = viaClient ? Bell : Mail;
              const statusLabel =
                event.status === 'sent' ? (viaClient ? 'notificado' : 'enviado') : 'falhou';

              return (
                <li
                  key={event.id}
                  className="flex flex-wrap items-center justify-between gap-2 px-4 py-3 sm:px-5"
                >
                <div className="flex min-w-0 items-center gap-2">
                  <ChannelIcon
                    className={`size-3.5 shrink-0 ${
                      event.status === 'sent' ? 'text-up' : 'text-down'
                    }`}
                    aria-hidden="true"
                  />
                  <p className="truncate text-sm text-ink">
                    <span className="font-medium">{event.ticker}</span>{' '}
                    <span className="text-ink-muted">
                      {event.condition === 'above' ? 'acima de' : 'abaixo de'}
                    </span>{' '}
                    <span className="numeric">
                      {formatPrice(
                        toNumber(event.target_price),
                        event.target_currency ?? displayCurrencyFor(event.asset_type, preference)
                      )}
                    </span>
                    <span className="text-ink-muted">
                      {' '}
                      · atingiu{' '}
                      <span className="numeric text-ink">
                        {formatPrice(
                          toNumber(event.price_at_trigger),
                          event.target_currency ?? displayCurrencyFor(event.asset_type, preference)
                        )}
                      </span>
                    </span>
                  </p>
                </div>

                <div className="flex items-center gap-2 text-[11px] text-ink-faint">
                  <span
                    className={`rounded-full px-2 py-0.5 ${
                      event.status === 'sent'
                        ? 'bg-up/12 text-up'
                        : 'bg-down/12 text-down'
                    }`}
                  >
                    {statusLabel}
                  </span>
                  <span>{formatDateTime(event.created_at)}</span>
                </div>
                </li>
              );
            })}
          </ul>
        )}
      </Card>
    </div>
  );
}

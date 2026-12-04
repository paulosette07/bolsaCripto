import { NextResponse } from 'next/server';

import { readJsonBody } from '@/lib/app-api/parse';
import { restFailureResponse } from '@/lib/app-api/respond';
import { parseAlertPayload } from '@/lib/app-api/write-request';
import { getSessionFromBearer, unauthorizedResponse } from '@/lib/auth/bearer';
import { ownRowsQuery, userRest } from '@/lib/supabase/user-rest';
import type { PriceAlertRow } from '@/lib/types/database';

/**
 * GET  /api/app/alerts[?active=1] → { alerts: PriceAlertRow[] }
 * POST /api/app/alerts            → { alert: PriceAlertRow }
 *
 * CRUD dos alertas de preço do app Windows. A verificação em si continua em
 * `POST /api/app/alerts/check` (o servidor cota e envia o e-mail); aqui é só o
 * que o usuário cria, liga/desliga e apaga na tela de Alertas.
 *
 * `active=1` existe porque o desktop separa "todos" de "só os ativos" ao
 * montar o resumo — filtrar aqui evita baixar o histórico inteiro para nada.
 */
export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

/**
 * `true` quando o banco ainda não conhece a coluna `target_currency`
 * (migração 0003 não aplicada). A mensagem do PostgREST cita o nome da coluna.
 */
function isMissingCurrencyColumn(error: unknown): boolean {
  const message = error instanceof Error ? error.message : '';

  return message.includes('target_currency');
}

export async function GET(request: Request) {
  const session = await getSessionFromBearer(request);

  if (!session) {
    return unauthorizedResponse();
  }

  const activeOnly = new URL(request.url).searchParams.get('active') === '1';

  try {
    const rows = await userRest<PriceAlertRow[]>(session.token, 'price_alerts', {
      query: ownRowsQuery(session.id, `&order=created_at.desc${activeOnly ? '&is_active=eq.true' : ''}`)
    });

    return NextResponse.json({ alerts: rows ?? [] });
  } catch (error) {
    return restFailureResponse(error);
  }
}

export async function POST(request: Request) {
  const session = await getSessionFromBearer(request);

  if (!session) {
    return unauthorizedResponse();
  }

  const payload = await readJsonBody(request);
  const alert = parseAlertPayload(payload);

  if (!alert) {
    return NextResponse.json(
      {
        error:
          'Envie { ticker, assetType, cryptoId, condition: "above" | "below", targetPrice, targetCurrency, cooldownMinutes }.'
      },
      { status: 400 }
    );
  }

  const body = {
    user_id: session.id,
    ticker: alert.ticker,
    asset_type: alert.assetType,
    crypto_id: alert.cryptoId,
    condition: alert.condition,
    target_price: alert.targetPrice,
    target_currency: alert.targetCurrency,
    cooldown_minutes: alert.cooldownMinutes,
    is_active: true
  };

  try {
    let rows: PriceAlertRow[];

    try {
      rows = await userRest<PriceAlertRow[]>(session.token, 'price_alerts', {
        method: 'POST',
        body
      });
    } catch (insertError) {
      // Banco sem a migração 0003: grava sem a moeda (o valor fica em reais,
      // como era antes) em vez de recusar o alerta do usuário.
      if (!isMissingCurrencyColumn(insertError)) {
        throw insertError;
      }

      const legacyBody: Record<string, unknown> = { ...body };

      delete legacyBody.target_currency;

      rows = await userRest<PriceAlertRow[]>(session.token, 'price_alerts', {
        method: 'POST',
        body: legacyBody
      });
    }

    const created = rows?.[0];

    if (!created) {
      return NextResponse.json({ error: 'O banco não confirmou o alerta.' }, { status: 502 });
    }

    return NextResponse.json({ alert: created });
  } catch (error) {
    return restFailureResponse(error);
  }
}

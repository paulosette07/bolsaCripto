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
          'Envie { ticker, assetType, cryptoId, condition: "above" | "below", targetPrice, cooldownMinutes }.'
      },
      { status: 400 }
    );
  }

  try {
    const rows = await userRest<PriceAlertRow[]>(session.token, 'price_alerts', {
      method: 'POST',
      body: {
        user_id: session.id,
        ticker: alert.ticker,
        asset_type: alert.assetType,
        crypto_id: alert.cryptoId,
        condition: alert.condition,
        target_price: alert.targetPrice,
        cooldown_minutes: alert.cooldownMinutes,
        is_active: true
      }
    });

    const created = rows?.[0];

    if (!created) {
      return NextResponse.json({ error: 'O banco não confirmou o alerta.' }, { status: 502 });
    }

    return NextResponse.json({ alert: created });
  } catch (error) {
    return restFailureResponse(error);
  }
}

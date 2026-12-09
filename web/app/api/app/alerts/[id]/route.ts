import { NextResponse } from 'next/server';

import { readJsonBody } from '@/lib/app-api/parse';
import { restFailureResponse } from '@/lib/app-api/respond';
import { parseIsActivePayload, parseUuid } from '@/lib/app-api/write-request';
import { getSessionFromBearer, unauthorizedResponse } from '@/lib/auth/bearer';
import { userRest } from '@/lib/supabase/user-rest';
import type { PriceAlertRow } from '@/lib/types/database';

/**
 * PATCH  /api/app/alerts/:id  body { isActive } → { ok: true, alert }
 * DELETE /api/app/alerts/:id                   → { ok: true }
 *
 * Ligar/desligar e apagar um alerta. Filtro por `id` **e** `user_id`: a RLS já
 * barra a linha de outra conta, e o filtro explícito transforma "nada mudou" em
 * 404 em vez de sucesso mentiroso.
 */
export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

function rowQuery(userId: string, id: string): string {
  return `?select=*&id=eq.${id}&user_id=eq.${encodeURIComponent(userId)}`;
}

export async function PATCH(request: Request, context: { params: Promise<{ id: string }> }) {
  const session = await getSessionFromBearer(request);

  if (!session) {
    return unauthorizedResponse();
  }

  const { id } = await context.params;
  const alertId = parseUuid(id);

  if (!alertId) {
    return NextResponse.json({ error: 'Identificador de alerta inválido.' }, { status: 400 });
  }

  const payload = await readJsonBody(request);
  const isActive = parseIsActivePayload(payload);

  if (isActive === null) {
    return NextResponse.json({ error: 'Envie { isActive: true | false }.' }, { status: 400 });
  }

  try {
    const patchBody = isActive
      ? { is_active: true, is_triggered: false, updated_at: new Date().toISOString() }
      : { is_active: false, updated_at: new Date().toISOString() };

    let rows: PriceAlertRow[];

    try {
      rows = await userRest<PriceAlertRow[]>(session.token, 'price_alerts', {
        method: 'PATCH',
        query: rowQuery(session.id, alertId),
        body: patchBody
      });
    } catch (patchError) {
      const msg = patchError instanceof Error ? patchError.message : '';

      if (!msg.includes('is_triggered')) {
        throw patchError;
      }

      rows = await userRest<PriceAlertRow[]>(session.token, 'price_alerts', {
        method: 'PATCH',
        query: rowQuery(session.id, alertId),
        body: { is_active: isActive, updated_at: new Date().toISOString() }
      });
    }

    if (!rows || rows.length === 0) {
      return NextResponse.json({ error: 'Alerta não encontrado.' }, { status: 404 });
    }

    return NextResponse.json({ ok: true, alert: rows[0] });
  } catch (error) {
    return restFailureResponse(error);
  }
}

export async function DELETE(request: Request, context: { params: Promise<{ id: string }> }) {
  const session = await getSessionFromBearer(request);

  if (!session) {
    return unauthorizedResponse();
  }

  const { id } = await context.params;
  const alertId = parseUuid(id);

  if (!alertId) {
    return NextResponse.json({ error: 'Identificador de alerta inválido.' }, { status: 400 });
  }

  try {
    const rows = await userRest<PriceAlertRow[]>(session.token, 'price_alerts', {
      method: 'DELETE',
      query: rowQuery(session.id, alertId)
    });

    if (!rows || rows.length === 0) {
      return NextResponse.json({ error: 'Alerta não encontrado.' }, { status: 404 });
    }

    return NextResponse.json({ ok: true });
  } catch (error) {
    return restFailureResponse(error);
  }
}

import { NextResponse } from 'next/server';

import { readJsonBody } from '@/lib/app-api/parse';
import { restFailureResponse } from '@/lib/app-api/respond';
import { parsePositionUpdate, parseUuid } from '@/lib/app-api/write-request';
import { getSessionFromBearer, unauthorizedResponse } from '@/lib/auth/bearer';
import { userRest } from '@/lib/supabase/user-rest';
import type { PortfolioRow } from '@/lib/types/database';

/**
 * PATCH  /api/app/portfolio/:id  body { quantity, avgPrice } → { ok: true }
 * DELETE /api/app/portfolio/:id                            → { ok: true }
 *
 * Editar e remover posição. O filtro traz `id` **e** `user_id`: a RLS já
 * impediria mexer na linha de outra conta, mas o filtro explícito devolve 404
 * em vez de sucesso silencioso — e o app precisa saber a diferença.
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
  const positionId = parseUuid(id);

  if (!positionId) {
    return NextResponse.json({ error: 'Identificador de posição inválido.' }, { status: 400 });
  }

  const payload = await readJsonBody(request);
  const update = parsePositionUpdate(payload);

  if (!update) {
    return NextResponse.json(
      { error: 'Envie { quantity, avgPrice } com quantidade maior que zero.' },
      { status: 400 }
    );
  }

  try {
    const rows = await userRest<PortfolioRow[]>(session.token, 'portfolio', {
      method: 'PATCH',
      query: rowQuery(session.id, positionId),
      body: {
        quantity: update.quantity,
        avg_price: update.avgPrice,
        updated_at: new Date().toISOString()
      }
    });

    if (!rows || rows.length === 0) {
      return NextResponse.json({ error: 'Posição não encontrada.' }, { status: 404 });
    }

    return NextResponse.json({ ok: true, position: rows[0] });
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
  const positionId = parseUuid(id);

  if (!positionId) {
    return NextResponse.json({ error: 'Identificador de posição inválido.' }, { status: 400 });
  }

  try {
    const rows = await userRest<PortfolioRow[]>(session.token, 'portfolio', {
      method: 'DELETE',
      query: rowQuery(session.id, positionId)
    });

    if (!rows || rows.length === 0) {
      return NextResponse.json({ error: 'Posição não encontrada.' }, { status: 404 });
    }

    return NextResponse.json({ ok: true });
  } catch (error) {
    return restFailureResponse(error);
  }
}

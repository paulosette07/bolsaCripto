import { NextResponse } from 'next/server';

import { restFailureResponse } from '@/lib/app-api/respond';
import { getSessionFromBearer, unauthorizedResponse } from '@/lib/auth/bearer';
import { ownRowsQuery, userRest } from '@/lib/supabase/user-rest';
import type { AlertEventRow } from '@/lib/types/database';

/**
 * GET /api/app/alerts/events?limit=20 → { events: AlertEventRow[] }
 *
 * Histórico de disparos do usuário (só leitura — quem escreve em `alert_events`
 * é o motor de alertas, no servidor, com service role). `limit` é preso entre
 * 1 e 200 para a tela não pedir o histórico inteiro por acidente.
 */
export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

const DEFAULT_LIMIT = 20;
const MAX_LIMIT = 200;

function parseLimit(value: string | null): number {
  const parsed = Number(value);

  if (!Number.isFinite(parsed) || parsed <= 0) {
    return DEFAULT_LIMIT;
  }

  return Math.min(Math.floor(parsed), MAX_LIMIT);
}

export async function GET(request: Request) {
  const session = await getSessionFromBearer(request);

  if (!session) {
    return unauthorizedResponse();
  }

  const limit = parseLimit(new URL(request.url).searchParams.get('limit'));

  try {
    const rows = await userRest<AlertEventRow[]>(session.token, 'alert_events', {
      query: ownRowsQuery(session.id, `&order=created_at.desc&limit=${limit}`)
    });

    return NextResponse.json({ events: rows ?? [] });
  } catch (error) {
    return restFailureResponse(error);
  }
}

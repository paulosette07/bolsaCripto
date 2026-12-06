import { NextResponse } from 'next/server';

import { ALERT_NOTIFICATION_BATCH } from '@/lib/alerts/notifications';
import type { RecentAlertEvent } from '@/lib/alerts/notifications';
import { createClient } from '@/lib/supabase/server';

/**
 * GET /api/alerts/recent?since=<ISO>&limit=<n>
 * → { events: RecentAlertEvent[], serverTime: string }
 *
 * Alimenta a notificação do navegador. Diferente de `/api/app/alerts/events`
 * (bearer, para o app Windows), esta rota autentica pelo **cookie de sessão**,
 * porque quem chama é a própria aba logada.
 *
 * `since` é o `created_at` do último disparo já mostrado: devolver só o que é
 * novo evita reenviar o histórico inteiro a cada minuto. `serverTime` existe
 * para o cliente alinhar o relógio — se a máquina do usuário estiver adiantada,
 * um `since` local esconderia eventos para sempre.
 *
 * Só `status = 'sent'` interessa: um disparo que falhou no e-mail não é aviso
 * para ninguém.
 */

export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

const MAX_LIMIT = 50;

function parseLimit(value: string | null): number {
  const parsed = Number(value);

  if (!Number.isFinite(parsed) || parsed <= 0) {
    return ALERT_NOTIFICATION_BATCH;
  }

  return Math.min(Math.floor(parsed), MAX_LIMIT);
}

/** `null` quando ausente ou inválido — nunca deixa um `since` quebrado virar erro. */
function parseSince(value: string | null): string | null {
  if (!value) {
    return null;
  }

  const timestamp = Date.parse(value);

  return Number.isNaN(timestamp) ? null : new Date(timestamp).toISOString();
}

export async function GET(request: Request) {
  const supabase = await createClient();
  const {
    data: { user }
  } = await supabase.auth.getUser();

  if (!user) {
    return NextResponse.json({ events: [], serverTime: new Date().toISOString() }, { status: 401 });
  }

  const params = new URL(request.url).searchParams;
  const limit = parseLimit(params.get('limit'));
  const since = parseSince(params.get('since'));

  let query = supabase
    .from('alert_events')
    .select(
      'id, ticker, condition, target_price, target_currency, price_at_trigger, created_at'
    )
    .eq('user_id', user.id)
    .eq('status', 'sent')
    .order('created_at', { ascending: false })
    .limit(limit);

  if (since) {
    query = query.gt('created_at', since);
  }

  const { data, error } = await query;

  if (error) {
    return NextResponse.json(
      { events: [], serverTime: new Date().toISOString(), error: error.message },
      { status: 500 }
    );
  }

  // O PostgREST devolve `target_currency` como string; o tipo do app é o enum.
  const events = (data ?? []) as RecentAlertEvent[];

  return NextResponse.json({
    events,
    serverTime: new Date().toISOString()
  });
}

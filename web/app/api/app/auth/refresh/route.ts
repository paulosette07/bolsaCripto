import { NextResponse } from 'next/server';

import { refresh } from '@/lib/app-api/auth';
import { parseRefreshBody } from '@/lib/app-api/auth-request';
import { readJsonBody } from '@/lib/app-api/parse';

/**
 * POST /api/app/auth/refresh
 * Body:  { refreshToken }
 * Saída: mesma sessão de `sign-in` (access e refresh renovados)
 *
 * O app Windows chama isto na abertura (para retomar a sessão salva) e sempre
 * que uma rota responde 401: o access token do Supabase dura cerca de 1 h.
 *
 * O refresh token é rotacionado pelo GoTrue, então o cliente sempre grava o
 * par novo devolvido aqui.
 */
export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

export async function POST(request: Request) {
  const payload = await readJsonBody(request);
  const input = parseRefreshBody(payload);

  if (!input) {
    return NextResponse.json({ error: 'Envie { refreshToken }.' }, { status: 400 });
  }

  const result = await refresh(input.refreshToken);

  if (!result.ok) {
    return NextResponse.json(
      { error: result.failure.error, emailNotConfirmed: false },
      { status: 401 }
    );
  }

  return NextResponse.json(result.session);
}

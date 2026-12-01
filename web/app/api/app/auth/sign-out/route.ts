import { NextResponse } from 'next/server';

import { revoke } from '@/lib/app-api/auth';
import { readBearerToken } from '@/lib/auth/bearer';

/**
 * POST /api/app/auth/sign-out
 * Header: Authorization: Bearer <access_token>
 * Saída:  { ok: true }
 *
 * Revoga a sessão no GoTrue. O desktop descarta os tokens de qualquer forma
 * (é isso que realmente "sai"), então uma falha aqui não vira erro na tela —
 * o token remoto expira sozinho.
 */
export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

export async function POST(request: Request) {
  const token = readBearerToken(request);

  if (token) {
    await revoke(token);
  }

  return NextResponse.json({ ok: true });
}

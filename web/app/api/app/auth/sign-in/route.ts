import { NextResponse } from 'next/server';

import { signIn } from '@/lib/app-api/auth';
import { parseSignInBody } from '@/lib/app-api/auth-request';
import { readJsonBody } from '@/lib/app-api/parse';

/**
 * POST /api/app/auth/sign-in
 * Body:  { email, password }
 * Saída: { accessToken, refreshToken, expiresAt, user: { id, email, fullName } }
 *
 * É o login da **release do app Windows**. O desktop não conhece a URL nem a
 * chave do Supabase: manda as credenciais para cá e guarda só os tokens da
 * sessão do próprio usuário.
 *
 * Sem rate limit próprio: quem limita tentativas é o GoTrue, e ele responde
 * "email rate limit exceeded", que a tradução já converte em texto de tela.
 */
export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

export async function POST(request: Request) {
  const payload = await readJsonBody(request);
  const credentials = parseSignInBody(payload);

  if (!credentials) {
    return NextResponse.json(
      { error: 'Envie { email, password } com os dois campos preenchidos.' },
      { status: 400 }
    );
  }

  const result = await signIn(credentials.email, credentials.password);

  if (!result.ok) {
    return NextResponse.json(
      { error: result.failure.error, emailNotConfirmed: result.failure.emailNotConfirmed },
      { status: 401 }
    );
  }

  return NextResponse.json(result.session);
}

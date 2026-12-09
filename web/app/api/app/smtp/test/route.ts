import { NextResponse } from 'next/server';

import { readJsonBody } from '@/lib/app-api/parse';
import { getUserFromBearer, unauthorizedResponse } from '@/lib/auth/bearer';
import { sendTestUserSmtpEmail, type SaveSmtpInput } from '@/lib/email/user-smtp';

/**
 * POST /api/app/smtp/test → { ok: true, to, message }
 *
 * Envia um e-mail de teste usando as credenciais informadas no corpo ou, quando
 * omitidas, a configuração já salva para a conta autenticada.
 */
export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';
export const maxDuration = 30;

function parseOptionalOverride(raw: unknown): Partial<SaveSmtpInput> | undefined {
  if (!raw || typeof raw !== 'object') {
    return undefined;
  }

  const record = raw as Record<string, unknown>;
  const override: Partial<SaveSmtpInput> = {};

  if (typeof record.host === 'string' && record.host.trim().length > 0) {
    override.host = record.host;
  }

  if (typeof record.port === 'number' && Number.isFinite(record.port)) {
    override.port = record.port;
  } else if (typeof record.port === 'string' && record.port.trim().length > 0) {
    const parsed = Number.parseInt(record.port, 10);

    if (Number.isFinite(parsed)) {
      override.port = parsed;
    }
  }

  if (typeof record.secure === 'boolean') {
    override.secure = record.secure;
  }

  if (typeof record.username === 'string' && record.username.trim().length > 0) {
    override.username = record.username;
  }

  if (typeof record.password === 'string' && record.password.length > 0) {
    override.password = record.password;
  }

  if (typeof record.fromEmail === 'string') {
    override.fromEmail = record.fromEmail;
  }

  if (typeof record.recipientEmail === 'string') {
    override.recipientEmail = record.recipientEmail;
  }

  return Object.keys(override).length > 0 ? override : undefined;
}

export async function POST(request: Request) {
  const user = await getUserFromBearer(request);

  if (!user) {
    return unauthorizedResponse();
  }

  const raw = await readJsonBody(request);
  const override = parseOptionalOverride(raw);

  try {
    const { to } = await sendTestUserSmtpEmail(user.id, user.email ?? '', override);

    return NextResponse.json({
      ok: true,
      to,
      message: `E-mail de teste enviado para ${to}.`
    });
  } catch (error) {
    const message = error instanceof Error ? error.message : 'Falha ao enviar e-mail de teste.';

    return NextResponse.json({ ok: false, error: message }, { status: 400 });
  }
}

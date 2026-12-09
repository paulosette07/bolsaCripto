import { NextResponse } from 'next/server';

import { readJsonBody } from '@/lib/app-api/parse';
import { getUserFromBearer, unauthorizedResponse } from '@/lib/auth/bearer';
import {
  deleteUserSmtpSettings,
  getUserSmtpSettings,
  saveUserSmtpSettings,
  type SaveSmtpInput
} from '@/lib/email/user-smtp';

/**
 * GET    /api/app/smtp → { smtp: PublicSmtpSettings }
 * PUT    /api/app/smtp → { ok: true, smtp: PublicSmtpSettings }
 * DELETE /api/app/smtp → { ok: true, smtp: PublicSmtpSettings }
 *
 * Configuração SMTP por conta usada pelo app Windows (e compartilhada com a web
 * e com o cron). A senha nunca é devolvida — apenas `hasPassword`.
 */
export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

function parseSavePayload(raw: unknown): SaveSmtpInput | null {
  if (!raw || typeof raw !== 'object') {
    return null;
  }

  const record = raw as Record<string, unknown>;
  const host = typeof record.host === 'string' ? record.host : '';
  const username = typeof record.username === 'string' ? record.username : '';
  const portValue =
    typeof record.port === 'number'
      ? record.port
      : typeof record.port === 'string'
        ? Number.parseInt(record.port, 10)
        : 587;

  return {
    enabled: typeof record.enabled === 'boolean' ? record.enabled : true,
    host,
    port: Number.isFinite(portValue) ? portValue : 587,
    secure: typeof record.secure === 'boolean' ? record.secure : false,
    username,
    password: typeof record.password === 'string' ? record.password : undefined,
    fromEmail: typeof record.fromEmail === 'string' ? record.fromEmail : undefined,
    recipientEmail: typeof record.recipientEmail === 'string' ? record.recipientEmail : undefined
  };
}

export async function GET(request: Request) {
  const user = await getUserFromBearer(request);

  if (!user) {
    return unauthorizedResponse();
  }

  try {
    const smtp = await getUserSmtpSettings(user.id);

    return NextResponse.json({ smtp });
  } catch (error) {
    const message = error instanceof Error ? error.message : 'Não foi possível ler o SMTP.';

    return NextResponse.json({ error: message }, { status: 500 });
  }
}

export async function PUT(request: Request) {
  const user = await getUserFromBearer(request);

  if (!user) {
    return unauthorizedResponse();
  }

  const raw = await readJsonBody(request);
  const input = parseSavePayload(raw);

  if (!input) {
    return NextResponse.json({ error: 'Corpo JSON inválido.' }, { status: 400 });
  }

  try {
    const smtp = await saveUserSmtpSettings(user.id, input);

    return NextResponse.json({ ok: true, smtp });
  } catch (error) {
    const message = error instanceof Error ? error.message : 'Não foi possível salvar o SMTP.';

    return NextResponse.json({ ok: false, error: message }, { status: 400 });
  }
}

export async function DELETE(request: Request) {
  const user = await getUserFromBearer(request);

  if (!user) {
    return unauthorizedResponse();
  }

  try {
    const smtp = await deleteUserSmtpSettings(user.id);

    return NextResponse.json({ ok: true, smtp });
  } catch (error) {
    const message = error instanceof Error ? error.message : 'Não foi possível remover o SMTP.';

    return NextResponse.json({ ok: false, error: message }, { status: 500 });
  }
}

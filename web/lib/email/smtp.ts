import 'server-only';

import nodemailer from 'nodemailer';

import type { OutgoingEmail, SendEmailResult } from './types';

/**
 * Provedor SMTP (Nodemailer) — entrega um e-mail já renderizado.
 *
 * Funciona com Gmail usando "senha de app" — sem domínio próprio e podendo
 * entregar para qualquer destinatário desde o primeiro dia. É o caminho mais
 * curto para um app pessoal sair do papel.
 *
 * Requer runtime Node (não roda no Edge).
 */
export interface SmtpConnectionConfig {
  host: string;
  port: number;
  secure: boolean;
  user: string;
  pass: string;
  from?: string | null;
}

const CONNECTION_TIMEOUT_MS = 10_000;
const GREETING_TIMEOUT_MS = 10_000;
const SOCKET_TIMEOUT_MS = 15_000;

function readPort(value: string | undefined, fallback: number): number {
  const parsed = Number.parseInt(value ?? '', 10);

  return Number.isFinite(parsed) && parsed > 0 && parsed <= 65535 ? parsed : fallback;
}

/** Envia usando credenciais SMTP explícitas (do usuário ou do ambiente). */
export async function sendWithSmtpConfig(
  config: SmtpConnectionConfig,
  email: OutgoingEmail
): Promise<SendEmailResult> {
  const host = config.host.trim();
  const user = config.user.trim();
  const pass = config.pass;

  if (!host || !user || !pass) {
    throw new Error(
      'SMTP incompleto. Informe servidor (host), usuário e senha (para Gmail, use Senha de app).'
    );
  }

  const port = Number.isFinite(config.port) && config.port > 0 && config.port <= 65535
    ? Math.floor(config.port)
    : 587;
  const from = config.from?.trim() || `Bolsa Monitor <${user}>`;

  const transporter = nodemailer.createTransport({
    host,
    port,
    secure: Boolean(config.secure),
    auth: { user, pass },
    connectionTimeout: CONNECTION_TIMEOUT_MS,
    greetingTimeout: GREETING_TIMEOUT_MS,
    socketTimeout: SOCKET_TIMEOUT_MS
  });

  const info = await transporter.sendMail({
    from,
    to: email.to,
    subject: email.subject,
    html: email.html,
    text: email.text
  });

  return { provider: 'smtp', messageId: info.messageId ?? null };
}

export async function sendWithSmtp(email: OutgoingEmail): Promise<SendEmailResult> {
  const host = process.env.SMTP_HOST?.trim();
  const user = process.env.SMTP_USER?.trim();
  const pass = process.env.SMTP_PASS;

  if (!host || !user || !pass) {
    throw new Error(
      'SMTP não configurado. Defina SMTP_HOST, SMTP_USER e SMTP_PASS (Gmail exige senha de app).'
    );
  }

  return sendWithSmtpConfig(
    {
      host,
      port: readPort(process.env.SMTP_PORT, 587),
      secure: (process.env.SMTP_SECURE ?? 'false').toLowerCase() === 'true',
      user,
      pass,
      from: process.env.SMTP_FROM?.trim() || null
    },
    email
  );
}

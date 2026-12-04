import 'server-only';

import { emailProvider } from '@/lib/env';

import { renderAlertEmail } from './template';
import { sendWithResend } from './resend';
import { sendWithSmtp } from './smtp';
import type {
  AlertEmailPayload,
  OutgoingEmail,
  SendEmailFn,
  SendEmailResult,
  SendRawEmailFn
} from './types';

export { renderAlertEmail } from './template';
export { renderConfirmationEmail } from './confirmation-template';
export type { ConfirmationEmailInput } from './confirmation-template';
export type {
  AlertEmailPayload,
  OutgoingEmail,
  RenderedEmail,
  SendEmailFn,
  SendEmailResult,
  SendRawEmailFn
} from './types';

/**
 * Escolhe o provedor de e-mail a partir de `EMAIL_PROVIDER`.
 *
 * O fallback existe para o caso comum de esquecer a variável: se `resend` está
 * selecionado mas só há credencial SMTP, usa SMTP (e vice-versa). Melhor enviar
 * pelo canal errado do que não enviar o alerta.
 */
function pickSender(): SendRawEmailFn {
  const requested = emailProvider;

  const hasResend = Boolean(process.env.RESEND_API_KEY);
  const hasSmtp = Boolean(process.env.SMTP_HOST && process.env.SMTP_USER && process.env.SMTP_PASS);

  if (requested === 'smtp') {
    if (hasSmtp) {
      return sendWithSmtp;
    }

    if (hasResend) {
      return sendWithResend;
    }
  }

  if (requested === 'resend') {
    if (hasResend) {
      return sendWithResend;
    }

    if (hasSmtp) {
      return sendWithSmtp;
    }
  }

  throw new Error(
    'Nenhum provedor de e-mail configurado. Defina RESEND_API_KEY ou o trio SMTP_HOST/SMTP_USER/SMTP_PASS em .env.local.'
  );
}

/**
 * Envia um e-mail já renderizado (confirmação de cadastro, por exemplo).
 * É o canal cru: quem chama escolhe o template.
 */
export async function sendEmail(email: OutgoingEmail): Promise<SendEmailResult> {
  return pickSender()(email);
}

/** Envia o e-mail de alerta de preço, renderizando o template. */
export function getEmailSender(): SendEmailFn {
  const send = pickSender();

  return (payload: AlertEmailPayload) => {
    const { subject, html, text } = renderAlertEmail(payload);

    return send({ to: payload.to, subject, html, text });
  };
}

/** `true` quando existe credencial suficiente para tentar enviar. */
export function isEmailConfigured(): boolean {
  const hasResend = Boolean(process.env.RESEND_API_KEY);
  const hasSmtp = Boolean(process.env.SMTP_HOST && process.env.SMTP_USER && process.env.SMTP_PASS);

  return hasResend || hasSmtp;
}

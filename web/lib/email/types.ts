import type { AlertCondition, AssetType } from '@/lib/types/database';
import type { Currency } from '@/lib/market/types';

/**
 * Contrato de e-mail do app.
 *
 * Dois usos, o mesmo canal:
 *
 *  1. **alerta de preço** — `AlertEmailPayload`, renderizado por
 *     `renderAlertEmail` e enviado a quem configurou o alerta;
 *  2. **link de confirmação de cadastro** — `OutgoingEmail` já renderizado,
 *     enviado ao usuário que acabou de se cadastrar.
 *
 * O canal (Resend ou SMTP) recebe sempre um `OutgoingEmail`: assim existe um só
 * lugar que fala com o provedor, e o texto de cada e-mail fica num template
 * separado.
 */

export interface AlertEmailPayload {
  /** Destinatário. */
  to: string;
  ticker: string;
  assetName: string | null;
  assetType: AssetType;
  condition: AlertCondition;
  /** Preço-alvo configurado pelo usuário, na moeda do alerta. */
  targetPrice: number;
  /** Preço de mercado no momento do disparo, na moeda do alerta. */
  currentPrice: number;
  /** Moeda em que alvo e preço atual estão expressos. */
  currency: Currency;
  triggeredAt: Date;
}

/** E-mail já renderizado: o provedor só precisa entregar. */
export interface RenderedEmail {
  subject: string;
  html: string;
  text: string;
}

/** E-mail completo, pronto para o provedor. */
export interface OutgoingEmail extends RenderedEmail {
  to: string;
}

export interface SendEmailResult {
  provider: 'resend' | 'smtp';
  messageId: string | null;
}

/** Envia um alerta de preço (payload de domínio → provedor). */
export type SendEmailFn = (payload: AlertEmailPayload) => Promise<SendEmailResult>;

/** Envia qualquer e-mail já renderizado. */
export type SendRawEmailFn = (email: OutgoingEmail) => Promise<SendEmailResult>;

export class EmailConfigurationError extends Error {
  constructor(message: string) {
    super(message);
    this.name = 'EmailConfigurationError';
  }
}

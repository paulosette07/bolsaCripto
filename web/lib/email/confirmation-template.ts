import type { RenderedEmail } from './types';

/**
 * E-mail de confirmação de cadastro.
 *
 * Por que o app manda este e-mail em vez de deixar o Supabase mandar:
 *
 *  - o GoTrue monta o link com o **Site URL do painel** e só respeita o
 *    `emailRedirectTo` quando a URL está na lista de *Redirect URLs* do projeto.
 *    Com o Site URL apontando para `localhost` (o padrão de quem criou o
 *    projeto para desenvolvimento), o usuário recebia um link para a própria
 *    máquina — inútil depois do deploy;
 *  - aqui o link é montado com o domínio do **request** (`resolveSiteUrl`),
 *    então ele sempre aponta para onde o app está rodando, e aponta direto
 *    para `/auth/confirm`, que troca o token por sessão.
 *
 * Mesmo estilo do e-mail de alerta: tabelas e CSS inline, porque cliente de
 * e-mail não conhece Tailwind nem flexbox.
 */

const COLORS = {
  canvas: '#121214',
  surface: '#18181B',
  line: '#27272A',
  ink: '#F4F4F5',
  inkMuted: '#A1A1AA',
  inkFaint: '#71717A',
  up: '#10B981'
} as const;

export interface ConfirmationEmailInput {
  /** Nome informado no cadastro; vazio quando o usuário não preencheu. */
  fullName: string | null;
  /** Link absoluto com o token de confirmação. */
  confirmationUrl: string;
  /** Validade do link, em horas — só para o texto. */
  expiresInHours?: number;
}

const DEFAULT_EXPIRES_IN_HOURS = 24;

export function renderConfirmationEmail(input: ConfirmationEmailInput): RenderedEmail {
  const greeting = input.fullName?.trim() ? `Olá, ${input.fullName.trim()}!` : 'Olá!';
  const hours = input.expiresInHours ?? DEFAULT_EXPIRES_IN_HOURS;
  const subject = 'Confirme seu e-mail · Bolsa Monitor';

  const html = `<!DOCTYPE html>
<html lang="pt-BR">
  <head>
    <meta charset="utf-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <meta name="color-scheme" content="dark" />
    <title>${subject}</title>
  </head>
  <body style="margin:0;padding:0;background-color:${COLORS.canvas};">
    <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0"
      style="background-color:${COLORS.canvas};padding:32px 16px;">
      <tr>
        <td align="center">
          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0"
            style="max-width:560px;background-color:${COLORS.surface};border:1px solid ${COLORS.line};border-radius:12px;">

            <tr>
              <td style="padding:20px 24px;border-bottom:1px solid ${COLORS.line};">
                <table role="presentation" cellpadding="0" cellspacing="0" border="0">
                  <tr>
                    <td style="width:28px;height:28px;background-color:${COLORS.up};border-radius:8px;text-align:center;vertical-align:middle;font-family:Arial,sans-serif;font-size:14px;font-weight:bold;color:#04140E;">B</td>
                    <td style="padding-left:10px;font-family:Arial,sans-serif;font-size:14px;font-weight:bold;color:${COLORS.ink};">
                      Bolsa Monitor
                    </td>
                  </tr>
                </table>
              </td>
            </tr>

            <tr>
              <td style="padding:24px;">
                <h1 style="margin:0 0 10px;font-family:Arial,sans-serif;font-size:20px;line-height:1.3;color:${COLORS.ink};">
                  ${greeting}
                </h1>

                <p style="margin:0 0 20px;font-family:Arial,sans-serif;font-size:14px;line-height:1.6;color:${COLORS.inkMuted};">
                  Falta um passo para ativar sua conta no Bolsa Monitor: confirme que este
                  e-mail é seu.
                </p>

                <table role="presentation" cellpadding="0" cellspacing="0" border="0" style="margin:0 0 22px;">
                  <tr>
                    <td style="background-color:${COLORS.up};border-radius:9px;">
                      <a href="${input.confirmationUrl}"
                        style="display:inline-block;padding:13px 22px;font-family:Arial,sans-serif;font-size:14px;font-weight:bold;color:#04140E;text-decoration:none;">
                        Confirmar meu e-mail
                      </a>
                    </td>
                  </tr>
                </table>

                <p style="margin:0 0 8px;font-family:Arial,sans-serif;font-size:11px;text-transform:uppercase;letter-spacing:0.06em;color:${COLORS.inkFaint};">
                  Se o botão não abrir
                </p>
                <p style="margin:0 0 20px;font-family:Arial,sans-serif;font-size:12px;line-height:1.6;color:${COLORS.inkMuted};word-break:break-all;">
                  ${input.confirmationUrl}
                </p>

                <p style="margin:0;font-family:Arial,sans-serif;font-size:12px;line-height:1.6;color:${COLORS.inkFaint};">
                  O link vale por ${hours} horas. Se você não criou esta conta, ignore este
                  e-mail — nada será ativado sem a confirmação.
                </p>
              </td>
            </tr>

            <tr>
              <td style="padding:16px 24px;border-top:1px solid ${COLORS.line};">
                <p style="margin:0;font-family:Arial,sans-serif;font-size:11px;line-height:1.6;color:${COLORS.inkFaint};">
                  Bolsa Monitor · B3 e cripto em um só lugar. Este e-mail foi enviado porque
                  alguém usou este endereço no cadastro do site.
                </p>
              </td>
            </tr>

          </table>
        </td>
      </tr>
    </table>
  </body>
</html>`;

  const text = [
    greeting,
    '',
    'Falta um passo para ativar sua conta no Bolsa Monitor: confirme que este e-mail é seu.',
    '',
    `Confirme em: ${input.confirmationUrl}`,
    '',
    `O link vale por ${hours} horas. Se você não criou esta conta, ignore este e-mail.`
  ].join('\n');

  return { subject, html, text };
}

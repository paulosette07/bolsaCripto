import 'server-only';

import { isEmailConfigured, renderConfirmationEmail, sendEmail } from '@/lib/email';
import { resolveSiteUrl } from '@/lib/config/site-url';
import { createAdminClient } from '@/lib/supabase/admin';

/**
 * Envio do e-mail de confirmação de cadastro **pelo próprio app**.
 *
 * O caminho padrão do Supabase ( `signUp` com `emailRedirectTo` ) depende de duas
 * configurações do painel que não vivem no repositório:
 *
 *  1. *Site URL* — quando o `redirectTo` não está na lista de *Redirect URLs*,
 *     o GoTrue descarta a URL pedida e usa esta. Com o Site URL apontando para
 *     `http://localhost:3000` (o padrão de um projeto criado para desenvolver),
 *     todo link de confirmação enviado em produção abria a máquina do usuário;
 *  2. a lista de *Redirect URLs*, que precisa conter o domínio publicado.
 *
 * Aqui o problema some sem depender do painel: o token é gerado pela Admin API
 * (`generateLink`) e o link é montado com o domínio do **request**. O e-mail sai
 * pelo mesmo provedor dos alertas (Resend/SMTP) e aponta para `/auth/confirm`,
 * que troca o `token_hash` por uma sessão.
 *
 * Se faltar credencial (service role ou provedor de e-mail), quem chamou volta
 * para o fluxo antigo do Supabase — melhor um link possivelmente errado do que
 * um cadastro que não existe.
 */

export type ConfirmationOutcome =
  | { status: 'sent' }
  | { status: 'unavailable'; reason: string };

/**
 * Falha do caminho próprio — sempre registrada no log do servidor. Sem isso o
 * sintoma em produção seria "chegou o e-mail errado" e nada mais; com o aviso,
 * `vercel logs` mostra se faltou credencial, se o `generateLink` recusou ou se
 * o provedor de e-mail falhou.
 */
function unavailable(reason: string): ConfirmationOutcome {
  console.warn(`[signup] confirmação pelo app indisponível: ${reason}`);

  return { status: 'unavailable', reason };
}

export interface SignUpConfirmationInput {
  email: string;
  password: string;
  fullName: string | null;
}

const CONFIRM_PATH = '/auth/confirm';
const POST_CONFIRM_PATH = '/painel';

/** `true` quando dá para gerar o token e enviar o e-mail por conta própria. */
export function canSendOwnConfirmation(): boolean {
  return Boolean(process.env.SUPABASE_SERVICE_ROLE_KEY) && isEmailConfigured();
}

export async function sendSignUpConfirmation(
  input: SignUpConfirmationInput
): Promise<ConfirmationOutcome> {
  if (!canSendOwnConfirmation()) {
    return unavailable('Credenciais de e-mail ou de administração ausentes.');
  }

  let tokenHash: string | null = null;

  try {
    const admin = createAdminClient();
    const { data, error } = await admin.auth.admin.generateLink({
      type: 'signup',
      email: input.email,
      password: input.password,
      options: { data: { full_name: input.fullName } }
    });

    if (error) {
      return unavailable(error.message);
    }

    tokenHash = data?.properties?.hashed_token ?? null;
  } catch (error) {
    return unavailable(
      error instanceof Error ? error.message : 'Falha ao gerar o link de confirmação.'
    );
  }

  if (!tokenHash) {
    return unavailable('O Supabase não devolveu o token de confirmação.');
  }

  const query = new URLSearchParams({ token_hash: tokenHash, type: 'signup', next: POST_CONFIRM_PATH });
  const confirmationUrl = await resolveSiteUrl(`${CONFIRM_PATH}?${query.toString()}`);
  const { subject, html, text } = renderConfirmationEmail({
    fullName: input.fullName,
    confirmationUrl
  });

  try {
    await sendEmail({ to: input.email, subject, html, text });
  } catch (error) {
    return unavailable(
      error instanceof Error ? error.message : 'Falha ao enviar o e-mail de confirmação.'
    );
  }

  return { status: 'sent' };
}

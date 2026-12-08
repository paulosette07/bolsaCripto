import 'server-only';

import { createAdminClient } from '@/lib/supabase/admin';
import { createClient } from '@/lib/supabase/server';

/**
 * Criação de conta **sem confirmação por e-mail**.
 *
 * O cadastro não depende mais de o usuário abrir um link: a conta já nasce
 * confirmada e o Server Action faz o login em seguida. Isso resolve o sintoma
 * que motivou a mudança — o e-mail de confirmação simplesmente não chegava
 * (provedor sem domínio verificado, cota estourada, *Site URL* errado), e o
 * usuário ficava com uma conta que nunca podia ser ativada.
 *
 * Quem confirma de fato é a Admin API (`createUser` + `email_confirm: true`),
 * que exige `SUPABASE_SERVICE_ROLE_KEY`. Sem essa credencial o Supabase volta
 * ao comportamento padrão do painel: se o projeto tem "Confirm email" ligado,
 * `signUp` cria o usuário pendente e nenhuma sessão é devolvida — nesse caso a
 * criação falha de forma explícita, em vez de deixar uma conta inutilizável.
 */

export type AccountCreationOutcome =
  /** Conta criada e já confirmada — pode entrar imediatamente. */
  | { status: 'created' }
  /** E-mail já tem conta. */
  | { status: 'exists' }
  /** Nada foi criado; `message` já vem pronta para a tela. */
  | { status: 'failed'; message: string };

export interface AccountCreationInput {
  email: string;
  password: string;
  fullName: string | null;
}

const ALREADY_REGISTERED = /already registered|already been registered|email_exists|user already/i;
const PASSWORD_TOO_WEAK = /password should be at least (\d+)|weak password|password should contain/i;

function isAlreadyRegistered(message: string): boolean {
  return ALREADY_REGISTERED.test(message);
}

/** `true` quando dá para criar a conta já confirmada (precisa da service role). */
export function canCreateConfirmedAccount(): boolean {
  return Boolean(process.env.SUPABASE_SERVICE_ROLE_KEY?.trim());
}

/**
 * Conta que existe mas ficou presa na confirmação por e-mail (cadastro do fluxo
 * antigo): libera o e-mail dela para login.
 *
 * `generateLink` serve só para descobrir o id do usuário existente — o link
 * gerado é descartado. `updateUserById` marca o e-mail como confirmado. Falha
 * aqui não muda a resposta ao usuário: é uma segunda chance para uma conta
 * antiga, não parte do cadastro novo.
 */
async function confirmExistingAccount(
  admin: ReturnType<typeof createAdminClient>,
  email: string
): Promise<void> {
  try {
    const { data, error } = await admin.auth.admin.generateLink({ type: 'magiclink', email });
    const userId = data?.user?.id;

    if (error || !userId) {
      return;
    }

    const updated = await admin.auth.admin.updateUserById(userId, { email_confirm: true });

    if (updated.error) {
      console.warn(`[signup] conta existente não pôde ser liberada: ${updated.error.message}`);
    }
  } catch (error) {
    console.warn(
      `[signup] falha ao liberar conta existente: ${error instanceof Error ? error.message : 'erro desconhecido'}`
    );
  }
}

/**
 * Caminho preferido: Admin API cria o usuário com `email_confirm: true`, então
 * não existe token nem link — o e-mail só é usado como identificador.
 */
async function createWithAdminApi(input: AccountCreationInput): Promise<AccountCreationOutcome> {
  const admin = createAdminClient();

  const { error } = await admin.auth.admin.createUser({
    email: input.email,
    password: input.password,
    email_confirm: true,
    user_metadata: { full_name: input.fullName }
  });

  if (!error) {
    return { status: 'created' };
  }

  if (isAlreadyRegistered(error.message)) {
    await confirmExistingAccount(admin, input.email);

    return { status: 'exists' };
  }

  console.error(`[signup] Admin API recusou a criação da conta: ${error.message}`);

  return {
    status: 'failed',
    message: PASSWORD_TOO_WEAK.test(error.message)
      ? 'Senha fraca. Use letras, números e no mínimo 8 caracteres.'
      : 'Não foi possível criar a conta agora. Tente novamente em instantes.'
  };
}

/**
 * Caminho de reserva, para ambientes sem service role (dev local): usa o
 * `signUp` normal e só aceita o resultado quando o projeto já dispensa a
 * confirmação por e-mail — ou seja, quando a sessão volta preenchida.
 */
async function createWithSignUp(input: AccountCreationInput): Promise<AccountCreationOutcome> {
  const supabase = await createClient();

  const { data, error } = await supabase.auth.signUp({
    email: input.email,
    password: input.password,
    options: { data: { full_name: input.fullName } }
  });

  if (error) {
    if (isAlreadyRegistered(error.message)) {
      return { status: 'exists' };
    }

    console.error(`[signup] signUp recusou a criação da conta: ${error.message}`);

    return {
      status: 'failed',
      message: PASSWORD_TOO_WEAK.test(error.message)
        ? 'Senha fraca. Use letras, números e no mínimo 8 caracteres.'
        : 'Não foi possível criar a conta agora. Tente novamente em instantes.'
    };
  }

  if (data.session) {
    return { status: 'created' };
  }

  console.error(
    '[signup] conta criada pendente: o projeto exige confirmação de e-mail e não há SUPABASE_SERVICE_ROLE_KEY configurada.'
  );

  return {
    status: 'failed',
    message:
      'O cadastro está exigindo confirmação por e-mail e ela não pôde ser dispensada. Tente novamente mais tarde.'
  };
}

/** Cria a conta já liberada para login (sem e-mail de confirmação). */
export async function createConfirmedAccount(
  input: AccountCreationInput
): Promise<AccountCreationOutcome> {
  if (canCreateConfirmedAccount()) {
    return createWithAdminApi(input);
  }

  return createWithSignUp(input);
}

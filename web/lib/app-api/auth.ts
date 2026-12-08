import 'server-only';

import { createClient } from '@supabase/supabase-js';

import { publicEnv } from '@/lib/env';

/**
 * Login e renovação de sessão do **app Windows**.
 *
 * A release do desktop não carrega a URL nem a chave do Supabase: ela manda
 * e-mail/senha (ou o refresh token) para cá e recebe de volta apenas os tokens
 * da sessão **daquele usuário**. A chave do projeto continua morando só no
 * servidor, e a senha nunca é gravada em disco — só os tokens, cifrados com
 * DPAPI na máquina do próprio usuário.
 *
 * É o mesmo modelo de confiança que o site já usa: a senha passa pelo nosso
 * servidor (por TLS) e quem fala com o GoTrue é ele.
 */

/** Sessão devolvida ao desktop. Nomes em camelCase: é o contrato do app. */
export interface AppSession {
  accessToken: string;
  refreshToken: string;
  /** Instante de expiração do access token, em segundos Unix. */
  expiresAt: number;
  user: {
    id: string;
    email: string | null;
    fullName: string | null;
  };
}

export interface AuthFailure {
  error: string;
  /** `true` quando o bloqueio é só a confirmação de e-mail pendente. */
  emailNotConfirmed: boolean;
}

export type AuthResult = { ok: true; session: AppSession } | { ok: false; failure: AuthFailure };

/**
 * Só aparece para contas criadas pelo fluxo antigo de confirmação por e-mail.
 * A migração 0004 libera essas contas; se ainda acontecer, é caso de suporte.
 */
const EMAIL_NOT_CONFIRMED = 'Sua conta ainda não foi liberada. Fale com o suporte para ativar o acesso.';

/**
 * Cliente GoTrue sem persistência: uma instância por request, nada de sessão
 * compartilhada entre usuários no processo do servidor.
 */
function createAuthClient() {
  return createClient(publicEnv.supabaseUrl, publicEnv.supabaseAnonKey, {
    auth: {
      persistSession: false,
      autoRefreshToken: false,
      detectSessionInUrl: false
    }
  });
}

/** Converte a sessão do GoTrue no payload do desktop. `null` se vier incompleta. */
function toAppSession(session: {
  access_token?: string;
  refresh_token?: string;
  expires_at?: number | null;
  expires_in?: number | null;
  user: {
    id: string;
    email?: string | null;
    user_metadata?: Record<string, unknown> | null;
  };
} | null): AppSession | null {
  if (!session?.access_token || !session.refresh_token) {
    return null;
  }

  const expiresAt =
    typeof session.expires_at === 'number' && session.expires_at > 0
      ? session.expires_at
      : Math.floor(Date.now() / 1000) + (session.expires_in ?? 3600);

  const fullName = session.user.user_metadata?.full_name;

  return {
    accessToken: session.access_token,
    refreshToken: session.refresh_token,
    expiresAt,
    user: {
      id: session.user.id,
      email: session.user.email ?? null,
      fullName: typeof fullName === 'string' && fullName.trim().length > 0 ? fullName.trim() : null
    }
  };
}

function isEmailNotConfirmed(message: string): boolean {
  return (
    message.toLowerCase().includes('email not confirmed') ||
    message.toLowerCase().includes('email_not_confirmed')
  );
}

/** Traduz os erros do GoTrue em texto de tela (pt-BR). */
export function translateAuthError(message: string): AuthFailure {
  if (isEmailNotConfirmed(message)) {
    return { error: EMAIL_NOT_CONFIRMED, emailNotConfirmed: true };
  }

  const normalized = message.toLowerCase();

  if (normalized.includes('invalid login credentials')) {
    return { error: 'E-mail ou senha incorretos.', emailNotConfirmed: false };
  }

  if (normalized.includes('email rate limit exceeded') || normalized.includes('over_email_send_rate_limit')) {
    return { error: 'Muitas tentativas em pouco tempo. Aguarde alguns minutos.', emailNotConfirmed: false };
  }

  if (normalized.includes('user not found')) {
    return { error: 'Não existe conta com este e-mail.', emailNotConfirmed: false };
  }

  if (
    normalized.includes('invalid refresh token') ||
    normalized.includes('refresh token') ||
    normalized.includes('invalid_grant') ||
    normalized.includes('token has expired') ||
    normalized.includes('jwt expired')
  ) {
    return { error: 'Sua sessão expirou. Entre novamente.', emailNotConfirmed: false };
  }

  if (normalized.includes('signups not allowed') || normalized.includes('invalid email or password')) {
    return { error: 'E-mail ou senha incorretos.', emailNotConfirmed: false };
  }

  return { error: message, emailNotConfirmed: false };
}

export async function signIn(email: string, password: string): Promise<AuthResult> {
  if (publicEnv.supabaseUrl.length === 0 || publicEnv.supabaseAnonKey.length === 0) {
    return {
      ok: false,
      failure: {
        error: 'O servidor não está configurado para autenticar agora.',
        emailNotConfirmed: false
      }
    };
  }

  try {
    const client = createAuthClient();
    const { data, error } = await client.auth.signInWithPassword({
      email: email.trim(),
      password
    });

    if (error) {
      return { ok: false, failure: translateAuthError(error.message) };
    }

    const session = toAppSession(data.session);

    if (!session) {
      return {
        ok: false,
        failure: { error: 'Não foi possível iniciar a sessão.', emailNotConfirmed: false }
      };
    }

    return { ok: true, session };
  } catch (error) {
    return {
      ok: false,
      failure: {
        error: error instanceof Error
          ? `Falha ao conectar no servidor de autenticação: ${error.message}`
          : 'Falha ao conectar no servidor de autenticação.',
        emailNotConfirmed: false
      }
    };
  }
}

export async function refresh(refreshToken: string): Promise<AuthResult> {
  if (publicEnv.supabaseUrl.length === 0 || publicEnv.supabaseAnonKey.length === 0) {
    return {
      ok: false,
      failure: {
        error: 'O servidor não está configurado para autenticar agora.',
        emailNotConfirmed: false
      }
    };
  }

  try {
    const client = createAuthClient();
    const { data, error } = await client.auth.refreshSession({ refresh_token: refreshToken });

    if (error) {
      return { ok: false, failure: translateAuthError(error.message) };
    }

    const session = toAppSession(data.session);

    if (!session) {
      return {
        ok: false,
        failure: { error: 'Sua sessão expirou. Entre novamente.', emailNotConfirmed: false }
      };
    }

    return { ok: true, session };
  } catch (error) {
    return {
      ok: false,
      failure: {
        error: error instanceof Error
          ? `Falha ao conectar no servidor de autenticação: ${error.message}`
          : 'Falha ao conectar no servidor de autenticação.',
        emailNotConfirmed: false
      }
    };
  }
}

/**
 * Revoga a sessão no GoTrue. Silencioso: o cliente já descartou os tokens.
 *
 * Chamada direta a `POST /auth/v1/logout` — o SDK só sabe encerrar a sessão
 * local da instância, e aqui o token é de outro processo. Não usa service role:
 * o próprio usuário encerra a própria sessão.
 */
export async function revoke(accessToken: string): Promise<void> {
  if (publicEnv.supabaseUrl.length === 0 || publicEnv.supabaseAnonKey.length === 0) {
    return;
  }

  try {
    await fetch(`${publicEnv.supabaseUrl}/auth/v1/logout`, {
      method: 'POST',
      headers: {
        apikey: publicEnv.supabaseAnonKey,
        authorization: `Bearer ${accessToken}`,
        'content-type': 'application/json'
      },
      body: '{}',
      cache: 'no-store'
    });
  } catch {
    // Sair localmente é o que importa; o token remoto expira sozinho.
  }
}

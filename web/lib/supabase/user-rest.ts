import 'server-only';

import { publicEnv } from '@/lib/env';

/**
 * Acesso às tabelas do usuário **com o token dele** (`Authorization: Bearer`).
 *
 * É a alternativa a abrir o Supabase no cliente: o app Windows nunca recebe a
 * URL nem a chave do projeto, mas as consultas continuam submetidas à RLS, que
 * enxerga o usuário do token (`auth.uid()`). Ou seja: ganhamos "sem chave no
 * cliente" sem perder a barreira do banco — nada aqui usa `service_role`.
 *
 * PostgREST é chamado direto com `fetch` de propósito. O SDK é ótimo quando há
 * uma sessão persistida; aqui cada request carrega um token diferente e uma
 * chamada HTTP explícita é mais fácil de auditar do que a configuração de
 * headers do SDK.
 */

export type UserRestMethod = 'GET' | 'POST' | 'PATCH' | 'DELETE';

export interface UserRestOptions {
  method?: UserRestMethod;
  /** Query string já montada, começando com `?` (ex.: `?select=*&user_id=eq.<id>`). */
  query?: string;
  body?: unknown;
  /** Sobrescreve o `Prefer` padrão (`return=representation`). */
  prefer?: string;
}

/** Falha do PostgREST já com o status HTTP, para a rota decidir o código. */
export class UserRestError extends Error {
  readonly status: number;

  constructor(message: string, status: number) {
    super(message);
    this.name = 'UserRestError';
    this.status = status;
  }
}

interface PostgrestErrorBody {
  message?: unknown;
  details?: unknown;
  hint?: unknown;
  code?: unknown;
}

function readErrorMessage(raw: string, status: number): string {
  if (raw.trim().length === 0) {
    return `O banco respondeu HTTP ${status}.`;
  }

  try {
    const parsed = JSON.parse(raw) as PostgrestErrorBody;

    if (typeof parsed.message === 'string' && parsed.message.length > 0) {
      return parsed.message;
    }
  } catch {
    // Corpo não-JSON: devolve o texto cru (truncado) para não esconder a causa.
  }

  return raw.slice(0, 200);
}

/**
 * Executa a chamada e devolve o JSON tipado. `null` quando a resposta não tem
 * corpo (ex.: DELETE).
 */
export async function userRest<T>(
  accessToken: string,
  table: string,
  options: UserRestOptions = {}
): Promise<T> {
  if (publicEnv.supabaseUrl.length === 0 || publicEnv.supabaseAnonKey.length === 0) {
    throw new UserRestError('O servidor não está configurado para acessar os dados.', 500);
  }

  const url = `${publicEnv.supabaseUrl}/rest/v1/${table}${options.query ?? ''}`;
  const method = options.method ?? 'GET';

  let response: Response;

  try {
    response = await fetch(url, {
      method,
      headers: {
        apikey: publicEnv.supabaseAnonKey,
        authorization: `Bearer ${accessToken}`,
        'content-type': 'application/json',
        accept: 'application/json',
        prefer: options.prefer ?? 'return=representation'
      },
      body: method === 'GET' || options.body === undefined ? undefined : JSON.stringify(options.body),
      cache: 'no-store'
    });
  } catch (error) {
    throw new UserRestError(
      error instanceof Error
        ? `Falha ao falar com o banco: ${error.message}`
        : 'Falha ao falar com o banco.',
      502
    );
  }

  const raw = await response.text();

  if (!response.ok) {
    throw new UserRestError(readErrorMessage(raw, response.status), response.status);
  }

  if (raw.trim().length === 0) {
    return null as T;
  }

  try {
    return JSON.parse(raw) as T;
  } catch {
    throw new UserRestError('O banco devolveu uma resposta inesperada.', 502);
  }
}

/** `?select=*&user_id=eq.<uuid>` — o filtro é redundante com a RLS, de propósito. */
export function ownRowsQuery(userId: string, extra = ''): string {
  return `?select=*&user_id=eq.${encodeURIComponent(userId)}${extra}`;
}

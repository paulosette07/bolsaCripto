/**
 * Leitura e validação dos corpos de `/api/app/auth/*`.
 *
 * Fica separado das rotas para poder ser testado sem HTTP: o desktop depende
 * deste formato, e um campo renomeado por acidente só apareceria em produção.
 */

export interface SignInInput {
  email: string;
  password: string;
}

export interface RefreshInput {
  refreshToken: string;
}

/** Teto de tamanho: senha maior que isso é tentativa de abuso, não usuário. */
const MAX_PASSWORD_LENGTH = 200;
const MAX_EMAIL_LENGTH = 320;
const MAX_TOKEN_LENGTH = 4096;

function readString(source: unknown, key: string): string | null {
  if (typeof source !== 'object' || source === null) {
    return null;
  }

  const value = (source as Record<string, unknown>)[key];

  return typeof value === 'string' && value.trim().length > 0 ? value : null;
}

/** `{ email, password }` ou `null` quando falta/estoura algum campo. */
export function parseSignInBody(payload: unknown): SignInInput | null {
  const email = readString(payload, 'email');
  const password = readString(payload, 'password');

  if (!email || !password) {
    return null;
  }

  if (email.length > MAX_EMAIL_LENGTH || password.length > MAX_PASSWORD_LENGTH) {
    return null;
  }

  // A senha NÃO é aparada: espaço faz parte da senha do usuário.
  return { email: email.trim(), password };
}

/** `{ refreshToken }` ou `null` quando ausente/inválido. */
export function parseRefreshBody(payload: unknown): RefreshInput | null {
  const refreshToken = readString(payload, 'refreshToken');

  if (!refreshToken || refreshToken.length > MAX_TOKEN_LENGTH) {
    return null;
  }

  return { refreshToken: refreshToken.trim() };
}

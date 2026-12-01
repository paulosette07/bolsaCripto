import { NextResponse } from 'next/server';

import { UserRestError } from '@/lib/supabase/user-rest';

/**
 * Converte a falha do PostgREST na resposta que o desktop espera.
 *
 * O app mostra a mensagem de `{ error }` direto na tela, então ela precisa vir
 * em português e sem jargão do banco. Status preservado quando faz diferença
 * para o cliente (400 de validação, 401 de sessão, 409 de duplicata); o resto
 * vira 502 — é falha do servidor, não do pedido.
 */
export function restFailureResponse(error: unknown): NextResponse {
  if (error instanceof UserRestError) {
    if (error.status === 400 || error.status === 409) {
      return NextResponse.json({ error: error.message }, { status: error.status });
    }

    if (error.status === 401 || error.status === 403) {
      return NextResponse.json(
        { error: 'Sua sessão expirou. Entre novamente.' },
        { status: 401 }
      );
    }

    return NextResponse.json({ error: error.message }, { status: 502 });
  }

  const message = error instanceof Error ? error.message : 'Não foi possível concluir a operação.';

  return NextResponse.json({ error: message }, { status: 502 });
}

/** Chave única violada (`23505`): o app traduz em texto próprio. */
export function isDuplicate(error: unknown): boolean {
  return error instanceof UserRestError && error.status === 409;
}

import { NextResponse } from 'next/server';

import { restFailureResponse } from '@/lib/app-api/respond';
import { getSessionFromBearer, unauthorizedResponse } from '@/lib/auth/bearer';
import { ownRowsQuery, userRest } from '@/lib/supabase/user-rest';
import type { FavoriteRow } from '@/lib/types/database';

/**
 * GET /api/app/favorites → { favorites: FavoriteRow[] }
 *
 * Lista os favoritos do usuário do token. O toggle (ligar/desligar, com o teto
 * de 12) vive em `/api/app/favorites/toggle`, porque ele precisa ler antes de
 * escrever e essa decisão é do servidor.
 */
export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

export async function GET(request: Request) {
  const session = await getSessionFromBearer(request);

  if (!session) {
    return unauthorizedResponse();
  }

  try {
    const rows = await userRest<FavoriteRow[]>(session.token, 'favorites', {
      query: ownRowsQuery(session.id, '&order=created_at.asc')
    });

    return NextResponse.json({ favorites: rows ?? [] });
  } catch (error) {
    return restFailureResponse(error);
  }
}

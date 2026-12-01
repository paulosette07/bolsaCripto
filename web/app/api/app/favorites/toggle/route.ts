import { NextResponse } from 'next/server';

import { readJsonBody } from '@/lib/app-api/parse';
import { restFailureResponse } from '@/lib/app-api/respond';
import { parseAssetPayload } from '@/lib/app-api/write-request';
import { getSessionFromBearer, unauthorizedResponse } from '@/lib/auth/bearer';
import { MAX_FAVORITES } from '@/lib/favorites';
import { ownRowsQuery, userRest } from '@/lib/supabase/user-rest';
import type { FavoriteRow } from '@/lib/types/database';

/**
 * POST /api/app/favorites/toggle
 * Body:  { ticker, assetType, cryptoId }
 * Saída: { favorited: boolean }
 *
 * Liga/desliga o favorito e devolve o estado final. A decisão fica no servidor
 * de propósito: o cliente não precisa (nem deve) conhecer o teto de 12 para
 * não estourá-lo; aqui a contagem é feita imediatamente antes do insert.
 *
 * A comparação usa a mesma chave da unique do banco (`user_id, ticker,
 * asset_type`), então duas abas do app não criam favorito duplicado.
 */
export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

export async function POST(request: Request) {
  const session = await getSessionFromBearer(request);

  if (!session) {
    return unauthorizedResponse();
  }

  const payload = await readJsonBody(request);
  const asset = parseAssetPayload(payload);

  if (!asset) {
    return NextResponse.json(
      { error: 'Envie { ticker, assetType, cryptoId }.' },
      { status: 400 }
    );
  }

  try {
    const existing = await userRest<FavoriteRow[]>(session.token, 'favorites', {
      query: ownRowsQuery(
        session.id,
        `&ticker=eq.${encodeURIComponent(asset.ticker)}&asset_type=eq.${asset.assetType}`
      )
    });

    const current = existing?.[0];

    if (current) {
      await userRest<FavoriteRow[]>(session.token, 'favorites', {
        method: 'DELETE',
        query: ownRowsQuery(session.id, `&id=eq.${current.id}`)
      });

      return NextResponse.json({ favorited: false });
    }

    const all = await userRest<FavoriteRow[]>(session.token, 'favorites', {
      query: ownRowsQuery(session.id)
    });

    if ((all?.length ?? 0) >= MAX_FAVORITES) {
      return NextResponse.json(
        { error: `Limite de ${MAX_FAVORITES} favoritos. Remova um para adicionar outro.` },
        { status: 409 }
      );
    }

    await userRest<FavoriteRow[]>(session.token, 'favorites', {
      method: 'POST',
      body: {
        user_id: session.id,
        ticker: asset.ticker,
        asset_type: asset.assetType,
        crypto_id: asset.cryptoId
      }
    });

    return NextResponse.json({ favorited: true });
  } catch (error) {
    return restFailureResponse(error);
  }
}

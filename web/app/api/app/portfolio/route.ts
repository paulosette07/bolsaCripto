import { NextResponse } from 'next/server';

import { readJsonBody } from '@/lib/app-api/parse';
import { isDuplicate, restFailureResponse } from '@/lib/app-api/respond';
import {
  parseAssetPayload,
  parseNotes,
  parseOptionalNonNegativeNumber,
  parsePositiveNumber
} from '@/lib/app-api/write-request';
import { getSessionFromBearer, unauthorizedResponse } from '@/lib/auth/bearer';
import { ownRowsQuery, userRest } from '@/lib/supabase/user-rest';
import type { PortfolioRow } from '@/lib/types/database';

/**
 * GET  /api/app/portfolio          → { positions: PortfolioRow[] }
 * POST /api/app/portfolio          → { position: PortfolioRow }
 *
 * A carteira do app Windows. Antes o desktop ia direto ao Supabase com a chave
 * anon no instalador; agora ele pede aqui, e é esta rota que fala com o banco
 * usando **o token do usuário** (a RLS continua valendo, `auth.uid()` é ele).
 *
 * `user_id` vai explícito no filtro e no insert mesmo com RLS ativa: se uma
 * política for afrouxada por engano, ninguém vê a carteira de outra conta.
 */
export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

export async function GET(request: Request) {
  const session = await getSessionFromBearer(request);

  if (!session) {
    return unauthorizedResponse();
  }

  try {
    const rows = await userRest<PortfolioRow[]>(session.token, 'portfolio', {
      query: ownRowsQuery(session.id, '&order=created_at.asc')
    });

    return NextResponse.json({ positions: rows ?? [] });
  } catch (error) {
    return restFailureResponse(error);
  }
}

export async function POST(request: Request) {
  const session = await getSessionFromBearer(request);

  if (!session) {
    return unauthorizedResponse();
  }

  const payload = await readJsonBody(request);
  const asset = parseAssetPayload(payload);

  if (!asset || typeof payload !== 'object' || payload === null) {
    return NextResponse.json(
      { error: 'Envie { ticker, assetType, cryptoId, quantity, avgPrice, notes }.' },
      { status: 400 }
    );
  }

  const quantity = parsePositiveNumber((payload as { quantity?: unknown }).quantity);

  if (quantity === null) {
    return NextResponse.json({ error: 'Informe uma quantidade maior que zero.' }, { status: 400 });
  }

  const avgPrice = parseOptionalNonNegativeNumber((payload as { avgPrice?: unknown }).avgPrice);

  if (!avgPrice.ok) {
    return NextResponse.json({ error: 'Preço médio não pode ser negativo.' }, { status: 400 });
  }

  try {
    const rows = await userRest<PortfolioRow[]>(session.token, 'portfolio', {
      method: 'POST',
      body: {
        user_id: session.id,
        ticker: asset.ticker,
        asset_type: asset.assetType,
        crypto_id: asset.cryptoId,
        quantity,
        avg_price: avgPrice.value,
        notes: parseNotes((payload as { notes?: unknown }).notes)
      }
    });

    const position = rows?.[0];

    if (!position) {
      return NextResponse.json({ error: 'O banco não confirmou a posição.' }, { status: 502 });
    }

    return NextResponse.json({ position });
  } catch (error) {
    if (isDuplicate(error)) {
      return NextResponse.json(
        { error: 'Você já tem esse ativo na carteira. Edite a posição existente.' },
        { status: 409 }
      );
    }

    return restFailureResponse(error);
  }
}

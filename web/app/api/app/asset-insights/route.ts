import { NextResponse } from 'next/server';

import { getUserFromBearer, unauthorizedResponse } from '@/lib/auth/bearer';
import { getAssetInsights } from '@/lib/market/insights';
import { currencyForAsset, isAssetType, parseCurrency } from '@/lib/market/types';

/**
 * GET /api/app/asset-insights?ticker=PETR4&type=stock&name=Petrobras&price=38.42&currency=BRL&cryptoId=bitcoin
 * Header: Authorization: Bearer <supabase access_token>
 * Saída:  AssetInsights (fundamentos/tokenomics, consenso/sentimento e notícias do ativo)
 *
 * Mantém a arquitetura hosted do app Windows: nenhuma chave ou chamada direta a
 * provedor externo fica no cliente distribuído.
 */
export const runtime = 'nodejs';
export const dynamic = 'force-dynamic';

export async function GET(request: Request) {
  const user = await getUserFromBearer(request);

  if (!user) {
    return unauthorizedResponse();
  }

  const { searchParams } = new URL(request.url);
  const ticker = (searchParams.get('ticker') ?? '').trim().toUpperCase();
  const rawType = searchParams.get('type') ?? 'stock';

  if (ticker.length === 0 || !isAssetType(rawType)) {
    return NextResponse.json(
      { error: 'Informe ?ticker=PETR4&type=stock (ou crypto).' },
      { status: 400 }
    );
  }

  const cryptoId = searchParams.get('cryptoId')?.trim() || null;
  const name = searchParams.get('name')?.trim() || null;
  const currency = currencyForAsset(rawType, parseCurrency(searchParams.get('currency'), 'BRL'));
  const rawPrice = Number(searchParams.get('price'));
  const currentPrice = Number.isFinite(rawPrice) && rawPrice > 0 ? rawPrice : null;

  const insights = await getAssetInsights(
    { ticker, assetType: rawType, cryptoId },
    { currency, currentPrice, assetName: name }
  );

  return NextResponse.json(insights);
}

import { NextResponse } from 'next/server';

import { getUserFromBearer, unauthorizedResponse } from '@/lib/auth/bearer';
import { getDividendMetrics } from '@/lib/market/fundamentals';

/**
 * GET /api/app/dividends?ticker=PETR4&price=38.42
 * Header: Authorization: Bearer <supabase access_token>
 * Saída:  DividendMetrics (ver `web/lib/market/fundamentals.ts`)
 *
 * Existe pelo mesmo motivo de `/api/app/quotes`: a release do app Windows não
 * consulta provedor nenhum, e proventos vêm do Yahoo (`chart?events=div`). Quem
 * fala com o Yahoo é este servidor.
 *
 * `price` é o preço em reais que o cliente já tem em mãos. O dividend yield é
 * calculado sobre ele; sem o parâmetro a resposta volta com `dividendYield:null`
 * em vez de inventar um preço.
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

  if (ticker.length === 0) {
    return NextResponse.json({ error: 'Informe ?ticker=PETR4.' }, { status: 400 });
  }

  const rawPrice = Number(searchParams.get('price'));
  const price = Number.isFinite(rawPrice) && rawPrice > 0 ? rawPrice : null;

  const metrics = await getDividendMetrics(ticker, price);

  if (!metrics) {
    return NextResponse.json(
      { error: 'Não foi possível carregar os proventos deste ativo agora.' },
      { status: 502 }
    );
  }

  return NextResponse.json(metrics);
}

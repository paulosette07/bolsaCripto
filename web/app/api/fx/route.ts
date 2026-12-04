import { NextResponse } from 'next/server';

import { getUsdBrlRate } from '@/lib/market/fx';
import { toFxSnapshot } from '@/lib/market/fx-snapshot';

/**
 * GET /api/fx
 * Resposta: { rate, changePercent, referenceDate, source, fetchedAt }
 *
 * Público de propósito: é a cotação do dólar comercial, dado de mercado que
 * qualquer cliente (a faixa fixa do topo, o app Windows antes mesmo do login)
 * precisa para exibir o número. Nada de dado de usuário aqui.
 *
 * A resposta fica 1 minuto no CDN (`s-maxage`), bem abaixo da cadência de 5
 * minutos dos clientes. Antes era `s-maxage=240` com `stale-while-revalidate=300`:
 * como a faixa do desktop também guardava 5 minutos, a rodada automática podia
 * receber exatamente a cópia anterior e o número parecia congelado. O consumo no
 * Banco Central continua protegido — é o `fetch` do BCB que carrega o cache de 4
 * minutos, não a resposta HTTP.
 *
 * Falha das duas fontes responde 200 com `rate: null` — o cliente mostra "—"
 * em vez de tratar como erro de tela.
 */

export const revalidate = 60;

export async function GET() {
  const snapshot = toFxSnapshot(await getUsdBrlRate());

  return NextResponse.json(snapshot, {
    headers: {
      // CDN da Vercel: 30 s no browser, 60 s no edge e no máximo 1 min de
      // conteúdo velho enquanto revalida — sempre menos que a próxima rodada.
      'cache-control': 'public, max-age=30, s-maxage=60, stale-while-revalidate=60'
    }
  });
}

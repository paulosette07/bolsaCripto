import {
  Activity,
  Building2,
  Coins,
  ExternalLink,
  Gauge,
  Newspaper,
  Target,
  Users
} from 'lucide-react';

import { Card, CardHeader } from '@/components/ui/card';
import {
  formatCurrencyCompact,
  formatInteger,
  formatIsoDate,
  formatNewsTime,
  formatPercent,
  formatPlainPercent,
  formatPrice
} from '@/lib/format';
import {
  recommendationLabel,
  recommendationTone,
  type AnalystConsensus,
  type AssetInsights,
  type AssetNewsItem,
  type CryptoInsights,
  type StockFundamentals
} from '@/lib/market/insights-types';
import type { Currency } from '@/lib/market/types';

interface AssetInsightsSectionProps {
  insights: AssetInsights;
  currentPrice: number;
  /** Dividend yield calculado dos últimos 12m, usado como fallback para ações/FIIs. */
  fallbackDividendYield?: number | null;
}

function formatRatio(value: number | null | undefined, suffix = ''): string {
  if (value === null || value === undefined || !Number.isFinite(value)) {
    return '—';
  }

  return `${new Intl.NumberFormat('pt-BR', {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2
  }).format(value)}${suffix}`;
}

function formatCompactNumber(value: number | null | undefined): string {
  if (value === null || value === undefined || !Number.isFinite(value)) {
    return '—';
  }

  return new Intl.NumberFormat('pt-BR', {
    notation: 'compact',
    maximumFractionDigits: 2
  }).format(value);
}

function MetricBox({
  label,
  value,
  hint,
  tone = 'default'
}: {
  label: string;
  value: string;
  hint?: string;
  tone?: 'default' | 'up' | 'down' | 'warn';
}) {
  const toneClass =
    tone === 'up'
      ? 'text-up'
      : tone === 'down'
        ? 'text-down'
        : tone === 'warn'
          ? 'text-warn'
          : 'text-ink';

  return (
    <div className="rounded-[8px] border border-line bg-canvas px-3 py-2.5">
      <p className="text-[10px] font-medium uppercase tracking-wider text-ink-faint">{label}</p>
      <p className={`numeric mt-1 text-sm font-semibold ${toneClass}`}>{value}</p>
      {hint ? <p className="numeric mt-0.5 text-[11px] text-ink-faint">{hint}</p> : null}
    </div>
  );
}

function StockFundamentalsCard({
  stock,
  currentPrice,
  currency,
  fallbackDividendYield
}: {
  stock: StockFundamentals;
  currentPrice: number;
  currency: Currency;
  fallbackDividendYield?: number | null;
}) {
  const effectiveYield = stock.dividendYield ?? fallbackDividendYield ?? null;

  const items: { label: string; value: string; hint?: string; tone?: 'default' | 'up' | 'down' | 'warn' }[] = [];

  if (effectiveYield !== null) {
    items.push({
      label: 'Dividend Yield',
      value: formatPlainPercent(effectiveYield),
      hint: 'rendimento anual',
      tone: 'up'
    });
  }
  if (stock.marketCap !== null) {
    items.push({
      label: 'Valor de mercado',
      value: formatCurrencyCompact(stock.marketCap, currency),
      hint: 'market cap'
    });
  }
  if (stock.peRatio !== null) {
    items.push({
      label: 'P/L',
      value: `${formatRatio(stock.peRatio)}x`,
      hint: 'preço / lucro'
    });
  }
  if (stock.priceToBook !== null) {
    items.push({
      label: 'P/VP',
      value: `${formatRatio(stock.priceToBook)}x`,
      hint: 'preço / valor patrim.'
    });
  }
  if (stock.roe !== null) {
    items.push({
      label: 'ROE',
      value: formatPlainPercent(stock.roe),
      hint: 'retorno sobre PL',
      tone: stock.roe >= 15 ? 'up' : stock.roe < 0 ? 'down' : 'default'
    });
  }
  if (stock.profitMargin !== null) {
    items.push({
      label: 'Margem líquida',
      value: formatPlainPercent(stock.profitMargin),
      hint: 'lucro sobre receita',
      tone: stock.profitMargin >= 10 ? 'up' : stock.profitMargin < 0 ? 'down' : 'default'
    });
  }
  if (stock.payoutRatio !== null) {
    items.push({
      label: 'Payout',
      value: formatPlainPercent(stock.payoutRatio),
      hint: 'lucro distribuído'
    });
  }
  if (stock.evToEbitda !== null) {
    items.push({
      label: 'EV / EBITDA',
      value: `${formatRatio(stock.evToEbitda)}x`,
      hint: 'múltiplo operacional'
    });
  }
  if (stock.eps !== null) {
    items.push({
      label: 'LPA',
      value: formatPrice(stock.eps, currency),
      hint: 'lucro por ação'
    });
  }
  if (stock.revenueGrowth !== null) {
    items.push({
      label: 'Cresc. receita',
      value: formatPercent(stock.revenueGrowth),
      hint: 'variação anual',
      tone: stock.revenueGrowth > 0 ? 'up' : stock.revenueGrowth < 0 ? 'down' : 'default'
    });
  }
  if (stock.beta !== null) {
    items.push({
      label: 'Beta',
      value: formatRatio(stock.beta),
      hint: 'volatilidade vs mercado'
    });
  }
  if (stock.volume !== null) {
    items.push({
      label: 'Volume do dia',
      value: formatCompactNumber(stock.volume),
      hint: 'papéis negociados'
    });
  }

  const has52w =
    stock.fiftyTwoWeekLow !== null &&
    stock.fiftyTwoWeekHigh !== null &&
    stock.fiftyTwoWeekHigh > stock.fiftyTwoWeekLow;

  const position52w = has52w
    ? Math.max(
        0,
        Math.min(
          100,
          ((currentPrice - stock.fiftyTwoWeekLow!) /
            (stock.fiftyTwoWeekHigh! - stock.fiftyTwoWeekLow!)) *
            100
        )
      )
    : null;

  if (items.length === 0 && !has52w) {
    return null;
  }

  return (
    <Card>
      <CardHeader
        title="Indicadores fundamentalistas"
        description="Múltiplos, rentabilidade e faixa de preço das últimas 52 semanas"
        action={<Activity className="size-4 text-ink-faint" aria-hidden="true" />}
      />

      <div className="space-y-4 p-4 sm:p-5">
        {items.length > 0 ? (
          <div className="grid grid-cols-2 gap-2.5 sm:grid-cols-3 lg:grid-cols-4">
            {items.map((item) => (
              <MetricBox
                key={item.label}
                label={item.label}
                value={item.value}
                hint={item.hint}
                tone={item.tone}
              />
            ))}
          </div>
        ) : null}

        {has52w && position52w !== null ? (
          <div className="rounded-[8px] border border-line bg-canvas p-3">
            <div className="flex items-center justify-between text-[11px]">
              <span className="text-ink-faint">Faixa de 52 semanas</span>
              <span className="numeric text-ink-muted">
                Atual: <strong className="text-ink">{formatPrice(currentPrice, currency)}</strong>
              </span>
            </div>

            <div className="relative mt-2.5 h-2 rounded-full bg-surface-3">
              <div
                className="h-full rounded-full bg-up/60"
                style={{ width: `${position52w.toFixed(1)}%` }}
              />
              <span
                className="absolute top-1/2 size-3 -translate-x-1/2 -translate-y-1/2 rounded-full border-2 border-canvas bg-ink"
                style={{ left: `${position52w.toFixed(1)}%` }}
              />
            </div>

            <div className="mt-2 flex items-center justify-between text-[11px]">
              <span className="numeric text-down">
                Mín. {formatPrice(stock.fiftyTwoWeekLow, currency)}
              </span>
              <span className="numeric text-up">
                Máx. {formatPrice(stock.fiftyTwoWeekHigh, currency)}
              </span>
            </div>
          </div>
        ) : null}
      </div>
    </Card>
  );
}

function AnalystConsensusCard({
  analysts,
  currentPrice,
  currency
}: {
  analysts: AnalystConsensus;
  currentPrice: number;
  currency: Currency;
}) {
  const tone = recommendationTone(analysts.recommendationKey);
  const badgeClass =
    tone === 'up'
      ? 'border-up/40 bg-up/15 text-up'
      : tone === 'down'
        ? 'border-down/40 bg-down/15 text-down'
        : tone === 'warn'
          ? 'border-warn/40 bg-warn/15 text-warn'
          : 'border-line bg-surface-3 text-ink-muted';

  const totalVotes =
    analysts.strongBuy + analysts.buy + analysts.hold + analysts.sell + analysts.strongSell;

  const hasTargetRange =
    analysts.targetLow !== null &&
    analysts.targetHigh !== null &&
    analysts.targetHigh > analysts.targetLow;

  const currentMarker = hasTargetRange
    ? Math.max(
        0,
        Math.min(
          100,
          ((currentPrice - analysts.targetLow!) / (analysts.targetHigh! - analysts.targetLow!)) *
            100
        )
      )
    : null;

  const meanMarker =
    hasTargetRange && analysts.targetMean !== null
      ? Math.max(
          0,
          Math.min(
            100,
            ((analysts.targetMean - analysts.targetLow!) /
              (analysts.targetHigh! - analysts.targetLow!)) *
              100
          )
        )
      : null;

  return (
    <Card>
      <CardHeader
        title="Consenso de especialistas"
        description={
          analysts.analystCount
            ? `Estimativas compiladas de ${analysts.analystCount} analistas de mercado`
            : 'Estimativas de analistas de mercado'
        }
        action={
          <span
            className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-xs font-semibold ${badgeClass}`}
          >
            <Target className="size-3.5" aria-hidden="true" />
            {recommendationLabel(analysts.recommendationKey)}
          </span>
        }
      />

      <div className="space-y-4 p-4 sm:p-5">
        {analysts.targetMean !== null ? (
          <div className="space-y-3">
            <div className="grid grid-cols-1 gap-2.5 sm:grid-cols-3">
              <MetricBox
                label="Alvo mínimo"
                value={formatPrice(analysts.targetLow, currency)}
                hint="cenário conservador"
              />
              <MetricBox
                label="Preço-alvo médio"
                value={formatPrice(analysts.targetMean, currency)}
                hint={
                  analysts.upsidePercent !== null
                    ? `${formatPercent(analysts.upsidePercent)} sobre o preço atual`
                    : 'consenso de mercado'
                }
                tone={
                  analysts.upsidePercent !== null
                    ? analysts.upsidePercent >= 0
                      ? 'up'
                      : 'down'
                    : 'default'
                }
              />
              <MetricBox
                label="Alvo máximo"
                value={formatPrice(analysts.targetHigh, currency)}
                hint="cenário otimista"
              />
            </div>

            {hasTargetRange && currentMarker !== null ? (
              <div className="rounded-[8px] border border-line bg-canvas p-3">
                <div className="flex flex-wrap items-center justify-between gap-2 text-[11px] text-ink-faint">
                  <span>Preço atual vs. faixa dos analistas</span>
                  <span className="numeric text-ink-muted">
                    Atual {formatPrice(currentPrice, currency)}
                    {analysts.recommendationMean !== null
                      ? ` · Nota ${formatRatio(analysts.recommendationMean)} / 5`
                      : ''}
                  </span>
                </div>

                <div className="relative mt-3 h-2 rounded-full bg-surface-3">
                  {meanMarker !== null ? (
                    <span
                      title="Preço-alvo médio"
                      className="absolute top-1/2 h-3.5 w-1 -translate-x-1/2 -translate-y-1/2 rounded-full bg-up"
                      style={{ left: `${meanMarker.toFixed(1)}%` }}
                    />
                  ) : null}
                  <span
                    title="Preço atual"
                    className="absolute top-1/2 size-3 -translate-x-1/2 -translate-y-1/2 rounded-full border-2 border-canvas bg-ink"
                    style={{ left: `${currentMarker.toFixed(1)}%` }}
                  />
                </div>

                <div className="mt-2 flex items-center justify-between text-[10px] text-ink-faint">
                  <span className="numeric">{formatPrice(analysts.targetLow, currency)}</span>
                  <span className="text-up">barra verde = alvo médio · ponto branco = atual</span>
                  <span className="numeric">{formatPrice(analysts.targetHigh, currency)}</span>
                </div>
              </div>
            ) : null}
          </div>
        ) : null}

        {totalVotes > 0 ? (
          <div className="rounded-[8px] border border-line bg-canvas p-3">
            <div className="flex items-center justify-between text-[11px]">
              <span className="font-medium text-ink-muted">Distribuição das recomendações</span>
              <span className="numeric text-ink-faint">{totalVotes} votos</span>
            </div>

            <div className="mt-2 flex h-2.5 w-full overflow-hidden rounded-full bg-surface-3">
              {analysts.strongBuy > 0 ? (
                <div
                  className="bg-emerald-500"
                  style={{ width: `${(analysts.strongBuy / totalVotes) * 100}%` }}
                />
              ) : null}
              {analysts.buy > 0 ? (
                <div
                  className="bg-emerald-400/75"
                  style={{ width: `${(analysts.buy / totalVotes) * 100}%` }}
                />
              ) : null}
              {analysts.hold > 0 ? (
                <div
                  className="bg-amber-400/80"
                  style={{ width: `${(analysts.hold / totalVotes) * 100}%` }}
                />
              ) : null}
              {analysts.sell > 0 ? (
                <div
                  className="bg-rose-400/80"
                  style={{ width: `${(analysts.sell / totalVotes) * 100}%` }}
                />
              ) : null}
              {analysts.strongSell > 0 ? (
                <div
                  className="bg-red-500"
                  style={{ width: `${(analysts.strongSell / totalVotes) * 100}%` }}
                />
              ) : null}
            </div>

            <div className="mt-2.5 flex flex-wrap gap-x-4 gap-y-1 text-[11px] text-ink-muted">
              <span className="inline-flex items-center gap-1.5">
                <span className="size-2 rounded-full bg-emerald-500" />
                Compra forte <strong className="numeric text-ink">{analysts.strongBuy}</strong>
              </span>
              <span className="inline-flex items-center gap-1.5">
                <span className="size-2 rounded-full bg-emerald-400/75" />
                Compra <strong className="numeric text-ink">{analysts.buy}</strong>
              </span>
              <span className="inline-flex items-center gap-1.5">
                <span className="size-2 rounded-full bg-amber-400/80" />
                Manter <strong className="numeric text-ink">{analysts.hold}</strong>
              </span>
              <span className="inline-flex items-center gap-1.5">
                <span className="size-2 rounded-full bg-rose-400/80" />
                Venda <strong className="numeric text-ink">{analysts.sell}</strong>
              </span>
              <span className="inline-flex items-center gap-1.5">
                <span className="size-2 rounded-full bg-red-500" />
                Venda forte <strong className="numeric text-ink">{analysts.strongSell}</strong>
              </span>
            </div>
          </div>
        ) : null}
      </div>
    </Card>
  );
}

function CryptoInsightsCards({
  crypto,
  ticker,
  currency
}: {
  crypto: CryptoInsights;
  ticker: string;
  currency: Currency;
}) {
  const fngTone =
    crypto.fearGreedValue === null
      ? 'default'
      : crypto.fearGreedValue <= 30
        ? 'down'
        : crypto.fearGreedValue >= 65
          ? 'up'
          : 'warn';

  return (
    <>
      <Card>
        <CardHeader
          title="Indicadores de mercado e tokenomics"
          description={`Capitalização, liquidez, oferta e extremos históricos em ${currency === 'USD' ? 'dólar' : 'real'}`}
          action={
            crypto.marketCapRank !== null ? (
              <span className="numeric inline-flex items-center gap-1 rounded-full border border-up/40 bg-up/15 px-2.5 py-0.5 text-xs font-semibold text-up">
                <Coins className="size-3.5" aria-hidden="true" />
                Rank #{crypto.marketCapRank}
              </span>
            ) : null
          }
        />

        <div className="space-y-4 p-4 sm:p-5">
          <div className="grid grid-cols-2 gap-2.5 sm:grid-cols-3 lg:grid-cols-4">
            {crypto.marketCap !== null ? (
              <MetricBox
                label="Market Cap"
                value={formatCurrencyCompact(crypto.marketCap, currency)}
                hint="valor de mercado"
              />
            ) : null}
            {crypto.volume24h !== null ? (
              <MetricBox
                label="Volume 24h"
                value={formatCurrencyCompact(crypto.volume24h, currency)}
                hint={
                  crypto.volumeToMarketCap !== null
                    ? `${formatPlainPercent(crypto.volumeToMarketCap)} do MCap`
                    : 'liquidez diária'
                }
              />
            ) : null}
            {crypto.fullyDilutedValuation !== null ? (
              <MetricBox
                label="FDV"
                value={formatCurrencyCompact(crypto.fullyDilutedValuation, currency)}
                hint="valor totalmente diluído"
              />
            ) : null}
            {crypto.ath !== null ? (
              <MetricBox
                label="Máxima histórica (ATH)"
                value={formatPrice(crypto.ath, currency)}
                hint={[
                  crypto.athChangePercent !== null ? formatPercent(crypto.athChangePercent) : null,
                  crypto.athDate ? formatIsoDate(crypto.athDate) : null
                ]
                  .filter(Boolean)
                  .join(' · ')}
                tone="up"
              />
            ) : null}
            {crypto.atl !== null ? (
              <MetricBox
                label="Mínima histórica (ATL)"
                value={formatPrice(crypto.atl, currency)}
                hint={crypto.atlDate ? formatIsoDate(crypto.atlDate) : undefined}
              />
            ) : null}
            {crypto.change7d !== null ? (
              <MetricBox
                label="Variação 7 dias"
                value={formatPercent(crypto.change7d)}
                tone={crypto.change7d >= 0 ? 'up' : 'down'}
              />
            ) : null}
            {crypto.change30d !== null ? (
              <MetricBox
                label="Variação 30 dias"
                value={formatPercent(crypto.change30d)}
                tone={crypto.change30d >= 0 ? 'up' : 'down'}
              />
            ) : null}
            {crypto.change1y !== null ? (
              <MetricBox
                label="Variação 1 ano"
                value={formatPercent(crypto.change1y)}
                tone={crypto.change1y >= 0 ? 'up' : 'down'}
              />
            ) : null}
          </div>

          {crypto.circulatingSupply !== null ? (
            <div className="rounded-[8px] border border-line bg-canvas p-3">
              <div className="flex flex-wrap items-center justify-between gap-2 text-[11px]">
                <span className="text-ink-faint">Oferta em circulação</span>
                <span className="numeric text-ink">
                  {formatCompactNumber(crypto.circulatingSupply)} {ticker}
                  {crypto.maxSupply !== null
                    ? ` / ${formatCompactNumber(crypto.maxSupply)} ${ticker}`
                    : ' · oferta sem teto fixo'}
                </span>
              </div>

              {crypto.supplyIssuedPercent !== null ? (
                <>
                  <div className="mt-2 h-2 w-full overflow-hidden rounded-full bg-surface-3">
                    <div
                      className="h-full rounded-full bg-up"
                      style={{ width: `${crypto.supplyIssuedPercent.toFixed(1)}%` }}
                    />
                  </div>
                  <p className="numeric mt-1.5 text-[11px] text-ink-faint">
                    {formatPlainPercent(crypto.supplyIssuedPercent)} da oferta máxima já emitida
                  </p>
                </>
              ) : null}
            </div>
          ) : null}
        </div>
      </Card>

      {crypto.sentimentUpPercent !== null || crypto.fearGreedValue !== null ? (
        <Card>
          <CardHeader
            title="Sentimento e visão de mercado"
            description="Termômetro da comunidade cripto e Índice Medo & Ganância"
            action={<Gauge className="size-4 text-ink-faint" aria-hidden="true" />}
          />

          <div className="grid grid-cols-1 gap-3 p-4 sm:grid-cols-2 sm:p-5">
            {crypto.sentimentUpPercent !== null ? (
              <div className="rounded-[8px] border border-line bg-canvas p-3">
                <div className="flex items-center justify-between text-[11px]">
                  <span className="font-medium text-ink-muted">Comunidade sobre {ticker}</span>
                  <span className="text-ink-faint">CoinGecko</span>
                </div>

                <div className="mt-2.5 flex items-baseline justify-between">
                  <span className="numeric text-sm font-semibold text-up">
                    {formatPlainPercent(crypto.sentimentUpPercent)} otimista
                  </span>
                  <span className="numeric text-xs text-down">
                    {formatPlainPercent(
                      crypto.sentimentDownPercent ?? Math.max(0, 100 - crypto.sentimentUpPercent)
                    )}{' '}
                    pessimista
                  </span>
                </div>

                <div className="mt-2 flex h-2.5 w-full overflow-hidden rounded-full bg-surface-3">
                  <div
                    className="bg-up"
                    style={{ width: `${Math.min(100, Math.max(0, crypto.sentimentUpPercent))}%` }}
                  />
                  <div className="flex-1 bg-down/80" />
                </div>
              </div>
            ) : null}

            {crypto.fearGreedValue !== null ? (
              <div className="rounded-[8px] border border-line bg-canvas p-3">
                <div className="flex items-center justify-between text-[11px]">
                  <span className="font-medium text-ink-muted">Medo e Ganância (Mercado cripto)</span>
                  <span className="text-ink-faint">0 – 100</span>
                </div>

                <div className="mt-2.5 flex items-baseline justify-between">
                  <span
                    className={`numeric text-lg font-semibold ${
                      fngTone === 'up'
                        ? 'text-up'
                        : fngTone === 'down'
                          ? 'text-down'
                          : 'text-warn'
                    }`}
                  >
                    {crypto.fearGreedValue}
                  </span>
                  <span className="text-xs font-medium text-ink">
                    {crypto.fearGreedLabel ?? 'Neutro'}
                  </span>
                </div>

                <div className="relative mt-2 h-2.5 rounded-full bg-gradient-to-r from-red-500 via-amber-400 to-emerald-500">
                  <span
                    className="absolute top-1/2 size-3.5 -translate-x-1/2 -translate-y-1/2 rounded-full border-2 border-canvas bg-ink shadow"
                    style={{ left: `${crypto.fearGreedValue}%` }}
                  />
                </div>
              </div>
            ) : null}
          </div>
        </Card>
      ) : null}
    </>
  );
}

function AboutCard({
  title,
  badges,
  employees,
  genesisDate,
  website,
  summary,
  isCrypto
}: {
  title: string;
  badges: string[];
  employees?: number | null;
  genesisDate?: string | null;
  website: string | null;
  summary: string | null;
  isCrypto: boolean;
}) {
  if (badges.length === 0 && !summary && !website && !employees && !genesisDate) {
    return null;
  }

  return (
    <Card>
      <CardHeader
        title={title}
        description={isCrypto ? 'Categorias e visão geral do projeto' : 'Setor de atuação e perfil corporativo'}
        action={
          website ? (
            <a
              href={website}
              target="_blank"
              rel="noopener noreferrer"
              className="inline-flex items-center gap-1 rounded-[6px] border border-line px-2.5 py-1 text-[11px] font-medium text-ink-muted transition-colors hover:border-line-strong hover:text-ink"
            >
              Site oficial
              <ExternalLink className="size-3" aria-hidden="true" />
            </a>
          ) : (
            <Building2 className="size-4 text-ink-faint" aria-hidden="true" />
          )
        }
      />

      <div className="space-y-3 p-4 sm:p-5">
        {badges.length > 0 || employees || genesisDate ? (
          <div className="flex flex-wrap items-center gap-2">
            {badges.map((badge) => (
              <span
                key={badge}
                className="rounded-full border border-line bg-canvas px-2.5 py-0.5 text-[11px] text-ink-muted"
              >
                {badge}
              </span>
            ))}
            {employees ? (
              <span className="numeric inline-flex items-center gap-1 rounded-full border border-line bg-canvas px-2.5 py-0.5 text-[11px] text-ink-muted">
                <Users className="size-3 text-ink-faint" aria-hidden="true" />
                {formatInteger(employees)} colaboradores
              </span>
            ) : null}
            {genesisDate ? (
              <span className="numeric rounded-full border border-line bg-canvas px-2.5 py-0.5 text-[11px] text-ink-muted">
                Gênese: {formatIsoDate(genesisDate)}
              </span>
            ) : null}
          </div>
        ) : null}

        {summary ? (
          <p className="text-xs leading-relaxed text-ink-muted">{summary}</p>
        ) : null}
      </div>
    </Card>
  );
}

function AssetNewsCard({ ticker, news }: { ticker: string; news: AssetNewsItem[] }) {
  return (
    <Card>
      <CardHeader
        title={`Notícias sobre ${ticker}`}
        description="Manchetes recentes filtradas para este ativo"
        action={<Newspaper className="size-4 text-ink-faint" aria-hidden="true" />}
      />

      {news.length === 0 ? (
        <p className="p-4 text-xs text-ink-muted sm:p-5">
          Nenhuma notícia recente encontrada para {ticker} agora.
        </p>
      ) : (
        <ul className="divide-y divide-line">
          {news.map((item) => (
            <li key={item.id}>
              <a
                href={item.url}
                target="_blank"
                rel="noopener noreferrer"
                className="group flex items-start justify-between gap-3 px-4 py-3 transition-colors hover:bg-surface-2 sm:px-5"
              >
                <div className="min-w-0">
                  <p className="text-sm font-medium leading-snug text-ink group-hover:text-up">
                    {item.title}
                  </p>
                  <p className="mt-1 flex flex-wrap items-center gap-2 text-[11px] text-ink-faint">
                    <span className="font-medium text-ink-muted">{item.source}</span>
                    {item.publishedAt ? (
                      <span className="numeric">· {formatNewsTime(item.publishedAt)}</span>
                    ) : null}
                  </p>
                </div>

                <ExternalLink
                  className="mt-1 size-3.5 shrink-0 text-ink-faint transition-colors group-hover:text-up"
                  aria-hidden="true"
                />
              </a>
            </li>
          ))}
        </ul>
      )}
    </Card>
  );
}

export function AssetInsightsSection({
  insights,
  currentPrice,
  fallbackDividendYield
}: AssetInsightsSectionProps) {
  return (
    <div className="space-y-6">
      {insights.stock ? (
        <>
          <StockFundamentalsCard
            stock={insights.stock}
            currentPrice={currentPrice}
            currency={insights.currency}
            fallbackDividendYield={fallbackDividendYield}
          />

          {insights.stock.analysts ? (
            <AnalystConsensusCard
              analysts={insights.stock.analysts}
              currentPrice={currentPrice}
              currency={insights.currency}
            />
          ) : null}

          <AboutCard
            title={`Sobre ${insights.ticker}`}
            badges={[insights.stock.sector, insights.stock.industry].filter(
              (item): item is string => Boolean(item)
            )}
            employees={insights.stock.employees}
            website={insights.stock.website}
            summary={insights.stock.summary}
            isCrypto={false}
          />
        </>
      ) : null}

      {insights.crypto ? (
        <>
          <CryptoInsightsCards
            crypto={insights.crypto}
            ticker={insights.ticker}
            currency={insights.currency}
          />

          <AboutCard
            title={`Sobre ${insights.ticker}`}
            badges={insights.crypto.categories}
            genesisDate={insights.crypto.genesisDate}
            website={insights.crypto.website}
            summary={insights.crypto.summary}
            isCrypto
          />
        </>
      ) : null}

      <AssetNewsCard ticker={insights.ticker} news={insights.news} />
    </div>
  );
}

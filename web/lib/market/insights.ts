import 'server-only';

import { parseRssFeed } from '@/lib/news/rss';
import { cleanText, truncateText } from '@/lib/news/text';

import { resolveCryptoId } from './coingecko';
import { fetchJson, fetchText } from './http';
import {
  fearGreedLabelPtBr,
  translateSector,
  type AnalystConsensus,
  type AssetInsights,
  type AssetNewsItem,
  type CryptoInsights,
  type StockFundamentals
} from './insights-types';
import type { AssetRef, Currency } from './types';

const BROWSER_USER_AGENT =
  'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36';

const YAHOO_HOSTS = ['https://query2.finance.yahoo.com', 'https://query1.finance.yahoo.com'] as const;
const COINGECKO_BASE_URL = 'https://api.coingecko.com/api/v3';
const FEAR_GREED_URL = 'https://api.alternative.me/fng/?limit=1';
const coingeckoApiKey = process.env.COINGECKO_API_KEY ?? '';

// Cache em memória do par cookie+crumb do Yahoo (~30 min) para evitar ida extra a cada consulta.
interface YahooCrumbCache {
  cookie: string;
  crumb: string;
  expiresAt: number;
}

let yahooCrumbCache: YahooCrumbCache | null = null;

// Cache de fallback da CoinGecko (até 60 min em memória) para blindar contra 429.
interface CoinCacheEntry {
  storedAt: number;
  payload: CoinGeckoCoinPayload;
}

const coinDetailsCache = new Map<string, CoinCacheEntry>();
const COIN_CACHE_FRESH_MS = 15 * 60 * 1000;
const COIN_CACHE_STALE_MS = 60 * 60 * 1000;

interface FearGreedCache {
  storedAt: number;
  value: number;
  label: string;
}

let fearGreedCache: FearGreedCache | null = null;
const FEAR_GREED_CACHE_MS = 30 * 60 * 1000;

interface YahooRawNumber {
  raw?: number;
}

interface YahooQuoteSummaryResult {
  summaryDetail?: {
    marketCap?: YahooRawNumber;
    dividendYield?: YahooRawNumber;
    trailingAnnualDividendYield?: YahooRawNumber;
    payoutRatio?: YahooRawNumber;
    trailingPE?: YahooRawNumber;
    beta?: YahooRawNumber;
    fiftyTwoWeekLow?: YahooRawNumber;
    fiftyTwoWeekHigh?: YahooRawNumber;
    dayLow?: YahooRawNumber;
    dayHigh?: YahooRawNumber;
    volume?: YahooRawNumber;
  };
  defaultKeyStatistics?: {
    priceToBook?: YahooRawNumber;
    enterpriseToEbitda?: YahooRawNumber;
    trailingEps?: YahooRawNumber;
  };
  financialData?: {
    currentPrice?: YahooRawNumber;
    targetLowPrice?: YahooRawNumber;
    targetMeanPrice?: YahooRawNumber;
    targetHighPrice?: YahooRawNumber;
    recommendationKey?: string;
    recommendationMean?: YahooRawNumber;
    numberOfAnalystOpinions?: YahooRawNumber;
    returnOnEquity?: YahooRawNumber;
    profitMargins?: YahooRawNumber;
    revenueGrowth?: YahooRawNumber;
    debtToEquity?: YahooRawNumber;
  };
  recommendationTrend?: {
    trend?: readonly {
      period?: string;
      strongBuy?: number;
      buy?: number;
      hold?: number;
      sell?: number;
      strongSell?: number;
    }[];
  };
  assetProfile?: {
    sector?: string;
    industry?: string;
    website?: string;
    fullTimeEmployees?: number;
    longBusinessSummary?: string;
  };
}

interface YahooQuoteSummaryResponse {
  quoteSummary?: {
    result?: readonly YahooQuoteSummaryResult[] | null;
  };
}

interface CoinGeckoCoinPayload {
  market_cap_rank?: number | null;
  categories?: readonly string[];
  genesis_date?: string | null;
  sentiment_votes_up_percentage?: number | null;
  sentiment_votes_down_percentage?: number | null;
  description?: { en?: string; pt?: string };
  links?: { homepage?: readonly string[] };
  market_data?: {
    current_price?: Record<string, number>;
    market_cap?: Record<string, number>;
    fully_diluted_valuation?: Record<string, number>;
    total_volume?: Record<string, number>;
    ath?: Record<string, number>;
    ath_change_percentage?: Record<string, number>;
    ath_date?: Record<string, string>;
    atl?: Record<string, number>;
    atl_change_percentage?: Record<string, number>;
    atl_date?: Record<string, string>;
    circulating_supply?: number | null;
    total_supply?: number | null;
    max_supply?: number | null;
    price_change_percentage_7d?: number | null;
    price_change_percentage_30d?: number | null;
    price_change_percentage_1y?: number | null;
  };
}

interface FearGreedPayload {
  data?: readonly {
    value?: string;
    value_classification?: string;
  }[];
}

function finite(value: unknown): number | null {
  return typeof value === 'number' && Number.isFinite(value) ? value : null;
}

function positive(value: unknown): number | null {
  return typeof value === 'number' && Number.isFinite(value) && value > 0 ? value : null;
}

function ratioToPercent(value: unknown): number | null {
  const num = finite(value);

  return num !== null ? num * 100 : null;
}

async function getYahooCrumb(forceRefresh = false): Promise<YahooCrumbCache | null> {
  if (!forceRefresh && yahooCrumbCache && Date.now() < yahooCrumbCache.expiresAt) {
    return yahooCrumbCache;
  }

  try {
    const fc = await fetch('https://fc.yahoo.com', {
      headers: { 'user-agent': BROWSER_USER_AGENT },
      cache: 'no-store'
    });

    const rawCookies =
      typeof fc.headers.getSetCookie === 'function'
        ? fc.headers.getSetCookie()
        : [fc.headers.get('set-cookie')].filter((item): item is string => Boolean(item));

    const cookie = rawCookies
      .map((entry) => entry.split(';')[0]?.trim() ?? '')
      .filter(Boolean)
      .join('; ');

    if (!cookie) {
      return null;
    }

    const crumbResponse = await fetch(`${YAHOO_HOSTS[0]}/v1/test/getcrumb`, {
      headers: {
        'user-agent': BROWSER_USER_AGENT,
        cookie
      },
      cache: 'no-store'
    });

    if (!crumbResponse.ok) {
      return null;
    }

    const crumb = (await crumbResponse.text()).trim();

    if (!crumb || crumb.includes('<')) {
      return null;
    }

    yahooCrumbCache = {
      cookie,
      crumb,
      expiresAt: Date.now() + 30 * 60 * 1000
    };

    return yahooCrumbCache;
  } catch {
    return null;
  }
}

async function fetchYahooQuoteSummary(
  ticker: string
): Promise<YahooQuoteSummaryResult | null> {
  const symbol = ticker.trim().toUpperCase().endsWith('.SA')
    ? ticker.trim().toUpperCase()
    : `${ticker.trim().toUpperCase()}.SA`;

  const modules = 'summaryDetail,financialData,defaultKeyStatistics,assetProfile,recommendationTrend';

  for (let attempt = 0; attempt < 2; attempt += 1) {
    const auth = await getYahooCrumb(attempt > 0);

    if (!auth) {
      return null;
    }

    for (const host of YAHOO_HOSTS) {
      try {
        const url = `${host}/v10/finance/quoteSummary/${encodeURIComponent(
          symbol
        )}?modules=${modules}&crumb=${encodeURIComponent(auth.crumb)}`;

        const response = await fetch(url, {
          headers: {
            'user-agent': BROWSER_USER_AGENT,
            cookie: auth.cookie
          },
          next: { revalidate: 300 }
        });

        if (response.status === 401 || response.status === 403) {
          yahooCrumbCache = null;
          break;
        }

        if (!response.ok) {
          continue;
        }

        const payload = (await response.json()) as YahooQuoteSummaryResponse;
        const result = payload.quoteSummary?.result?.[0];

        if (result) {
          return result;
        }
      } catch {
        continue;
      }
    }
  }

  return null;
}

async function getStockFundamentals(
  ticker: string,
  currentPrice: number | null
): Promise<StockFundamentals | null> {
  const result = await fetchYahooQuoteSummary(ticker);

  if (!result) {
    return null;
  }

  const sd = result.summaryDetail;
  const ks = result.defaultKeyStatistics;
  const fd = result.financialData;
  const profile = result.assetProfile;
  const trend = result.recommendationTrend?.trend?.[0];

  const refPrice = positive(currentPrice) ?? positive(fd?.currentPrice?.raw);
  const targetMean = positive(fd?.targetMeanPrice?.raw);
  const targetLow = positive(fd?.targetLowPrice?.raw);
  const targetHigh = positive(fd?.targetHighPrice?.raw);
  const upsidePercent =
    refPrice && targetMean ? ((targetMean - refPrice) / refPrice) * 100 : null;

  const strongBuy = finite(trend?.strongBuy) ?? 0;
  const buy = finite(trend?.buy) ?? 0;
  const hold = finite(trend?.hold) ?? 0;
  const sell = finite(trend?.sell) ?? 0;
  const strongSell = finite(trend?.strongSell) ?? 0;
  const totalVotes = strongBuy + buy + hold + sell + strongSell;

  const recKey =
    fd?.recommendationKey && fd.recommendationKey !== 'none' ? fd.recommendationKey : null;
  const analystCount = positive(fd?.numberOfAnalystOpinions?.raw) ?? (totalVotes > 0 ? totalVotes : null);

  const analysts: AnalystConsensus | null =
    recKey || targetMean || totalVotes > 0
      ? {
          recommendationKey: recKey,
          recommendationMean: positive(fd?.recommendationMean?.raw),
          analystCount,
          targetLow,
          targetMean,
          targetHigh,
          upsidePercent,
          strongBuy,
          buy,
          hold,
          sell,
          strongSell
        }
      : null;

  const dividendYield =
    ratioToPercent(sd?.dividendYield?.raw) ??
    ratioToPercent(sd?.trailingAnnualDividendYield?.raw);

  const rawSummary = profile?.longBusinessSummary ? cleanText(profile.longBusinessSummary) : '';

  return {
    marketCap: positive(sd?.marketCap?.raw),
    dividendYield,
    payoutRatio: ratioToPercent(sd?.payoutRatio?.raw),
    peRatio: positive(sd?.trailingPE?.raw),
    priceToBook: positive(ks?.priceToBook?.raw),
    evToEbitda: positive(ks?.enterpriseToEbitda?.raw),
    roe: ratioToPercent(fd?.returnOnEquity?.raw),
    profitMargin: ratioToPercent(fd?.profitMargins?.raw),
    revenueGrowth: ratioToPercent(fd?.revenueGrowth?.raw),
    debtToEquity: finite(fd?.debtToEquity?.raw),
    eps: finite(ks?.trailingEps?.raw),
    beta: finite(sd?.beta?.raw),
    fiftyTwoWeekLow: positive(sd?.fiftyTwoWeekLow?.raw),
    fiftyTwoWeekHigh: positive(sd?.fiftyTwoWeekHigh?.raw),
    dayLow: positive(sd?.dayLow?.raw),
    dayHigh: positive(sd?.dayHigh?.raw),
    volume: positive(sd?.volume?.raw),
    sector: translateSector(profile?.sector),
    industry: profile?.industry?.trim() || null,
    employees: positive(profile?.fullTimeEmployees),
    website: profile?.website?.trim() || null,
    summary: rawSummary.length > 0 ? truncateText(rawSummary, 420) : null,
    analysts
  };
}

async function fetchCoinDetails(cryptoId: string): Promise<CoinGeckoCoinPayload | null> {
  const id = cryptoId.trim().toLowerCase();
  const cached = coinDetailsCache.get(id);

  if (cached && Date.now() - cached.storedAt < COIN_CACHE_FRESH_MS) {
    return cached.payload;
  }

  const url = `${COINGECKO_BASE_URL}/coins/${encodeURIComponent(
    id
  )}?localization=false&tickers=false&market_data=true&community_data=true&developer_data=false&sparkline=false`;

  try {
    const headers: Record<string, string> = coingeckoApiKey
      ? { 'x-cg-demo-api-key': coingeckoApiKey }
      : {};

    const payload = await fetchJson<CoinGeckoCoinPayload>(url, {
      revalidateSeconds: 900,
      headers
    });

    if (coinDetailsCache.size >= 100) {
      const oldest = coinDetailsCache.keys().next().value;
      if (oldest) coinDetailsCache.delete(oldest);
    }

    coinDetailsCache.set(id, { storedAt: Date.now(), payload });

    return payload;
  } catch {
    if (cached && Date.now() - cached.storedAt < COIN_CACHE_STALE_MS) {
      return cached.payload;
    }

    return null;
  }
}

async function fetchFearGreed(): Promise<{ value: number; label: string } | null> {
  if (fearGreedCache && Date.now() - fearGreedCache.storedAt < FEAR_GREED_CACHE_MS) {
    return { value: fearGreedCache.value, label: fearGreedCache.label };
  }

  try {
    const payload = await fetchJson<FearGreedPayload>(FEAR_GREED_URL, {
      revalidateSeconds: 1800
    });

    const entry = payload.data?.[0];
    const parsed = entry?.value ? Number.parseInt(entry.value, 10) : Number.NaN;

    if (!Number.isFinite(parsed)) {
      return null;
    }

    const result = {
      value: Math.max(0, Math.min(100, parsed)),
      label: fearGreedLabelPtBr(entry?.value_classification)
    };

    fearGreedCache = { storedAt: Date.now(), ...result };

    return result;
  } catch {
    return fearGreedCache
      ? { value: fearGreedCache.value, label: fearGreedCache.label }
      : null;
  }
}

async function getCryptoInsights(
  asset: AssetRef,
  currency: Currency
): Promise<CryptoInsights | null> {
  const cryptoId = asset.cryptoId ?? (await resolveCryptoId(asset.ticker));

  if (!cryptoId) {
    return null;
  }

  const [coin, fng] = await Promise.all([fetchCoinDetails(cryptoId), fetchFearGreed()]);

  if (!coin) {
    return null;
  }

  const key = currency.toLowerCase();
  const md = coin.market_data;
  const marketCap = positive(md?.market_cap?.[key]);
  const fdv = positive(md?.fully_diluted_valuation?.[key]);
  const volume24h = positive(md?.total_volume?.[key]);
  const volumeToMarketCap =
    marketCap && volume24h ? (volume24h / marketCap) * 100 : null;

  const circulatingSupply = positive(md?.circulating_supply);
  const totalSupply = positive(md?.total_supply);
  const maxSupply = positive(md?.max_supply);
  const supplyIssuedPercent =
    circulatingSupply && maxSupply
      ? Math.min(100, (circulatingSupply / maxSupply) * 100)
      : null;

  const rawDesc = coin.description?.pt || coin.description?.en || '';
  const cleanedDesc = cleanText(rawDesc);

  const categories = (coin.categories ?? [])
    .map((cat) => cat.trim())
    .filter((cat) => cat.length > 0 && !/holdings|portfolio/i.test(cat))
    .slice(0, 4);

  const homepage = (coin.links?.homepage ?? []).find((url) => /^https?:\/\//i.test(url)) ?? null;

  return {
    marketCapRank: positive(coin.market_cap_rank),
    marketCap,
    fullyDilutedValuation: fdv,
    volume24h,
    volumeToMarketCap,
    circulatingSupply,
    totalSupply,
    maxSupply,
    supplyIssuedPercent,
    ath: positive(md?.ath?.[key]),
    athChangePercent: finite(md?.ath_change_percentage?.[key]),
    athDate: md?.ath_date?.[key]?.slice(0, 10) ?? null,
    atl: positive(md?.atl?.[key]),
    atlChangePercent: finite(md?.atl_change_percentage?.[key]),
    atlDate: md?.atl_date?.[key]?.slice(0, 10) ?? null,
    change7d: finite(md?.price_change_percentage_7d),
    change30d: finite(md?.price_change_percentage_30d),
    change1y: finite(md?.price_change_percentage_1y),
    sentimentUpPercent: finite(coin.sentiment_votes_up_percentage),
    sentimentDownPercent: finite(coin.sentiment_votes_down_percentage),
    fearGreedValue: fng?.value ?? null,
    fearGreedLabel: fng?.label ?? null,
    categories,
    genesisDate: coin.genesis_date ?? null,
    website: homepage,
    summary: cleanedDesc.length > 0 ? truncateText(cleanedDesc, 420) : null
  };
}

function cleanCompanySearchName(name: string | null | undefined): string {
  if (!name) {
    return '';
  }

  return name
    .replace(/\b(S\.?A\.?|ON|PN|PNA|PNB|UNT|N1|N2|NM|EJ|ED|CI|FII|DRN|PREF)\b/gi, ' ')
    .replace(/[-–—·]/g, ' ')
    .replace(/\s+/g, ' ')
    .trim();
}

function stripGoogleNewsSourceSuffix(title: string, source: string): string {
  const suffix = ` - ${source}`;

  if (source.length > 0 && title.endsWith(suffix)) {
    return title.slice(0, -suffix.length).trim();
  }

  return title;
}

/** Notícias específicas do ativo em pt-BR via Google News RSS. */
export async function getAssetNews(
  asset: AssetRef,
  assetName?: string | null,
  limit = 6
): Promise<AssetNewsItem[]> {
  const ticker = asset.ticker.trim().toUpperCase();
  const cleanName = cleanCompanySearchName(assetName);

  let query: string;

  if (asset.assetType === 'crypto') {
    query =
      cleanName && cleanName.toUpperCase() !== ticker
        ? `("${cleanName}" OR "${ticker}") (cripto OR criptomoeda OR mercado)`
        : `"${ticker}" (cripto OR criptomoeda)`;
  } else {
    query =
      cleanName && cleanName.toUpperCase() !== ticker
        ? `("${ticker}" OR "${cleanName}") (ações OR bolsa OR B3 OR dividendos OR FII)`
        : `"${ticker}" (ações OR B3 OR bolsa OR FII)`;
  }

  const url = `https://news.google.com/rss/search?q=${encodeURIComponent(
    query
  )}&hl=pt-BR&gl=BR&ceid=BR:pt-419`;

  try {
    const xml = await fetchText(url, {
      revalidateSeconds: 300,
      headers: {
        accept: 'application/rss+xml, application/xml;q=0.9, */*;q=0.5',
        'user-agent': BROWSER_USER_AGENT
      }
    });

    const parsed = parseRssFeed(xml, { source: 'Google News', url }, 'economia');

    return parsed
      .sort((a, b) => {
        const left = a.publishedAt ? Date.parse(a.publishedAt) : 0;
        const right = b.publishedAt ? Date.parse(b.publishedAt) : 0;
        return right - left;
      })
      .slice(0, limit)
      .map((item) => ({
        id: item.id,
        title: stripGoogleNewsSourceSuffix(item.title, item.source),
        url: item.url,
        source: item.source,
        publishedAt: item.publishedAt
      }));
  } catch {
    return [];
  }
}

/**
 * Ficha completa de inteligência do ativo (fundamentos/tokenomics, consenso de
 * especialistas/sentimento e notícias específicas). Nunca derruba a cotação:
 * cada bloco falha isoladamente.
 */
export async function getAssetInsights(
  asset: AssetRef,
  options: {
    currency?: Currency;
    currentPrice?: number | null;
    assetName?: string | null;
  } = {}
): Promise<AssetInsights> {
  const currency: Currency =
    asset.assetType === 'crypto' ? (options.currency ?? 'BRL') : 'BRL';

  const [detailsResult, newsResult] = await Promise.allSettled([
    asset.assetType === 'crypto'
      ? getCryptoInsights(asset, currency)
      : getStockFundamentals(asset.ticker, options.currentPrice ?? null),
    getAssetNews(asset, options.assetName, 6)
  ]);

  const details = detailsResult.status === 'fulfilled' ? detailsResult.value : null;
  const news = newsResult.status === 'fulfilled' ? newsResult.value : [];

  return {
    ticker: asset.ticker.trim().toUpperCase(),
    assetType: asset.assetType,
    currency,
    stock: asset.assetType === 'stock' ? (details as StockFundamentals | null) : null,
    crypto: asset.assetType === 'crypto' ? (details as CryptoInsights | null) : null,
    news,
    updatedAt: new Date().toISOString()
  };
}

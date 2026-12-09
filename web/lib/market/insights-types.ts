import type { AssetType } from '@/lib/types/database';
import type { Currency } from './types';

export interface AssetNewsItem {
  id: string;
  title: string;
  url: string;
  source: string;
  publishedAt: string | null;
}

export interface AnalystConsensus {
  /** 'strong_buy' | 'buy' | 'hold' | 'underperform' | 'sell' | 'strong_sell' */
  recommendationKey: string | null;
  /** Nota média de 1 (Compra forte) a 5 (Venda forte). */
  recommendationMean: number | null;
  analystCount: number | null;
  targetLow: number | null;
  targetMean: number | null;
  targetHigh: number | null;
  /** Potencial de alta/queda (%) do preço-alvo médio sobre o preço atual. */
  upsidePercent: number | null;
  strongBuy: number;
  buy: number;
  hold: number;
  sell: number;
  strongSell: number;
}

export interface StockFundamentals {
  marketCap: number | null;
  /** Dividend yield em % (ex: 8.69 = 8,69%). */
  dividendYield: number | null;
  /** Payout em % (ex: 33.39 = 33,39%). */
  payoutRatio: number | null;
  peRatio: number | null;
  priceToBook: number | null;
  evToEbitda: number | null;
  /** ROE em %. */
  roe: number | null;
  /** Margem líquida em %. */
  profitMargin: number | null;
  /** Crescimento de receita em %. */
  revenueGrowth: number | null;
  /** Dívida / Patrimônio Líquido em %. */
  debtToEquity: number | null;
  /** Lucro por ação (LPA). */
  eps: number | null;
  beta: number | null;
  fiftyTwoWeekLow: number | null;
  fiftyTwoWeekHigh: number | null;
  dayLow: number | null;
  dayHigh: number | null;
  volume: number | null;
  sector: string | null;
  industry: string | null;
  employees: number | null;
  website: string | null;
  summary: string | null;
  analysts: AnalystConsensus | null;
}

export interface CryptoInsights {
  marketCapRank: number | null;
  marketCap: number | null;
  fullyDilutedValuation: number | null;
  volume24h: number | null;
  /** Volume 24h / Market Cap em %. */
  volumeToMarketCap: number | null;
  circulatingSupply: number | null;
  totalSupply: number | null;
  maxSupply: number | null;
  /** % da oferta máxima já emitida. */
  supplyIssuedPercent: number | null;
  ath: number | null;
  athChangePercent: number | null;
  athDate: string | null;
  atl: number | null;
  atlChangePercent: number | null;
  atlDate: string | null;
  change7d: number | null;
  change30d: number | null;
  change1y: number | null;
  sentimentUpPercent: number | null;
  sentimentDownPercent: number | null;
  /** Índice Medo e Ganância (0..100). */
  fearGreedValue: number | null;
  fearGreedLabel: string | null;
  categories: string[];
  genesisDate: string | null;
  website: string | null;
  summary: string | null;
}

export interface AssetInsights {
  ticker: string;
  assetType: AssetType;
  currency: Currency;
  stock: StockFundamentals | null;
  crypto: CryptoInsights | null;
  news: AssetNewsItem[];
  updatedAt: string;
}

export function recommendationLabel(key: string | null | undefined): string {
  switch ((key ?? '').toLowerCase()) {
    case 'strong_buy':
    case 'strongbuy':
      return 'Compra forte';
    case 'buy':
      return 'Compra';
    case 'hold':
      return 'Manter';
    case 'underperform':
    case 'sell':
      return 'Venda';
    case 'strong_sell':
    case 'strongsell':
      return 'Venda forte';
    default:
      return 'Sem consenso';
  }
}

export function recommendationTone(key: string | null | undefined): 'up' | 'down' | 'warn' | 'neutral' {
  switch ((key ?? '').toLowerCase()) {
    case 'strong_buy':
    case 'strongbuy':
    case 'buy':
      return 'up';
    case 'hold':
      return 'warn';
    case 'underperform':
    case 'sell':
    case 'strong_sell':
    case 'strongsell':
      return 'down';
    default:
      return 'neutral';
  }
}

export function fearGreedLabelPtBr(classification: string | null | undefined): string {
  switch ((classification ?? '').toLowerCase()) {
    case 'extreme fear':
      return 'Medo extremo';
    case 'fear':
      return 'Medo';
    case 'neutral':
      return 'Neutro';
    case 'greed':
      return 'Ganância';
    case 'extreme greed':
      return 'Ganância extrema';
    default:
      return classification?.trim() || 'Neutro';
  }
}

const SECTOR_PT_BR: Readonly<Record<string, string>> = {
  Energy: 'Energia',
  'Basic Materials': 'Materiais Básicos',
  'Financial Services': 'Serviços Financeiros',
  Industrials: 'Bens Industriais',
  Utilities: 'Utilidade Pública',
  'Consumer Defensive': 'Consumo Não Cíclico',
  'Consumer Cyclical': 'Consumo Cíclico',
  'Communication Services': 'Comunicações',
  Technology: 'Tecnologia',
  Healthcare: 'Saúde',
  'Real Estate': 'Imobiliário'
};

export function translateSector(sector: string | null | undefined): string | null {
  if (!sector || sector.trim().length === 0) {
    return null;
  }

  return SECTOR_PT_BR[sector.trim()] ?? sector.trim();
}

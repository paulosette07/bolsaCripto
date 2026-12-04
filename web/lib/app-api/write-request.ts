import { currencyForAsset, isAssetType, parseCurrency } from '@/lib/market/types';
import type { AssetRef, Currency } from '@/lib/market/types';
import type { AlertCondition } from '@/lib/types/database';

/**
 * Validação dos corpos de escrita de `/api/app/*` (carteira, favoritos, alertas).
 *
 * Estas rotas passaram a existir quando o app Windows deixou de falar direto
 * com o Supabase — a chave do projeto não vai mais no instalador. Como agora o
 * servidor é a única porta, ele precisa recusar entrada inválida em vez de
 * repassar erro do banco para a tela do usuário.
 *
 * Regras espelham as constraints de `0001_init.sql` e `0002_favorites.sql`:
 * ticker em caixa alta com 1..20 caracteres, quantidade > 0, preço médio >= 0,
 * cooldown entre 5 e 10080 minutos, cripto sempre com `cryptoId`.
 */

const MAX_TICKER_LENGTH = 20;
const MIN_COOLDOWN_MINUTES = 5;
const MAX_COOLDOWN_MINUTES = 10080;
const MAX_NOTES_LENGTH = 500;

/** Aceita só o que a constraint `*_ticker_uppercase` aceita. */
export function normalizeTicker(value: unknown): string | null {
  if (typeof value !== 'string') {
    return null;
  }

  const ticker = value.trim().toUpperCase();

  if (ticker.length === 0 || ticker.length > MAX_TICKER_LENGTH) {
    return null;
  }

  return /^[A-Z0-9.\-]+$/.test(ticker) ? ticker : null;
}

export function parseUuid(value: unknown): string | null {
  if (typeof value !== 'string') {
    return null;
  }

  const trimmed = value.trim().toLowerCase();

  return /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/.test(trimmed)
    ? trimmed
    : null;
}

/** Número JSON ou string numérica (o desktop serializa `decimal` como número). */
function toNumber(value: unknown): number | null {
  if (typeof value === 'number') {
    return Number.isFinite(value) ? value : null;
  }

  if (typeof value === 'string' && value.trim().length > 0) {
    const parsed = Number(value);

    return Number.isFinite(parsed) ? parsed : null;
  }

  return null;
}

export function parsePositiveNumber(value: unknown): number | null {
  const parsed = toNumber(value);

  return parsed !== null && parsed > 0 ? parsed : null;
}

/** Preço médio: `null`/ausente é válido (usuário não informou). */
export function parseOptionalNonNegativeNumber(value: unknown): { ok: boolean; value: number | null } {
  if (value === undefined || value === null) {
    return { ok: true, value: null };
  }

  const parsed = toNumber(value);

  if (parsed === null || parsed < 0) {
    return { ok: false, value: null };
  }

  return { ok: true, value: parsed };
}

export function parseNotes(value: unknown): string | null {
  if (typeof value !== 'string') {
    return null;
  }

  const trimmed = value.trim();

  return trimmed.length === 0 ? null : trimmed.slice(0, MAX_NOTES_LENGTH);
}

/** `{ ticker, assetType, cryptoId }` — a mesma chave que a unique do banco usa. */
export function parseAssetPayload(payload: unknown): AssetRef | null {
  if (typeof payload !== 'object' || payload === null) {
    return null;
  }

  const { ticker, assetType, cryptoId } = payload as {
    ticker?: unknown;
    assetType?: unknown;
    cryptoId?: unknown;
  };

  const normalized = normalizeTicker(ticker);

  if (!normalized || !isAssetType(assetType)) {
    return null;
  }

  const crypto = typeof cryptoId === 'string' && cryptoId.trim().length > 0 ? cryptoId.trim() : null;

  if (assetType === 'crypto' && !crypto) {
    return null;
  }

  return { ticker: normalized, assetType, cryptoId: assetType === 'crypto' ? crypto : null };
}

export interface AlertInput extends AssetRef {
  condition: AlertCondition;
  targetPrice: number;
  /**
   * Moeda do preço-alvo. Cripto pode estar em dólar (preferência do usuário);
   * ação e FII são sempre em reais, então o valor é normalizado aqui.
   */
  targetCurrency: Currency;
  cooldownMinutes: number;
}

/** `{ ticker, assetType, cryptoId, condition, targetPrice, cooldownMinutes }`. */
export function parseAlertPayload(payload: unknown): AlertInput | null {
  const asset = parseAssetPayload(payload);

  if (!asset || typeof payload !== 'object' || payload === null) {
    return null;
  }

  const { condition, targetPrice, targetCurrency, cooldownMinutes } = payload as {
    condition?: unknown;
    targetPrice?: unknown;
    targetCurrency?: unknown;
    cooldownMinutes?: unknown;
  };

  if (condition !== 'above' && condition !== 'below') {
    return null;
  }

  const price = parsePositiveNumber(targetPrice);

  if (price === null) {
    return null;
  }

  const cooldown = toNumber(cooldownMinutes) ?? 60;

  if (cooldown < MIN_COOLDOWN_MINUTES || cooldown > MAX_COOLDOWN_MINUTES) {
    return null;
  }

  return {
    ...asset,
    condition,
    targetPrice: price,
    targetCurrency: currencyForAsset(asset.assetType, parseCurrency(targetCurrency)),
    cooldownMinutes: Math.round(cooldown)
  };
}

/** `{ isActive: true | false }`. */
export function parseIsActivePayload(payload: unknown): boolean | null {
  if (typeof payload !== 'object' || payload === null) {
    return null;
  }

  const { isActive } = payload as { isActive?: unknown };

  return typeof isActive === 'boolean' ? isActive : null;
}

/** `{ quantity, avgPrice? }` — edição de uma posição existente. */
export function parsePositionUpdate(
  payload: unknown
): { quantity: number; avgPrice: number | null } | null {
  if (typeof payload !== 'object' || payload === null) {
    return null;
  }

  const quantity = parsePositiveNumber((payload as { quantity?: unknown }).quantity);

  if (quantity === null) {
    return null;
  }

  const avgPrice = parseOptionalNonNegativeNumber((payload as { avgPrice?: unknown }).avgPrice);

  return avgPrice.ok ? { quantity, avgPrice: avgPrice.value } : null;
}

export const ALERT_COOLDOWN_LIMITS = {
  min: MIN_COOLDOWN_MINUTES,
  max: MAX_COOLDOWN_MINUTES
} as const;

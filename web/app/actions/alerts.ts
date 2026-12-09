'use server';

import { revalidatePath } from 'next/cache';

import { toNumber } from '@/lib/format';
import { getQuotes, withResolvedCryptoId } from '@/lib/market';
import { toMarketErrorMessage } from '@/lib/market/http';
import { CURRENCY_SYMBOLS, isAssetType } from '@/lib/market/types';
import { displayCurrencyFor } from '@/lib/money';
import { getDisplayCurrency } from '@/lib/preferences/display-currency';
import type { AlertFormState } from '@/lib/forms/states';
import type { AssetType } from '@/lib/types/database';
import { createClient } from '@/lib/supabase/server';

const MAX_TICKER_LENGTH = 20;
const MIN_COOLDOWN_MINUTES = 5;
const MAX_COOLDOWN_MINUTES = 10_080;

function readString(formData: FormData, key: string): string {
  const value = formData.get(key);

  return typeof value === 'string' ? value.trim() : '';
}

function revalidateAlerts() {
  revalidatePath('/alertas');
  revalidatePath('/painel');
}

export async function createAlertAction(
  _previousState: AlertFormState,
  formData: FormData
): Promise<AlertFormState> {
  const rawTicker = readString(formData, 'ticker').toUpperCase();
  const assetType = readString(formData, 'asset_type');
  const condition = readString(formData, 'condition');
  const targetPrice = toNumber(readString(formData, 'target_price'));
  const cryptoIdInput = readString(formData, 'crypto_id');
  const cooldownRaw = readString(formData, 'cooldown_minutes');
  const cooldown = cooldownRaw.length > 0 ? toNumber(cooldownRaw) : 60;

  const fieldErrors: Record<string, string> = {};

  if (rawTicker.length === 0 || rawTicker.length > MAX_TICKER_LENGTH) {
    fieldErrors.ticker = 'Informe o código do ativo.';
  }

  if (!isAssetType(assetType)) {
    fieldErrors.asset_type = 'Selecione o tipo do ativo.';
  }

  if (condition !== 'above' && condition !== 'below') {
    fieldErrors.condition = 'Escolha "subir acima de" ou "cair abaixo de".';
  }

  if (targetPrice === null || targetPrice <= 0) {
    fieldErrors.target_price = 'Informe um preço-alvo maior que zero.';
  }

  if (
    cooldown === null ||
    cooldown < MIN_COOLDOWN_MINUTES ||
    cooldown > MAX_COOLDOWN_MINUTES
  ) {
    fieldErrors.cooldown_minutes = `O intervalo deve estar entre ${MIN_COOLDOWN_MINUTES} e ${MAX_COOLDOWN_MINUTES} minutos.`;
  }

  if (Object.keys(fieldErrors).length > 0) {
    return { status: 'error', message: 'Revise os campos destacados.', fieldErrors };
  }

  const supabase = await createClient();
  const {
    data: { user }
  } = await supabase.auth.getUser();

  if (!user) {
    return { status: 'error', message: 'Sessão expirada. Entre novamente.' };
  }

  const baseAsset = {
    ticker: rawTicker,
    assetType: assetType as AssetType,
    cryptoId: cryptoIdInput.length > 0 ? cryptoIdInput : null
  };

  let resolved;

  try {
    resolved = await withResolvedCryptoId(baseAsset);
    const quotes = await getQuotes([resolved]);

    if (quotes.length === 0) {
      return {
        status: 'error',
        message: `Não encontramos "${rawTicker}". Confira o código do ativo.`,
        fieldErrors: { ticker: 'Ativo não encontrado.' }
      };
    }
  } catch (error) {
    return { status: 'error', message: toMarketErrorMessage(error) };
  }

  if (resolved.assetType === 'crypto' && !resolved.cryptoId) {
    return {
      status: 'error',
      message: 'Não foi possível identificar essa criptomoeda. Use a busca para escolher.',
      fieldErrors: { ticker: 'Criptomoeda não identificada.' }
    };
  }

  // A moeda do alvo é a mesma em que o usuário digita o preço: cripto segue a
  // preferência (real ou dólar) e a B3 fica em reais. O valor é gravado como
  // digitado — mudar a preferência depois não reescreve o limite do alerta.
  const preference = await getDisplayCurrency();
  const targetCurrency = displayCurrencyFor(resolved.assetType as AssetType, preference);

  const insertPayload = {
    user_id: user.id,
    ticker: resolved.ticker,
    asset_type: resolved.assetType,
    crypto_id: resolved.cryptoId,
    condition: condition as 'above' | 'below',
    target_price: targetPrice ?? 0,
    target_currency: targetCurrency,
    cooldown_minutes: cooldown ?? 60
  };

  let { error } = await supabase.from('price_alerts').insert(insertPayload);

  // Banco que ainda não rodou a migração 0003 não conhece a coluna: grava sem
  // ela em vez de recusar o alerta (o valor fica em reais, como era antes).
  if (error && error.message.includes('target_currency')) {
    ({ error } = await supabase.from('price_alerts').insert({
      user_id: insertPayload.user_id,
      ticker: insertPayload.ticker,
      asset_type: insertPayload.asset_type,
      crypto_id: insertPayload.crypto_id,
      condition: insertPayload.condition,
      target_price: insertPayload.target_price,
      cooldown_minutes: insertPayload.cooldown_minutes
    }));
  }

  if (error) {
    return { status: 'error', message: error.message };
  }

  revalidateAlerts();

  return {
    status: 'success',
    message:
      `Alerta criado para ${resolved.ticker}: avisamos quando o preço ` +
      `${condition === 'above' ? 'subir acima de' : 'cair abaixo de'} ` +
      `${CURRENCY_SYMBOLS[targetCurrency]} ${new Intl.NumberFormat('pt-BR', {
        minimumFractionDigits: 2,
        maximumFractionDigits: 2
      }).format(targetPrice ?? 0)}.`
  };
}

/** Liga/desliga um alerta sem apagar o histórico. */
export async function toggleAlertAction(formData: FormData): Promise<void> {
  const id = readString(formData, 'id');
  const nextValue = readString(formData, 'is_active') === 'true';

  if (id.length === 0) {
    return;
  }

  const supabase = await createClient();
  const {
    data: { user }
  } = await supabase.auth.getUser();

  if (!user) {
    return;
  }

  const patch = nextValue
    ? { is_active: true, is_triggered: false }
    : { is_active: false };

  let { error } = await supabase
    .from('price_alerts')
    .update(patch)
    .eq('id', id)
    .eq('user_id', user.id);

  if (error && error.message.includes('is_triggered')) {
    ({ error } = await supabase
      .from('price_alerts')
      .update({ is_active: nextValue })
      .eq('id', id)
      .eq('user_id', user.id));
  }

  revalidateAlerts();
}

export async function deleteAlertAction(formData: FormData): Promise<void> {
  const id = readString(formData, 'id');

  if (id.length === 0) {
    return;
  }

  const supabase = await createClient();
  const {
    data: { user }
  } = await supabase.auth.getUser();

  if (!user) {
    return;
  }

  await supabase.from('price_alerts').delete().eq('id', id).eq('user_id', user.id);

  revalidateAlerts();
}

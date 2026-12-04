-- 0003_alert_currency.sql
--
-- Alerta de cripto na moeda escolhida pelo usuário.
--
-- Antes desta migração `price_alerts.target_price` era sempre em reais: quem
-- acompanha BTC em dólar tinha que converter o alvo de cabeça (e o alerta
-- disparava no número errado depois de uma variação de câmbio).
--
-- A coluna guarda **a moeda em que o alvo foi digitado**, não a moeda de
-- exibição do momento: assim o limite do usuário continua sendo "BTC acima de
-- US$ 90.000" mesmo que ele troque a preferência depois. Ações e FIIs seguem
-- sempre em BRL (`target_currency = 'BRL'`), porque a B3 negocia em reais.
--
-- Idempotente: pode ser executada mais de uma vez sem erro.

alter table public.price_alerts
  add column if not exists target_currency text not null default 'BRL';

alter table public.alert_events
  add column if not exists target_currency text not null default 'BRL';

do $$
begin
  if not exists (
    select 1 from pg_constraint where conname = 'price_alerts_target_currency_check'
  ) then
    alter table public.price_alerts
      add constraint price_alerts_target_currency_check
      check (target_currency in ('BRL', 'USD'));
  end if;

  if not exists (
    select 1 from pg_constraint where conname = 'alert_events_target_currency_check'
  ) then
    alter table public.alert_events
      add constraint alert_events_target_currency_check
      check (target_currency in ('BRL', 'USD'));
  end if;
end $$;

-- Toda linha existente está em reais (default acima), então nada é convertido:
-- o significado dos alertas antigos continua idêntico.

comment on column public.price_alerts.target_currency is
  'Moeda do preço-alvo (BRL ou USD). Cripto segue a preferência do usuário; B3 é sempre BRL.';

comment on column public.alert_events.target_currency is
  'Moeda do alvo e do preço que disparou o alerta.';

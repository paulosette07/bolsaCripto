-- =============================================================================
-- Bolsa Monitor — migração 0004: SMTP por usuário e disparo único com rearme
--
-- Rodar no SQL Editor do Supabase (Database > SQL Editor > New query > Run) ou
-- pela Management API. Idempotente: pode rodar mais de uma vez sem erro.
--
-- Duas mudanças:
--
--  1. `price_alerts.is_triggered`: controla o disparo por cruzamento de marca.
--     Quando o ativo atinge o preço-alvo, o alerta dispara 1x e grava `true`;
--     só volta a `false` quando o preço recuar para o lado oposto da marca
--     (rearmando para um novo disparo se cruzar de novo).
--
--  2. `user_smtp_settings`: credenciais SMTP de cada conta, com a senha
--     cifrada em AES-256-GCM no servidor (`password_encrypted`). Acesso direto
--     bloqueado para `anon` e `authenticated` — somente rotas do servidor
--     (`service_role`) leem e gravam esta tabela.
-- =============================================================================

alter table public.price_alerts
  add column if not exists is_triggered boolean not null default false;

comment on column public.price_alerts.is_triggered is
  'True após o disparo enquanto o preço permanecer além da marca; volta a false quando o preço recua para o lado oposto.';

create table if not exists public.user_smtp_settings (
  user_id            uuid        primary key references auth.users (id) on delete cascade,
  enabled            boolean     not null default true,
  host               text        not null,
  port               integer     not null default 587,
  secure             boolean     not null default false,
  username           text        not null,
  password_encrypted text        not null,
  from_email         text,
  recipient_email    text,
  created_at         timestamptz not null default now(),
  updated_at         timestamptz not null default now(),

  constraint user_smtp_port_valid check (port between 1 and 65535)
);

comment on table public.user_smtp_settings is
  'Configuração SMTP por usuário para disparo de e-mails de alerta (senha cifrada no servidor).';

drop trigger if exists user_smtp_settings_set_updated_at on public.user_smtp_settings;
create trigger user_smtp_settings_set_updated_at
  before update on public.user_smtp_settings
  for each row execute function public.set_updated_at();

alter table public.user_smtp_settings enable row level security;

-- Senha cifrada nunca sai pelo PostgREST do cliente: apenas o backend (service_role)
-- lê e grava esta tabela depois de autenticar o usuário.
revoke all on public.user_smtp_settings from anon;
revoke all on public.user_smtp_settings from authenticated;
grant all on public.user_smtp_settings to service_role;

notify pgrst, 'reload schema';

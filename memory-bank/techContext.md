# Tech Context — Bolsa Monitor

## Stack (web)

| Item | Version / choice |
| --- | --- |
| Next.js | `^16.4.6` (App Router, RSC, Server Actions, `proxy.ts` instead of `middleware.ts`) |
| React | `^19.3.1` |
| TypeScript | `^5` (`tsc --noEmit` gate) |
| Tailwind CSS | `^4.3.5` via `@tailwindcss/postcss` |
| Supabase | `@supabase/supabase-js ^2.119.2`, `@supabase/ssr ^0.12.7` |
| Icons | `lucide-react ^1.76.0` (icons, never emoji, in UI) |
| Charts | `recharts ^3.11.0` |
| E-mail | `resend ^6.39.0` and `nodemailer ^10.6.0` (SMTP) |
| Utilities | `clsx ^2.1.1`, `server-only ^0.0.1` |
| Lint | `eslint ^9.39.5` + `eslint-config-next ^16.4.6` |

Scripts (`web/package.json`): `dev`, `build`, `start`, `lint` (`eslint .`),
`typecheck` (`tsc --noEmit`).

## Stack (desktop)

| Item | Version / choice |
| --- | --- |
| Target | `net8.0-windows` (app), `net8.0` (Core and Tests) |
| UI | WPF, `UseWPF=true`, custom theme in `Resources/Theme.xaml` |
| MVVM | `CommunityToolkit.Mvvm 8.4.2` |
| Charts | `LiveChartsCore.SkiaSharpView.WPF 2.2.0` |
| Host/DI | `Microsoft.Extensions.Hosting 8.0.1`, `Microsoft.Extensions.Configuration.Json 8.0.1` |
| Supabase | `Supabase 8.13.0` |
| E-mail | `MailKit 4.18.2` (SMTP); Resend over `HttpClient` |
| Session crypto | `System.Security.Cryptography.ProtectedData 8.0.0` (DPAPI) |
| Tests | `xunit 2.5.3`, `Microsoft.NET.Test.Sdk 17.8.0`, `coverlet.collector 6.0.0` |
| Assembly | `BolsaMonitor.exe`, `Version 1.4.0`, `FileVersion 1.4.0.0`, `AssemblyVersion 1.0.0.0` |

The solution is `desktop/BolsaMonitor.slnx` (new XML format) — commands must use
`.slnx`, not `.sln`.

## Data sources (all keyless by default)

| Data | Provider | Notes |
| --- | --- | --- |
| B3 quotes/history | Brapi (`brapi.dev/api`) when `BRAPI_TOKEN` is set; otherwise **Yahoo Finance** | Brapi `/quote/{ticker}` returns **HTTP 401** without a token, so the code skips it entirely when the var is empty |
| Crypto | CoinGecko (`x-cg-demo-api-key` if `COINGECKO_API_KEY` is set) | Queried **always in BRL**; USD derived from FX so toggling currency hits cache, not upstream |
| USD / EUR / gold | AwesomeAPI (`USD-BRL`, `EUR-BRL`, `XAU-BRL`) | Gold shown **per gram** (troy ounce = 31.1034768 g) |
| Ibovespa | Yahoo `^BVSP` | Also `GC=F` as gold reserve |
| USD/BRL | BCB SGS **10813** (dólar comercial, venda); Yahoo `BRL=X` fallback | 240 s cache; two points fetched to compute day change |
| Selic / IPCA | BCB SGS (`api.bcb.gov.br/dados/serie/bcdata.sgs`) | No key |
| Dividends | Yahoo `chart?events=div` — web `/api/app/dividends`, desktop via `ApiDividendService` | Yield 12m, total paid, cadence, income projection |
| News | RSS: G1, CNN Brasil, InfoMoney, Google News | Three cuts: Brasil, Economia, Mundo |

Rate-limit behavior: 429/503 retried once honoring `Retry-After` with a cap;
CoinGecko serves its last good response (≤15 min) instead of an error card; the
message tells the user to wait a few seconds.

## Environment variables (`web/lib/env.ts`, template `web/.env.local.example`)

| Variable | Required | Purpose |
| --- | --- | --- |
| `NEXT_PUBLIC_SUPABASE_URL` | yes | Supabase project URL |
| `NEXT_PUBLIC_SUPABASE_ANON_KEY` | yes | Publishable/anon key (browser-safe) |
| `SUPABASE_SERVICE_ROLE_KEY` | server only | Admin client: `alert_events` inserts, `profiles` reads in the cron |
| `CRON_SECRET` | for cron | `Authorization: Bearer` on `/api/alerts/check` |
| `BRAPI_TOKEN` | no | Makes Brapi the primary B3 provider |
| `COINGECKO_API_KEY` | no | Higher CoinGecko limits |
| `NEXT_PUBLIC_SITE_URL` | no | Only to force another e-mail domain; default comes from the request |
| `EMAIL_PROVIDER` | no | `resend` (default) or `smtp` |
| `RESEND_API_KEY`, `RESEND_FROM` | no | Resend delivery |
| `SMTP_HOST`, `SMTP_PORT`, `SMTP_SECURE`, `SMTP_USER`, `SMTP_PASS`, `SMTP_FROM` | no | SMTP delivery (Gmail app password works) |

`requireServerEnv(name)` throws a pt-BR message naming the variable and where to
set it — only from inside handlers/actions, never at module top level (the build
evaluates modules on the edge).

`getEmailSender()` falls back across providers: if `EMAIL_PROVIDER=resend` but
only SMTP credentials exist (or vice versa), it uses the one that is configured
rather than failing.

## Desktop configuration precedence

Weakest → strongest:

1. `appsettings.defaults.json` — **versioned**, public only (`ApiBaseUrl`,
   `AlertPollMinutes`). Since 1.3.3 the Supabase URL/anon key are **not** part of
   the package: hosted mode authenticates through `/api/app/auth/*` and reads the
   user's rows through `/api/app/portfolio|favorites|alerts`.
2. `appsettings.json` — optional, per-machine, **git-ignored**, copied to output
   when present (`Condition="Exists('appsettings.json')"`).
3. Environment variables prefixed `BOLSAMONITOR_`.

`ApiBaseUrl` filled ⇒ **hosted** mode (release default,
`https://bolsa-monitor.vercel.app`). Empty ⇒ **direct** mode. `--demo` wins over
everything.

## Database / migrations

| File | Creates |
| --- | --- |
| `0001_init.sql` | `asset_type`, `alert_condition`, `profiles`, `portfolio`, `price_alerts`, `alert_events`, triggers (`set_updated_at`, `handle_new_user`), RLS, grants |
| `0002_favorites.sql` | `favorites`, RLS, uniqueness, grants |

Applied **manually** in the Supabase SQL Editor, in that order. Both are
idempotent and end with `notify pgrst, 'reload schema'`. No CLI, no
service-role automation in the day-to-day flow.

## Dev setup

```powershell
# web
cd web
npm install
copy .env.local.example .env.local   # fill Supabase keys
npm run dev                          # http://localhost:3000

# desktop
dotnet build desktop/BolsaMonitor.slnx
dotnet run --project desktop/src/BolsaMonitor.Desktop -- --demo
dotnet test desktop/src/BolsaMonitor.Core.Tests
```

## Verification gates before shipping

| Gate | Command |
| --- | --- |
| Web types | `cd web; npx tsc --noEmit` |
| Web lint | `cd web; npm run lint` |
| Web build | `cd web; npm run build` |
| Desktop build | `dotnet build desktop/BolsaMonitor.slnx` |
| Desktop tests | `dotnet test desktop/src/BolsaMonitor.Core.Tests` — **115/115** |

Machine quirk: the shell is **PowerShell 5.1**. Commands must be single-line
with `;` separators — `&` is a parse error and `&&` does not work. Inline
PowerShell that contains `$` also gets mangled through `execute_command`, so
anything with variables goes into a `.ps1` file first.

## Constraints and gotchas

1. **Deploy order** — web first (`/api/app/*`, `/api/fx`, `/api/app/dividends`),
   desktop package second. A premature `.zip` opens but sits at "aguardando
   cotação".
2. **Supabase URL allow-list** — unless `https://bolsa-monitor.vercel.app/**`
   and `http://localhost:3000/**` are in *Authentication → URL Configuration*,
   confirmation e-mails point to localhost no matter what the app sends. Site
   URL must never be localhost in production.
3. **`proxy.ts`, not `middleware.ts`** — Next 16 renamed it. Do not add a
   `middleware.ts`.
4. **`/api/app/*` bypasses cookie auth** deliberately; the bearer token is the
   identity there. Do not add a session check.
5. **`avg_price` is BRL, always** — never write a converted value back.
6. **Crypto rows must carry `crypto_id`** — DB CHECK enforces it; resolve via
   CoinGecko first (`withResolvedCryptoId`).
7. **No keys at all in the desktop package** — audit before publishing. Since
   1.3.3 the package carries only `ApiBaseUrl`: no provider key, no SMTP/Resend
   credential, no Supabase URL/anon key. Scan the publish output for the real
   project ref and the anon key as well — a hit there is a regression, not a
   false positive.
8. **`.gitignore` only sweeps `.tmp-*`** (leading dot) at the repo root, so any
   scratch file must start with `.tmp-` to stay out of git. Do not leave loose
   `tmp-*.mjs` files behind — they are not ignored.
9. **`replace_in_file` does not match inside `memory-bank/*.md`** (CRLF +
   encoding mismatch on these files, even for ASCII-only fragments). Rewrite
   those files with `write_to_file` instead of trying repeatedly.
## Atualização 2026-12-08 — cadastro sem confirmação por e-mail

Muda o que estava escrito acima em dois pontos:

1. **Variáveis de ambiente:** `NEXT_PUBLIC_SITE_URL` **não existe mais** (saiu
   de `lib/env.ts` e de `.env.local.example`). Ela só servia para montar o link
   do e-mail de confirmação, e o módulo que a lia (`lib/config/site-url.ts`) foi
   removido. `SUPABASE_SERVICE_ROLE_KEY` deixou de ser "só cron": agora é
   **obrigatória para o cadastro**, porque é a Admin API que cria o usuário com
   `email_confirm: true`.

2. **Gotcha #2 (allow-list de URL no Supabase)** só vale para e-mails que o
   GoTrue ainda envie por conta própria (ex.: recuperação de senha disparada
   pelo painel). O cadastro do app **não envia e-mail nenhum**, então *Site URL*
   e *Redirect URLs* não influenciam mais a criação de conta.

Fluxo atual: `web/app/actions/auth.ts` (Server Action `signUpAction`) →
`web/lib/auth/account-creation.ts` (`admin.auth.admin.createUser` com
`email_confirm: true`) → `signInWithPassword` → `redirect('/painel')`. Sem
service role, cai em `signUp` e só aceita o resultado quando a sessão volta
preenchida (projeto com confirmação desligada).

Removidos: `lib/auth/confirmation-email.ts`, `lib/email/confirmation-template.ts`,
`lib/config/site-url.ts`. `lib/email` continua responsável **apenas** pelo e-mail
de alerta de preço.

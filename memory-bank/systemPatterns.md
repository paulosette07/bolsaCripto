# System Patterns — Bolsa Monitor

## 1. Two clients, one domain, one database

```
        ┌──────────────────────────┐        ┌───────────────────────────┐
        │  web/  Next.js 16        │        │  desktop/  WPF .NET 8     │
        │  App Router, RSC         │        │  MVVM, LiveCharts         │
        └───────────┬──────────────┘        └─────────────┬─────────────┘
                    │                                     │
      cookie session│                    ┌────────────────┴───────────────┐
                    │                    │                                │
                    ▼                    ▼                                ▼
        ┌───────────────────┐   ┌──────────────────┐         ┌────────────────────┐
        │ /api/app/*        │◄──│ bearer token      │         │ Supabase (direct)  │
        │ (server-side      │   │ (user's own)      │         │ portfolio/favorites│
        │  providers)       │   └──────────────────┘         │ price_alerts       │
        └─────────┬─────────┘                                └─────────┬──────────┘
                  │                                                    │
                  ▼                                                    ▼
   Brapi / Yahoo / CoinGecko / BCB / RSS                    Postgres + RLS + GoTrue
                  ▲
                  │ same modules used by web pages and cron
        ┌─────────┴──────────┐
        │ web/lib/market/*   │
        │ web/lib/alerts/run │
        └────────────────────┘
```

Two rules make this work:

1. **All market knowledge lives behind one facade**, `web/lib/market/index.ts`.
   Pages, API routes and the cron talk only to that module; swapping a provider
   never reaches a screen.
2. **The desktop hosted mode never touches a provider.** It calls
   `/api/app/*` with `Authorization: Bearer <supabase access_token>`, so the
   release carries no credential at all.

## 2. Web layering

```
app/(app)/<route>/page.tsx      Server Components — fetch, compute, render
app/actions/*.ts                Server Actions — mutations (portfolio, alerts, favorites, settings, auth)
app/api/*/route.ts              JSON endpoints (browser + external clients)
components/*                    Presentational, mostly client where interactive
lib/*                           Pure / server-only logic — no React
supabase/migrations/*.sql       Schema, applied by hand
proxy.ts                        Next 16 middleware replacement
```

### Key module map (`web/lib`)

| Module | Responsibility |
| --- | --- |
| `env.ts` | Central env access; `publicEnv` (browser-safe), `requireServerEnv`, `isSupabaseConfigured`, `brapiToken`, `cronSecret`, `emailProvider` |
| `market/index.ts` | Facade: `getQuotes`, `getQuoteMap`, `getQuoteMapPartial`, `getHistory`, `getSingleQuote`, `searchAssets`, `assetKey` |
| `market/stocks.ts` | B3 provider choice: Brapi when `BRAPI_TOKEN`, else Yahoo; fallback either way |
| `market/coingecko.ts` | Crypto quotes/history/search, **always queried in BRL**, USD derived from FX |
| `market/yahoo.ts` | Yahoo chart/quote (no key): stocks fallback, `^BVSP`, `BRL=X`, dividends |
| `market/fx.ts` | USD/BRL: BCB SGS 10813, Yahoo `BRL=X` fallback, 240 s cache, `rate: null` when both fail |
| `market/macro.ts` | AwesomeAPI (USD/EUR/XAU) + Yahoo (`^BVSP`, `GC=F`), gold per gram |
| `market/rates.ts` | BCB SGS Selic + IPCA |
| `market/news/*` | RSS feeds (G1, CNN Brasil, InfoMoney, Google News), parser, text cleanup |
| `market/fundamentals.ts` | Dividends from Yahoo `chart?events=div`; `computeDividendMetrics` is pure |
| `market/http.ts` | `MarketDataError`, `toMarketErrorMessage`, 429/503 retry with `Retry-After` |
| `money.ts` | The currency rule: `displayCurrencyFor`, `convertAmount`, `amountInBrl`, `quoteForDisplay`, `quoteMapForDisplay` |
| `portfolio.ts` | Pure portfolio math: `buildPositions`, `summarizePositions`, `withWeights`, `mergeAveragePrice` |
| `format.ts` | pt-BR number/percent/date formatting, `toNumber` |
| `alerts/run.ts` | The alert engine (atomic claim, event log, rollback) — shared by cron and `/api/app/alerts/check` |
| `preferences/display-currency.ts` | Cookie `bm-display-currency` (1 year, httpOnly); `getMoneyContext()` |
| `auth/bearer.ts` | Validates the desktop's bearer token against GoTrue |
| `app-api/parse.ts` | Shared validation for `/api/app/*` bodies (`MAX_ASSETS_PER_REQUEST = 60`) |

## 3. The currency rule (the single most important invariant)

`web/lib/money.ts` is the law:

- `BASE_CURRENCY = 'BRL'`. `portfolio.avg_price` is **always stored in BRL**, for
  stocks *and* crypto. Crypto conversion happens on read (`buildPositions`).
- `displayCurrencyFor(assetType, preference)` → the preference for `crypto`,
  `'BRL'` for everything else.
- `convertAmount` **falls back to the input value** when the rate is missing —
  the caller keeps the original label. `amountInBrl` does the opposite: without
  a rate it returns `null`, because a BRL total built from a guessed rate would
  corrupt allocation.
- `quoteInCurrency` converts price, `changeValue` **and** `previousClose`
  together; converting only the price would show a day change in two units.
- `summarizePositions` returns `stocks` (BRL) and `crypto` (preference) as
  independent `GroupSummary`s, plus `totalValueBrl` and `valueByAssetTypeBrl`
  for comparisons only.

`web/lib/portfolio.ts` day change uses `price / (1 + changePercent/100)` to
recover the previous close — **not** `price * (1 - pct/100)`, which
overestimates the high. The desktop's `PortfolioCalculator` reproduces this
exactly.

## 4. Failure isolation (partial success as a pattern)

| Pattern | Where | Why |
| --- | --- | --- |
| `getQuoteMapPartial` | `market/index.ts` | Fetches stocks and crypto separately with `Promise.allSettled`; a CoinGecko 429 no longer blanks the B3 prices |
| Provider fallback | `market/stocks.ts`, `market/fx.ts` | Brapi → Yahoo; BCB → Yahoo. Without `BRAPI_TOKEN` it skips Brapi entirely (no doomed 401) |
| Single-currency source | `market/coingecko.ts` | Always `vs_currency=brl`, USD derived from FX, so toggling currency hits the cache instead of a new upstream call (this fixed the HTTP 429 on toggle) |
| Per-block degradation | dashboard macro/news components | Each block renders only if its data arrived; a dead feed simply removes a card |
| Silent favorite | `app/actions/favorites.ts` | A failed favorite must not take down `/mercado` |
| FX bar "—" | `app/(app)/layout.tsx` + `fx-bar.tsx` | `loadFx()` catches and returns `null` |

## 5. Alert execution: two callers, one engine

`web/lib/alerts/run.ts` (`runAlertCheck`) is the only implementation.

1. Read active alerts (`limit 500`), optionally filtered by `userId`.
2. Fetch all needed quotes in one batch with `noStore: true`.
3. If the condition is met, perform an **atomic claim**: `UPDATE` setting
   `last_notified_at` with a `.or('last_notified_at.is.null,last_notified_at.lt.<cutoff>')`
   guard and `.select('id')`. Only the caller that changes the row sends e-mail.
4. Insert into `alert_events` with `sent_via` (`cron` | `desktop` | `email`) and
   `status` (`sent` | `failed`).
5. On send failure, **restore** the previous `last_notified_at` so the next run
   retries.

Callers:

- **Cron**: `GET/POST /api/alerts/check`, `Authorization: Bearer $CRON_SECRET`,
  scheduled in `web/vercel.json` (`0 13 * * *`) and by GitHub Actions
  (`web/.github/workflows/alerts-cron.yml`).
- **Desktop (hosted)**: `POST /api/app/alerts/check`, bearer user token, scoped
  with `userId` so a user can only trigger their own alerts.
- **Desktop (direct/demo)**: `AlertMonitor` inside the app, same claim semantics.

## 6. Authentication: two paths, one identity

**Web — cookie session.** `proxy.ts` (Next 16 replaced `middleware.ts`) renews
the Supabase session on every request, redirects unauthenticated users away from
`/painel|/mercado|/carteira|/alertas`, and sends logged-in users from
`/login|/cadastro` to `/painel`. `app/(app)/layout.tsx` is the second barrier and
also blocks accounts without `email_confirmed_at`. The former `/configuracoes`
is not in `PROTECTED_ROUTES` yet — it is protected by the layout, not the proxy.

**Desktop — bearer token.** `lib/auth/bearer.ts` validates the token with
`supabase.auth.getUser(token)` using the publishable key only. `proxy.ts`
short-circuits `/api/app/*` so it does not consult the cookie session.

**E-mail link recovery.** `lib/auth/email-link-recovery.ts` + `proxy.ts`:
if a `?code=` or `?token_hash=` lands on any other route (Supabase dropped
`emailRedirectTo` because the domain was not allow-listed), the request is
redirected to `/auth/callback` or `/auth/confirm` instead of stranding the user.
The e-mail domain comes from the request itself (`lib/config/site-url.ts`), so a
build from a dev `.env.local` no longer emits localhost links.

## 7. Desktop architecture (WPF, MVVM)

```
App.xaml.cs                  Composition root — the ONLY place the three modes are chosen
 ├── ReadOnly options: appsettings.defaults.json → appsettings.json → BOLSAMONITOR_* env
 ├── isDemo (--demo)          → Demo* implementations, in-memory identity
 ├── options.UseHostedApi     → Api* services (/api/app/*), Supabase repos
 └── otherwise (direct)       → BrapiClient/CoinGeckoClient/YahooClient/BCB, Supabase repos
ViewModels/  (CommunityToolkit.Mvvm)
Views/       XAML + code-behind for chart hosting
Core/        No WPF reference — testable, reusable
```

Three modes, one rule: **nothing above `App.xaml.cs` knows where a number came
from.** ViewModels receive `IMarketService`, `IMacroService`, `INewsService`,
`IUsdRateService`, `IAlertRunner` and that is it.

- `BolsaMonitor.Core` targets `net8.0` with no WPF — that is why `dotnet test`
  can run it.
- `IAlertRunner` is the seam that fixed the 1.3.2 crash: `AlertsViewModel`
  asked for the concrete `AlertMonitor`, which hosted mode does not register.
- `appsettings.defaults.json` is versioned and carries **only** `ApiBaseUrl` +
  `AlertPollMinutes`. Since 1.3.3 there is no Supabase URL/key in the package:
  login, session renewal and the user's rows all go through `/api/app/*`, and
  `ISessionService` (`ApiAuthGateway` hosted / `SupabaseGateway` direct) is the
  seam that lets both work.
- `LEIA-ME.txt` is linked into the build output (`..\..\LEIA-ME.txt`), so the
  published `.zip` already contains the instructions.

## 8. Data model

```
profiles(id → auth.users, email, full_name, timestamps)
portfolio(id, user_id, ticker, asset_type, crypto_id, quantity numeric(28,8),
          avg_price numeric(18,8) /* BRL */, notes, timestamps)
          unique(user_id, ticker, asset_type)
price_alerts(id, user_id, ticker, asset_type, crypto_id, condition, target_price,
             is_active, cooldown_minutes 5..10080, last_notified_at,
             last_checked_price, timestamps)
alert_events(id, alert_id, user_id, ticker, asset_type, condition, target_price,
             price_at_trigger, sent_via∈(email,cron,desktop),
             provider, status∈(sent,failed), error_message, created_at)  -- immutable
favorites(id, user_id, ticker, asset_type, crypto_id, created_at)
          unique(user_id, ticker, asset_type); max 12 enforced in app code
```

- Enums: `asset_type ∈ (stock, crypto)`, `alert_condition ∈ (above, below)`.
- Every table has RLS keyed on `auth.uid()`. `alert_events` is read-only for
  users; writes go through `service_role` (`lib/supabase/admin.ts`).
- `numeric(28,8)` for `quantity` — crypto fractions down to 1 satoshi, no float.
- `ticker` must be uppercase, 1–20 chars (CHECK constraint).
- A crypto row **must** carry `crypto_id` (CoinGecko canonical id).
- `handle_new_user()` trigger mirrors `auth.users` into `profiles` on signup.
- Both migration files end with `notify pgrst, 'reload schema'` to avoid
  PGRST205 after creating tables.

## 9. Caching and refresh

| Constant | Value | Meaning |
| --- | --- | --- |
| `REFRESH_INTERVAL_MINUTES` | 5 | Client `router.refresh()` cadence on Painel/Mercado/Carteira |
| `AutoRefreshMinutes` (desktop) | 5 | `DispatcherTimer` in `MainWindow` reloads the open page + FX ticker, silently |
| `QUOTE_REVALIDATE_SECONDS` | 240 | Server cache slightly shorter than the refresh |
| FX cache | 240 s | `market/fx.ts` `revalidate` |
| Macro/news API cache | 120 s | `/api/macro`, `/api/news` |

The desktop mirrors this cadence with its own clock rather than a browser timer:
`MainWindow.xaml.cs` keeps a `DispatcherTimer` per concern (`AutoRefreshMinutes`
for data, `AlertPollMinutes` for alerts), and the tick calls
`ShellViewModel.AutoRefreshAsync`. That method routes through
`PageViewModel.RefreshInBackgroundAsync`, which runs the very same `LoadAsync`
without `IsBusy` — so a reload never blinks a spinner, never disables an input
and never replaces a price with an error. ViewModels stay free of WPF: the
Dispatcher lives in the window, the pages only expose "load", "load quietly",
`LastLoadedAt` and a `BackgroundRefreshFailed` event that the shell turns into
the "Sem atualização às HH:mm" status line. Minimising pauses both timers;
restoring reloads immediately.

`components/layout/auto-refresh.tsx` drives the client timer and restarts it
when the tab regains focus. Alert checks use `noStore: true` — they need the
price of *now*, not a cached one.

## 10. Conventions in this codebase

- **pt-BR** for user-facing strings, comments and domain identifiers.
- Pure logic is separated from I/O so it can be tested: `computeDividendMetrics`,
  `PortfolioCalculator`, `AlertEvaluator`, `RssParser`, `ApiJson`, `AccountJson`,
  `RowsJson`.
- `lib` modules that touch secrets start with `import 'server-only'`.
- Server Actions return a discriminated form state (`lib/forms/states.ts`).
- Default exports only for Next.js route/page files; everything else is named.
- Comments explain *why*, usually naming the bug they prevent.

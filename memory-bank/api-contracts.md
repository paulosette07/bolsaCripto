# API Contracts — Bolsa Monitor

Two families of endpoints: **browser/web** (cookie session) and **desktop**
(`/api/app/*`, bearer token). Both are wrapped by `proxy.ts`, which lets
`/api/app/*` through without consulting the cookie session.

## Authentication

| Family | How the caller proves identity | On failure |
| --- | --- | --- |
| `/api/*` (web) | Supabase cookie session (`getCurrentUser()`) | `401 { error: 'Não autenticado.' }` |
| `/api/app/*` | `Authorization: Bearer <supabase access_token>` via `getUserFromBearer` (identity) or `getSessionFromBearer` (identity **and** token, for the routes that query PostgREST as the user) | `401` from `unauthorizedResponse()` |
| `/api/app/auth/sign-in`, `/api/app/auth/refresh` | none — they are how a session is obtained | `401 { error, emailNotConfirmed }`, `400` on bad body |
| `/api/alerts/check` | `Authorization: Bearer <CRON_SECRET>`, compared with `timingSafeEqual` | `401 { error: 'Não autorizado.' }`; **fails closed** when `CRON_SECRET` is empty |
| `/api/fx` | public by design | — |

## `/api/app/*` — the desktop API

All routes: `runtime = 'nodejs'`, `dynamic = 'force-dynamic'`. Bodies validated by
`web/lib/app-api/parse.ts`; `MAX_ASSETS_PER_REQUEST = 60`.

### `POST /api/app/quotes`

Request:
```json
{ "assets": [{ "ticker": "PETR4", "assetType": "stock", "cryptoId": null }],
  "currency": "BRL" }
```
- `assets` — 1..60 items. `ticker` non-empty string (upper-cased by the parser),
  `assetType ∈ {stock, crypto}`, `cryptoId` optional string.
- `currency` optional; absent ⇒ `BRL` (no cookie to consult).

Response `200`:
```json
{ "quotes": [ /* Quote[] */ ], "currency": "BRL" }
```
- Stocks always come back in BRL; crypto in `currency`.
- `currency: 'USD'` triggers an FX lookup (`getUsdBrlRate`); if the rate is
  unavailable `usdBrl` is `null` and values stay in their source currency.

Errors: `401` unauthenticated · `400` malformed body (any single invalid entry
invalidates the whole batch — never a partial list) · `502`
`{ error: toMarketErrorMessage(error) }`.

### `GET /api/app/history`

Query: `ticker` (required) · `type` (required, `stock`|`crypto`) · `range`
(default `1mo`; one of `1d,5d,1mo,3mo,6mo,1y,max`) · `cryptoId` · `currency`.

Response `200`: `PriceHistory` — `{ ticker, assetType, cryptoId, currency, points[] }`.

Errors: `400` for missing ticker / bad type / bad range, `502` on provider failure.

### `GET /api/app/search?q=`

`q` shorter than 2 chars ⇒ `{ results: [] }` (no provider call). Provider errors
are swallowed: `{ results: AssetSearchResult[] }`, possibly empty.

### `GET /api/app/macro`

Response `200`: `{ quotes: MacroQuote[], rates: MacroRate[] }`. Each half is
fetched with `.catch(() => [])`, so one dead source still returns the other.
Never errors on provider failure.

### `GET /api/app/news?scope=&limit=`

`scope ∈ {brasil, economia, mundo}` (default `brasil`) · `limit` default 6,
capped at 20, non-numeric falls back to the default.

Response `200`: `{ items: NewsItem[] }`. Provider failure ⇒ `{ items: [] }`.
Invalid `scope` ⇒ `400`.

### `GET /api/app/dividends?ticker=&price=`

`ticker` required (trimmed, upper-cased) · `price` optional, the **BRL** price the
client already holds. Added in 1.4.0 for the same reason `/api/app/quotes`
exists: the packaged Windows app never talks to Yahoo, so `chart?events=div` is
fetched by the server.

Response `200` — `DividendMetrics` from `web/lib/market/fundamentals.ts`:
```json
{ "ticker": "PETR4", "trailingTwelveMonths": 5.42, "dividendYield": 14.1,
  "paymentsLastYear": 4, "frequency": "quarterly", "averagePayment": 1.355,
  "lastPayment": { "date": "2026-08-21", "amount": 1.42 },
  "estimatedNextPayment": "2026-11-19",
  "history": [{ "date": "2026-08-21", "amount": 1.42 }],
  "hasDividends": true }
```

- `dividendYield` is computed over `price`; **without `price` it comes back
  `null`** — the server never invents a price to fill it. `averagePayment` is
  `null` when there were no payments in the window.
- `frequency ∈ {monthly, quarterly, semiannual, annual, irregular, none}` and is
  *inferred* from the gaps between payments (the provider only sends dates and
  amounts). `estimatedNextPayment` is the last payment plus the average gap.
- `history` is newest-first; everything is in BRL even when the quote is in USD.

Errors: `401` unauthenticated · `400 { error: 'Informe ?ticker=PETR4.' }` ·
`502 { error: 'Não foi possível carregar os proventos deste ativo agora.' }`.
The desktop side (`ApiDividendService`) turns any failure into `null`
and leaves the quote card standing — the dividend sheet is accessory.

### `POST /api/app/alerts/check`

No body. `maxDuration = 60`.

Runs `runAlertCheck({ userId: user.id, sentVia: 'desktop' })` — **the `userId`
comes from the token, never the body**, so a user can only trigger their own
alerts.

Response `200`:
```json
{ "ok": true, "alertsChecked": 0, "conditionsMet": 0, "emailsSent": 0,
  "emailsFailed": 0, "alertsWithoutQuote": 0, "errors": [] }
```
Errors: `401` unauthenticated · `500 { ok: false, error }`.

### Auth: `sign-in` / `refresh` / `sign-out`

Since 1.3.3 the Windows app no longer knows the Supabase project: login and
session renewal are these routes. The server talks to GoTrue with the anon key;
the client only ever holds the user's own tokens.

```
POST /api/app/auth/sign-in   { email, password }
POST /api/app/auth/refresh   { refreshToken }
POST /api/app/auth/sign-out  (bearer)
```

Response `200` (both sign-in and refresh):
```json
{ "accessToken": "…", "refreshToken": "…", "expiresAt": 1766000000,
  "user": { "id": "<uuid>", "email": "ana@exemplo.com", "fullName": "Ana Ribeiro" } }
```

- `expiresAt` is Unix **seconds**; the refresh token is rotated on every call, so
  the client must persist the pair it just received.
- `fullName` comes from `user_metadata.full_name`; `null` when absent.
- Errors: `401 { error, emailNotConfirmed }` with pt-BR text
  (`E-mail ou senha incorretos.`, `Confirme seu e-mail…`, `Sua sessão expirou…`),
  `400` on a missing field. Sign-out is best-effort and always `{ ok: true }`.

### User rows: `portfolio`, `favorites`, `alerts`

These replaced the desktop's direct PostgREST access. Every handler validates the
bearer token, then calls PostgREST with **that user's token** — no `service_role`
anywhere — so RLS still decides what each account sees. Responses carry the raw
DB rows (snake_case: `asset_type`, `avg_price`, `target_price`…).

| Route | Body | Response |
| --- | --- | --- |
| `GET /api/app/portfolio` | — | `{ positions: [] }` (asc by `created_at`) |
| `POST /api/app/portfolio` | `{ ticker, assetType, cryptoId, quantity, avgPrice, notes }` | `{ position }`, `409` on duplicates |
| `PATCH /api/app/portfolio/:id` | `{ quantity, avgPrice }` | `{ ok, position }`, `404` if not owned |
| `DELETE /api/app/portfolio/:id` | — | `{ ok: true }`, `404` if not owned |
| `GET /api/app/favorites` | — | `{ favorites: [] }` |
| `POST /api/app/favorites/toggle` | `{ ticker, assetType, cryptoId }` | `{ favorited: boolean }`, `409` at the 12 cap |
| `GET /api/app/alerts[?active=1]` | — | `{ alerts: [] }` (desc by `created_at`) |
| `POST /api/app/alerts` | `{ ticker, assetType, cryptoId, condition, targetPrice, cooldownMinutes }` | `{ alert }` |
| `PATCH /api/app/alerts/:id` | `{ isActive }` | `{ ok, alert }` |
| `DELETE /api/app/alerts/:id` | — | `{ ok: true }` |
| `GET /api/app/alerts/events?limit=` | — | `{ events: [] }` (default 20, cap 200) |

Validation mirrors the SQL constraints (`0001_init.sql`, `0002_favorites.sql`):
ticker upper-case 1..20, `quantity > 0`, `avgPrice >= 0` or null, crypto always
with `cryptoId`, cooldown 5..10080. `web/lib/app-api/write-request.ts` holds it.
Every query also filters `user_id=eq.<id>` explicitly — redundant with RLS, on
purpose.

## `/api/*` — browser-facing endpoints

### `POST /api/quotes`

Same body shape as `/api/app/quotes`, cookie auth. `currency` in the body wins;
without it the user's saved preference applies (`getMoneyContext()`).
Response: `{ quotes, currency }`. `401` unauthenticated · `400` bad JSON or bad
`assets` · `502` provider failure.

### `GET /api/quotes`

Diagnostic only: `{ currency, note }` — the currency the server would use for the
current session.

### `GET /api/history`

Query parameters as in `/api/app/history`, cookie auth.

### `GET /api/search?q=`

Unified B3 + crypto search for the web autocomplete.

### `GET /api/macro` · `GET /api/news`

Authenticated, 2-minute cache. Same payloads the Server Components use.

### `GET|POST /api/alerts/check`

Cron entry point. `maxDuration = 60`. Runs `runAlertCheck()` with the default
`sentVia: 'cron'`, i.e. all users' active alerts.

Response `200`: `{ ok: true, ...AlertRunSummary }`. `401` without the correct
`CRON_SECRET`.

Callers: `web/vercel.json` (`0 13 * * *` — daily, because the Vercel Hobby plan
allows one run per day) **and** `web/.github/workflows/alerts-cron.yml`
(`*/5 * * * *`). The workflow exists precisely to cover the intraday gap; it needs
the repo secrets `ALERTS_ENDPOINT` and `CRON_SECRET`, and fails loudly if either
is missing.

### `GET /api/fx`

Public. `revalidate = 240`, `cache-control: public, max-age=60, s-maxage=240,
stale-while-revalidate=300`.

Response `200`:
```json
{ "rate": 5.7487, "changePercent": -0.35, "referenceDate": "2026-11-29",
  "source": "bcb", "fetchedAt": "2026-11-29T19:45:00.000Z" }
```
`source ∈ {bcb, yahoo, none}`. When both sources fail: **still `200` with
`rate: null`** — the client shows "—" rather than treating it as an error.

The desktop **Settings** screen reads this route to show the day's rate with its
source and reference date — and, when the crypto preference is **Real**, it says
"não se aplica (cripto em reais)" instead, because displaying a rate would imply
a conversion that is not happening. The Real/Dólar choice itself is a client preference
(`PreferencesStore` → `%APPDATA%\BolsaMonitor\preferences.json`, one entry per
e-mail) and only reaches the server as the `currency` query/body field of
`/api/app/quotes` and `/api/app/history`.

## Alert engine semantics (`web/lib/alerts/run.ts`)

`AlertRunSummary = { alertsChecked, conditionsMet, emailsSent, emailsFailed,
alertsWithoutQuote, errors }` — `errors` is capped at `MAX_ERRORS_REPORTED = 20`.

Order of operations per alert:

1. Quote missing ⇒ `alertsWithoutQuote++`, skip.
2. Condition not met ⇒ update `last_checked_price`, skip.
3. Condition met ⇒ **atomic claim** (`last_notified_at` guarded by
   `.or('last_notified_at.is.null,last_notified_at.lt.<cutoff>')`).
   Row not changed ⇒ another process already notified; skip silently.
4. Recipient or sender missing ⇒ insert `alert_events` with `status:'failed'`,
   **restore `last_notified_at`**, so the alert is not "spent".
5. Send fails ⇒ insert `alert_events` `failed`, restore `last_notified_at`.
6. Send succeeds ⇒ insert `alert_events` `sent` with the provider name.

Consequence: the same alert never produces two e-mails, even when the cron and
the desktop run in the same minute.

## Contract tests

`desktop/src/BolsaMonitor.Core.Tests/` pins the JSON shape of `/api/app/*`:
`ApiJsonTests` (quotes, history, search, macro, news, FX, alert summary, dividend
metrics, `POST /api/app/quotes` body), `AccountJsonTests` (session payload and
the sign-in/refresh bodies), `RowsJsonTests` (portfolio, favorites, alerts and
their request bodies) and `DividendCalculatorTests` (cadence inference, yield
over price, projection, empty history). **115 tests in total.**

**Any change to a field name in `web/app/api/app/*`, in
`web/lib/market/fundamentals.ts` or in `web/lib/market/fx-snapshot.ts` must be
mirrored here**, or the published desktop breaks in production with a green
build.


### `GET /api/app/asset-insights` (added in 1.12.0)

Authenticated (`Authorization: Bearer <token>`, `401` without a valid token).
Query: `ticker` (required), `type` (`stock` | `crypto`), optional `cryptoId`, `name`, `price`, `currency` (`BRL` | `USD`, ignored for `stock` which stays `BRL`).

Response `200`: `AssetInsights` (`web/lib/market/insights-types.ts`, parsed by `AssetInsightsJson` and covered by `AssetInsightsJsonTests`):
- `stock`: fundamentals (`marketCap`, `dividendYield`, `payoutRatio`, `peRatio`, `priceToBook`, `evToEbitda`, `roe`, `profitMargin`, `revenueGrowth`, `debtToEquity`, `eps`, `beta`, `fiftyTwoWeekLow`, `fiftyTwoWeekHigh`, `dayLow`, `dayHigh`, `volume`, `sector`, `industry`, `employees`, `website`, `summary`) + `analysts` (`recommendationKey`, `recommendationMean`, `analystCount`, `targetLow`, `targetMean`, `targetHigh`, `upsidePercent`, `strongBuy`, `buy`, `hold`, `sell`, `strongSell`).
- `crypto`: tokenomics & sentiment (`marketCapRank`, `marketCap`, `fullyDilutedValuation`, `volume24h`, `volumeToMarketCap`, `circulatingSupply`, `totalSupply`, `maxSupply`, `supplyIssuedPercent`, `ath`, `athChangePercent`, `athDate`, `atl`, `atlChangePercent`, `atlDate`, `change7d`, `change30d`, `change1y`, `sentimentUpPercent`, `sentimentDownPercent`, `fearGreedValue`, `fearGreedLabel`, `categories`, `genesisDate`, `website`, `summary`).
- `news`: array of `{ id, title, url, source, publishedAt }` (up to 6 pt-BR Google News RSS items filtered for the asset).
- Fault-tolerant: each upstream source fails independently without taking down the response or the quote.

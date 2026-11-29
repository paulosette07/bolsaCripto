# API Contracts — Bolsa Monitor

Two families of endpoints: **browser/web** (cookie session) and **desktop**
(`/api/app/*`, bearer token). Both are wrapped by `proxy.ts`, which lets
`/api/app/*` through without consulting the cookie session.

## Authentication

| Family | How the caller proves identity | On failure |
| --- | --- | --- |
| `/api/*` (web) | Supabase cookie session (`getCurrentUser()`) | `401 { error: 'Não autenticado.' }` |
| `/api/app/*` | `Authorization: Bearer <supabase access_token>` via `getUserFromBearer` | `401` from `unauthorizedResponse()` |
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

`desktop/src/BolsaMonitor.Core.Tests/ApiJsonTests.cs` (18 cases) pins the JSON
shape of `/api/app/*`: quotes, history, search, macro, news, FX, alert summary
and the `POST /api/app/quotes` request body.

**Any change to a field name in `web/app/api/app/*` or
`web/lib/market/fx-snapshot.ts` must be mirrored here**, or the published desktop
breaks in production with a green build.

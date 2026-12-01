# Project Brief — Bolsa Monitor

## What this is

A Brazilian market monitor for B3 stocks/REITs (FIIs) and cryptocurrencies, with
portfolio tracking, price alerts by e-mail and a market/news dashboard. Two
clients share one domain and one Supabase database:

```
bolsa/
├── web/      Next.js 16 (App Router) + Supabase — deployed on Vercel
└── desktop/  WPF (.NET 8) + LiveCharts — Windows application
```

- Repository: `https://github.com/paulosette07/bolsaCripto` (branch `main`)
- Web production URL: `https://bolsa-monitor.vercel.app`
- Current release: **desktop v1.3.3** (tag `v1.3.3`; work in progress on top of
  `8b110b5`)
- Language of the product and of all user-facing text: **Portuguese (pt-BR)**.
  Code identifiers and comments are also pt-BR in the domain layer.

## Core requirements

1. **Quotes for B3 and crypto** — ticker, price, day change, historical chart.
   B3 via Brapi or Yahoo; crypto via CoinGecko.
2. **Portfolio (carteira)** — exact quantity of shares or crypto fractions,
   average price, profit/loss.
3. **Price alerts** — target price with `above`/`below` condition, e-mail
   delivery, cooldown, immutable event log.
4. **Dashboard** — day indicators (USD, EUR, gold per gram, Ibovespa), BCB rates
   (Selic, IPCA), news in three cuts (Brasil, Economia, Mundo).
5. **Favorites** — up to 12 assets per user, shown as cards in the market screen,
   shared by web and desktop.
6. **Same account everywhere** — web and desktop read/write the same Supabase
   rows; a portfolio position created in one appears in the other.

## Scope boundaries (explicit, load-bearing decisions)

- **The desktop release ships with no keys at all.** No Brapi token, no
  CoinGecko key, no Resend/SMTP credential, no Supabase service key **and, since
  1.3.3, no Supabase URL/anon key either**. Market data, e-mail delivery, login
  and the user's own rows (portfolio, favorites, alerts) all go through
  `/api/app/*`, authenticated by the end user's own bearer token; the server is
  the only place that knows the Supabase project. The package carries a single
  value: `ApiBaseUrl`.
- **Currency is asymmetric on purpose.** Stocks/FIIs are *always* in BRL —
  price, market value, profit. Only **crypto** follows the user's Real/Dólar
  preference. Converting a B3 paper would display a number that is never
  traded.
- **Portfolio is split into two summaries** (`stocks` in BRL, `crypto` in the
  chosen currency). Summing dollars and reais into one figure would be a lie.
  Comparisons (allocation bar, position ranking) convert both to BRL with the
  day's PTAX via `marketValueBrl`.
- **No invented exchange rates.** If BCB and Yahoo both fail, rates come back
  `null` and values stay in their source currency.
- **No migration CLI.** Migrations are applied manually in the Supabase SQL
  Editor; both files are idempotent.
- **One failing source must not blank the screen.** B3 and crypto are fetched in
  separate calls; a CoinGecko 429 cannot zero the stock prices. Same for macro
  blocks and news feeds.

## Non-goals

- No investment recommendation, no trading, no order execution.
- No separate desktop account system — login is the site's Supabase auth.
- No server-side rendering of the desktop app; it is a thick client.

## Success criteria

- `web`: `npx tsc --noEmit`, `npm run lint`, `npm run build` clean.
- `desktop`: `dotnet build desktop/BolsaMonitor.slnx` and
  `dotnet test desktop/src/BolsaMonitor.Core.Tests` — **102/102** passing.
- Published desktop `.exe` opens, logs in with a real site account and shows
  live data (verified in 1.3.2 on a clean machine).
- Deploy order matters: **web first, desktop package second**, because the
  hosted desktop depends on `/api/app/*` and `/api/fx`.

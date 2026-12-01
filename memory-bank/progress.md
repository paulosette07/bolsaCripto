# Progress — Bolsa Monitor

Legend: ✅ done and verified · 🟡 done, needs a re-check · ⬜ not started

## Web (`web/`)

| Area | State | Where |
| --- | --- | --- |
| Auth: login, signup, e-mail confirmation, callback/confirm routes | ✅ | `app/(auth)/*`, `app/auth/callback`, `app/auth/confirm` |
| E-mail link recovery for `?code=`/`?token_hash=` landing on any route | ✅ | `lib/auth/email-link-recovery.ts`, `proxy.ts` |
| Session renewal + route guards | ✅ | `proxy.ts`, `app/(app)/layout.tsx` |
| Painel: 4 macro indicators, Selic/IPCA, portfolio summary, news cuts, chart | ✅ | `app/(app)/painel/page.tsx` |
| Mercado: quote, range chart, favorites strip, crypto Real/Dólar toggle | ✅ | `app/(app)/mercado/page.tsx` |
| Carteira: positions, average price, profit, allocation bar | ✅ | `app/(app)/carteira/page.tsx`, `lib/portfolio.ts` |
| Alertas: create/toggle/delete, last checked price, event history | ✅ | `app/(app)/alertas/page.tsx`, `app/actions/alerts.ts` |
| Configurações: crypto currency, FX rate with source/date, refresh cadence | ✅ | `app/(app)/configuracoes/page.tsx` |
| Favoritos: star toggle, cards, 12-asset cap, shared with desktop | ✅ | `app/actions/favorites.ts`, `components/market/favorite-*` |
| Proventos: yield 12m, total paid, cadence, income projection | ✅ | `lib/market/fundamentals.ts`, `components/market/dividend-card.tsx` |
| Auto refresh every 5 min + manual Atualizar | ✅ | `lib/market/refresh.ts`, `components/layout/auto-refresh.tsx` |
| B3 provider fallback Brapi → Yahoo | ✅ | `lib/market/stocks.ts` |
| Crypto in one currency (BRL) with derived USD; 429 handling | ✅ | `lib/market/coingecko.ts`, `lib/market/http.ts` |
| FX: BCB SGS 10813 → Yahoo `BRL=X`, `null` when both fail | ✅ | `lib/market/fx.ts`, `app/api/fx/route.ts` (public) |
| Macro + news + BCB rates endpoints with 2-min cache | ✅ | `app/api/macro`, `app/api/news`, `lib/market/macro.ts`, `lib/market/rates.ts`, `lib/news/*` |
| Alert engine with atomic claim and rollback | ✅ | `lib/alerts/run.ts` |
| Cron endpoint protected by `CRON_SECRET` | ✅ | `app/api/alerts/check/route.ts` |
| Vercel cron (`0 13 * * *`) + GitHub Actions workflow | ✅ | `vercel.json`, `.github/workflows/alerts-cron.yml` |
| Desktop API `/api/app/*` with bearer auth | ✅ | `app/api/app/{quotes,history,search,macro,news,alerts/check}` + `auth/{sign-in,refresh,sign-out}` + `portfolio`, `favorites`, `alerts`, `alerts/events` |
| Migrations `0001_init.sql`, `0002_favorites.sql` | ✅ (applied manually) | `supabase/migrations/` |

## Desktop (`desktop/`)

| Area | State | Where |
| --- | --- | --- |
| Three DI modes (hosted / direct / demo), chosen only in `App.xaml.cs` | ✅ | `App.xaml.cs` |
| Hosted mode against `/api/app/*` with the user's token | ✅ | `Core/Api/*` |
| Direct mode against Brapi / CoinGecko / Yahoo / BCB | ✅ | `Core/Market/*` |
| Demo mode, no network | ✅ | `Desktop/Demo/*` |
| Session seam: `ISessionService` (ApiAuthGateway hosted / SupabaseGateway direct/demo) | ✅ | `Core/Data/ISessionService.cs`, `Core/Api/ApiAuthGateway.cs` |
| No Supabase key in the package: login, refresh and user rows via `/api/app/*` | ✅ | `Core/Api/ApiClient.cs`, `Core/Data/Api*Repository.cs` |
| Login, session persistence (DPAPI), logout back to login | ✅ fixed 2026-11-29 and **verified on the published 1.3.3 package** 2026-12-01 (login → reopen logged in → Sair → login, process never exits) | `LoginViewModel`, `SessionStore`, `App.xaml.cs` |
| `IAlertRunner` injection (the 1.3.2 fix) | ✅ | `Core/Alerts/IAlertRunner.cs`, `ViewModels/AlertsViewModel.cs` |
| Painel with macro strip, news tabs, BCB rates | ✅ | `Views/DashboardView.xaml`, `ViewModels/DashboardViewModel.cs` |
| Mercado with chart, favorites strip, Real/Dólar toggle | ✅ | `Views/MarketView.xaml`, `ViewModels/MarketViewModel.cs` |
| Carteira with parity to `web/lib/portfolio.ts` | ✅ | `Core/Portfolio/PortfolioCalculator.cs` |
| Alertas: local monitor (direct/demo) vs server runner (hosted) | ✅ | `Core/Alerts/AlertMonitor.cs`, `ApiAlertRunner.cs` |
| FX bar on every screen, including login | ✅ | `Views/RateTickerBar.xaml`, `ViewModels/RateTickerViewModel.cs` |
| Dark theme with custom ComboBox/ScrollBar templates | ✅ | `Resources/Theme.xaml` |
| `LEIA-ME.txt` shipped inside the package | ✅ | csproj `<None Include="..\..\LEIA-ME.txt" Link="LEIA-ME.txt">` |
| Published release `BolsaMonitor-win-x64-1.3.3.zip` | ✅ | GitHub Releases, tag `v1.3.3` |

## Tests

**Verified on 2026-11-29** (fresh runs, not copied from the release notes). All
four gates pass on `8b110b5`:

| Gate | Command | Result |
| --- | --- | --- |
| Web types | `cd web; npx tsc --noEmit` | **exit 0, no output** |
| Web lint | `cd web; npm run lint` | **exit 0, no output** |
| Web build | `cd web; npm run build` | **exit 0** — 19 pages generated, all routes present |
| Desktop tests | `dotnet test desktop/src/BolsaMonitor.Core.Tests` | **102 passed, 0 failed, 0 skipped** |

| Suite | Count | State |
| --- | --- | --- |
| `BolsaMonitor.Core.Tests` (xUnit) | **102** | ✅ 102/102 on 2026-11-30 |
| Formatting (`FormattingTests`) | included | ✅ |
| Portfolio math (`PortfolioCalculatorTests`) | included | ✅ |
| Alert rules (`AlertEvaluatorTests`) | included | ✅ |
| Favorite rules (`FavoriteRulesTests`) | included | ✅ |
| RSS parsing (`RssParserTests`) | included | ✅ |
| `/api/app/*` JSON contract (`ApiJsonTests`, 18 cases) | included | ✅ |

The contract tests exist because the hosted desktop cannot see the web source:
a renamed JSON field would break production with a green build.

## Release history (tags on `main`)

| Tag | Headline |
| --- | --- |
| `v1.3.3` | No Supabase key in the package: login, session, portfolio, favorites and alerts behind `/api/app/*`; PDBs stripped (79 MB) |
| `v1.3.2` | Fixes the hosted-mode DI crash (`IAlertRunner`), ships `LEIA-ME.txt`, secret audit, verified by running the `.exe` |
| `v1.3.0` | Desktop hosted mode: `/api/app/*`, FX bar on every screen, contract tests, no secrets in the package |
| `v1.2.2` | Crypto queried in one currency; 429/503 retry + last-good response, web and desktop |
| `v1.2.1` | Currency preference applies to crypto only; B3 always in BRL; two portfolio summaries |
| `v1.2.0` | Currency preference screen, 5-minute auto refresh, dividends card |
| `v1.1.0` → `v1.0.x` | Favorites in cards (web + desktop); B3 without token (Yahoo); e-mail link fix |

Commit `f237a7d` added the macro/news panel to both apps; `ad0d1d4` made
`.gitignore` sweep `.tmp-*` artifacts.

## What is left to build

Nothing on the agreed scope is outstanding. The product as described in
`projectbrief.md` is implemented and released on both clients.

Candidate (optional) work, in rough value order:

1. Add `/configuracoes` to `PROTECTED_ROUTES` in `web/proxy.ts` so the first
   barrier matches the rest of the app.
2. Decide whether `/api/macro` and `/api/news` are still needed now that
   `/api/app/macro` and `/api/app/news` exist, or whether the browser-facing
   pair is the one with real consumers.

## Current status

- **Web**: deployed. `https://bolsa-monitor.vercel.app` runs the 1.3.3 build —
  `vercel --prod` on 2026-12-01, aliased to the production domain. Live checks
  after the deploy: `POST /api/app/auth/sign-in` answers **401** with
  `E-mail ou senha incorretos.` (it reached GoTrue and translated, so the 404 is
  gone), `refresh` 401, `sign-out` 200, and `portfolio` / `favorites` / `alerts` /
  `alerts/events` 401 with `Não autenticado. Envie Authorization: Bearer
  <access_token>.`. `/api/fx` answers 200 with a real rate.
- **Desktop**: 1.3.3 published — commit `4f6b3fc`, tag `v1.3.3`, GitHub Release
  `v1.3.3` with `BolsaMonitor-win-x64-1.3.3.zip` (**78.9 MB**, 528 files, zero
  PDBs, no secrets). The asset downloads anonymously: HTTP 200, full size. The
  extracted `.exe` was verified end-to-end on 2026-12-01 (login → reopen logged in
  → Sair → login, process alive throughout).
- **Order respected**: the deploy went out before the release asset, as
  `release-process.md` requires. Note that Vercel is **not** wired to the GitHub
  repo — a push does not deploy; production is published by hand with
  `cd web; vercel --prod`.
- **Database**: `0001_init.sql` and `0002_favorites.sql` applied on the Supabase
  project (`xhrkmndctztdfimhndnn`).
- **Known gaps**: see the debt table in `activeContext.md`.

## Evolution of decisions (why the product looks the way it does)

1. **Favorites (1.1.0)** — a star next to the ticker and a card strip. Kept
   independent from the portfolio on purpose: favoriting is not buying.
2. **B3 without a token (1.0.x)** — Brapi started requiring a token and broke
   `/mercado` with HTTP 401. Rather than force a credential, `stocks.ts` falls
   back to Yahoo. This is the origin of the "no credential required" posture that
   later made the hosted desktop possible.
3. **Currency preference (1.2.0 → 1.2.1)** — started as a global toggle, then
   narrowed to crypto only. The reason recorded in the code: the B3 trades in
   reais, so converting it displays a price that does not exist.
4. **429 on currency toggle (1.2.2)** — the chosen currency was embedded in the
   CoinGecko URL, creating a new cache key per click. Fixed by always querying in
   BRL and deriving USD from the FX rate.
5. **Hosted desktop (1.3.0)** — the release could not ship provider or e-mail
   credentials, so market data and e-mail moved behind `/api/app/*` authenticated
   by the user's own token.
6. **DI crash (1.3.2)** — 1.3.0 was verified only through HTTP routes, so an
   `AlertsViewModel` dependency on the concrete `AlertMonitor` crashed the real
   app after login. The lesson now recorded: verify the published executable, not
   just the API.
7. **Window swap closing the app (1.3.3)** — with the WPF
   default `ShutdownMode="OnLastWindowClose"`, closing the login dialog to open
   the shell (or closing the shell to reopen the login) left the window collection
   empty for an instant and WPF shut the process down. The app is not a
   single-window app, so it now runs `OnExplicitShutdown` and exits only through
   an explicit `Shutdown()` in `App.xaml.cs`.
8. **Zero keys, not just zero provider keys (1.3.3)** — 1.3.0 removed provider and
   e-mail credentials but still shipped the Supabase URL + anon key, because the
   app talked to PostgREST directly. The ask was explicit: an end user must not
   have access to those keys. Since the anon key has to be presented by whoever
   talks to the database, the only honest fix was to stop the client from talking
   to it: login, refresh, portfolio, favorites and alerts moved behind
   `/api/app/*`, which calls PostgREST with the **user's** token (no service
   role). The package now carries a single value, `ApiBaseUrl`.
</content>

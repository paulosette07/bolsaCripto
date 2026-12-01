# Active Context — Bolsa Monitor

**Last updated:** 2026-12-01
**State of the tree:** `main` at `332a6dd` (release commit `4f6b3fc`), released
as **`v1.3.3`** — tag pushed,
web deployed to production, GitHub Release published with
`BolsaMonitor-win-x64-1.3.3.zip`. Working tree clean.

## Current focus

Nothing is in flight. **1.3.3 is shipped on both clients**: the window-swap fix
and the change that removed the Supabase key from the desktop package (web: 12
new `/api/app/*` routes; desktop: session and repository refactor) are committed,
deployed and downloadable.

Next step is whatever the user asks for; the backlog below is candidate work
derived from reading the code, not a decision already taken.

### How 1.3.3 went out (so the next release can copy it)

1. Four gates green: `tsc --noEmit`, `npm run lint`, `npm run build`,
   `dotnet test` (102/102).
2. Zip audited before publishing: 528 entries, zero `.pdb`, no
   `appsettings.json`, no secrets; `appsettings.defaults.json` has only
   `ApiBaseUrl` and `AlertPollMinutes`.
3. Commit + push `main`, then `git tag -a v1.3.3` and push of the tag.
4. **Web deployed by hand**: `cd web; vercel --prod` (Vercel is not wired to the
   repo, so a push does not deploy). Verified in production afterwards that the
   new routes answer 401 instead of 404.
5. GitHub Release created through the REST API (there is no `gh` CLI on this
   machine) with the `.zip` attached; the asset was downloaded anonymously to
   confirm 78.9 MB.

## What was just finished (v1.3.2)

The release that made the downloaded `.exe` actually usable:

1. **DI bug fixed.** `AlertsViewModel` depended on the concrete `AlertMonitor`,
   which hosted mode does not register. In hosted mode the container has
   `IAlertRunner → ApiAlertRunner` and no `AlertMonitor`, so the app crashed right
   after login:
   `Unable to resolve service for type 'BolsaMonitor.Core.Alerts.AlertMonitor'`.
   `AlertsViewModel` now takes `IAlertRunner`, like `ShellViewModel`. All three
   modes register that interface.
2. **`desktop/LEIA-ME.txt` is versioned and copied to build output**, so the
   `.zip` ships with instructions.
3. **Secret audit.** All 532 files of the package scanned for
   `SUPABASE_SERVICE_ROLE_KEY`, `CRON_SECRET`, `VERCEL_OIDC_TOKEN`: no hits. No
   `BrapiToken`, `CoinGeckoApiKey`, `ResendApiKey` or SMTP in the defaults
   either.
4. **Verified by running the published executable**, not only HTTP routes: clean
   machine → login screen with the USD bar; with a session → Painel with live
   data from the server. This was the gap that let the 1.3.0 DI bug slip through.

## The window swap (fixed 2026-11-29, released in 1.3.3)

Symptom: "Entrar" encerrava o app (e ao reabrir a sessão estava restaurada);
"Sair" encerrava o app em vez de voltar ao login.

Cause: `App` kept the WPF default `ShutdownMode="OnLastWindowClose"` while the
navigation model is *swap the window*: the login dialog (`ShowDialog`) closes to
give way to `MainWindow`, and logout closes `MainWindow` to give way to the login
again. For an instant the window collection is empty, WPF posts `Shutdown`, and
the next window never gets a chance — the process died right after a successful
sign-in and right after sign-out.

Fix:

1. `App.xaml` sets `ShutdownMode="OnExplicitShutdown"`. The lifetime is decided
   only in `App.xaml.cs`.
2. `App.ShowShell` opens the login from the `Dispatcher` queue
   (`Dispatcher.BeginInvoke(ShowLogin)`) instead of inside the shell's `Closed`
   handler, so the new `ShowDialog` is not tied to the close of the old window.
3. `LoginWindow.OnSignedIn` only sets `DialogResult = true` — it was also calling
   `Close()`, closing the window twice.

Every path that ends with no window now calls `Shutdown()` explicitly: login
closed without success, shell closed without sign-out, startup failure.

Verified by UI Automation against the built executable (`--demo` so no
credentials are needed): "Sair" → process alive and a window titled
"Bolsa Monitor — Entrar"; closing that login → process exits. Normal startup:
window appears, closing it exits the process.

## Decisions that are settled (do not relitigate without a reason)

| Decision | Why |
| --- | --- |
| Desktop release ships **hosted** with **zero keys** (1.3.3) | The only way to distribute without handing a key to the user; the anon key must be presented by whoever queries PostgREST, so the client stopped querying it |
| Crypto queried **always in BRL**, USD derived from FX | Toggling currency was creating a new cache key per click and tripping CoinGecko's 429 |
| B3 **always in BRL**, preference applies to crypto only | Converting a paper that is traded in reais invents a number |
| Two portfolio summaries, never one total | Summing USD and BRL is meaningless |
| `avg_price` stored in BRL for both asset types | Changing display currency must never rewrite a cost |
| Migrations applied by hand, idempotent | No CLI/service-key in the day-to-day flow |
| Favorites capped at 12, app-enforced | Keeps the market strip readable; DB has no cap |
| Alerts claimed atomically via `last_notified_at` | Cron + desktop can run in the same minute without double e-mail |

## Patterns worth remembering when editing

- **Money flows through `web/lib/money.ts`.** Never convert inline; call
  `quoteForDisplay` / `convertAmount` / `amountInBrl`.
- **Anything touching a provider goes through `web/lib/market/index.ts`.**
- **Pure logic stays pure** so it can be tested: `computeDividendMetrics`,
  `PortfolioCalculator`, `AlertEvaluator`, `RssParser`, `ApiJson`.
- **The web is the reference; the desktop follows.** `PortfolioCalculator`
  reproduces `web/lib/portfolio.ts` including the
  `price / (1 + pct/100)` previous-close recovery.
- **Server-only modules start with `import 'server-only'`.**
- **UI uses `lucide-react` icons, never emoji.**
- **New `/api/app/*` route?** Validate with `web/lib/app-api/parse.ts` (market
  bodies) or `web/lib/app-api/write-request.ts` (user rows), authenticate with
  `getUserFromBearer` — or `getSessionFromBearer` when the handler needs the token
  to call PostgREST as the user — return `unauthorizedResponse()` on 401, and add
  a case to `ApiJsonTests` / `AccountJsonTests` / `RowsJsonTests`. Those contract
  tests are the only thing stopping a JSON rename from breaking the release
  silently.
- **Desktop packages: bump `Version`/`FileVersion` in
  `BolsaMonitor.Desktop.csproj`, add a `RELEASE_NOTES.md` section, tag `vX.Y.Z`.**
- **Never reintroduce `OnLastWindowClose` in the desktop.** The app swaps
  windows (login ↔ shell), so it runs with `ShutdownMode="OnExplicitShutdown"`
  and every exit is an explicit `Shutdown()` in `App.xaml.cs`. Opening a window
  from another window's `Closed` handler goes through `Dispatcher.BeginInvoke`.

## Open questions / things to verify before the next release

1. `/configuracoes` is **not** in `PROTECTED_ROUTES` in `web/proxy.ts`. The
   `(app)` layout still requires a user, so the page is not public — but the
   proxy (first barrier) does not cover it. Decide whether to add it for
   consistency.
2. Does the GitHub Actions workflow still need to exist alongside the Vercel
   cron, or is it redundancy kept on purpose (`web/.github/workflows/alerts-cron.yml`)?
3. Test count is documented as **102** in `README.md`, `desktop/README.md`,
   `RELEASE_NOTES.md` and the `memory-bank` docs. Re-run `dotnet test` and update
   every occurrence whenever a test is added.

## Known issues / debt

| Issue | Impact | Notes |
| --- | --- | --- |
| `web/probe.ts` and the `tmp-*.mjs` scratch scripts do **not** exist | — | Verified 2026-11-29: all gone. They only linger as stale VSCode tabs. Do not "clean them up" again |
| `/configuracoes` absent from `PROTECTED_ROUTES` | Minor inconsistency | Layout still enforces auth; only the first barrier differs |
| README documents `/api/macro` and `/api/news` as authenticated; `/api/fx` is public by design | — | Keep `/api/fx` public: the desktop FX bar needs it before login |
| `AssemblyVersion` stays `1.0.0.0` while `Version`/`FileVersion` move | Fine for now | WPF does not need assembly version bumps; only change if something binds to it |

## 1.3.3 — zero keys in the package (released 2026-12-01)

Ask: the release user must not have access to the keys in the JSON files.
Because the anon key has to be presented by whoever talks to Supabase, embedding
it (or shipping it in a `.dll`) would not meet that goal — the client had to stop
talking to the database.

Web, new routes in `web/app/api/app/`:

- `auth/sign-in`, `auth/refresh`, `auth/sign-out` — `web/lib/app-api/auth.ts`
  talks to GoTrue with the anon key and returns **only the user's tokens**;
- `portfolio` (+ `[id]`), `favorites` (+ `toggle`), `alerts` (+ `[id]`, `events`)
  — `web/lib/supabase/user-rest.ts` calls PostgREST with the **user's** bearer
  token, never `service_role`, so RLS still applies. Body validation mirrors the
  SQL constraints (`web/lib/app-api/write-request.ts`), and the 12-favorite cap is
  now enforced server-side.

Desktop:

- `ISessionService` with two implementations: `ApiAuthGateway` (hosted, no
  Supabase SDK at all) and `SupabaseGateway` (direct/demo, unchanged behaviour);
- `ApiPortfolioRepository`, `ApiFavoriteRepository`, `ApiAlertRepository` replace
  the PostgREST repositories in hosted mode;
- `ApiClient` gained PATCH/DELETE, public POST and **refresh-on-401 retry** (the
  access token lasts about an hour);
- `appsettings.defaults.json` now holds only `ApiBaseUrl` + `AlertPollMinutes`.

Verified: 102/102 unit tests (14 new contract tests), clean `tsc`/`eslint`/`next
build` (12 new routes), routes exercised against the real Supabase (wrong password
→ `E-mail ou senha incorretos.`, missing token → 401), and the executable pointed
at the local server: session restored through `auth/refresh`, **Sair** returned to
the login, a wrong credential showed the server's message, closing the login
exited the app. Audit of the build output: no project ref and no anon key.

## Verification status (run 2026-11-29)

All four gates pass on the current tree (`8b110b5`):

| Gate | Result |
| --- | --- |
| `cd web; npx tsc --noEmit` | exit 0 |
| `cd web; npm run lint` | exit 0 |
| `cd web; npm run build` | exit 0 — 19 pages generated, all routes present |
| `dotnet test desktop/src/BolsaMonitor.Core.Tests` | 102 passed, 0 failed, 0 skipped |

## Next candidate work (not started)

- `/configuracoes`: add to `PROTECTED_ROUTES` for a uniform first barrier.
- Decide whether `/api/macro` and `/api/news` still have browser consumers now
  that `/api/app/macro` and `/api/app/news` exist.

# Active Context — Bolsa Monitor

**Last updated:** 2026-11-29
**State of the tree:** clean on `main` at `8b110b5` (`v1.3.2`), one untracked stray
file `des` at the repo root (see Known Issues).

## Current focus

Nothing is in flight. The last piece of work — **desktop release 1.3.2** — is
committed, tagged and published. This Memory Bank was the only missing
infrastructure, so the current task is bootstrapping it.

The natural next step is whatever the user asks for; the backlog below is
candidate work derived from reading the code, not a decision already taken.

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

## Decisions that are settled (do not relitigate without a reason)

| Decision | Why |
| --- | --- |
| Desktop release ships **hosted**, zero credentials | The only way to distribute without handing out a secret |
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
- **New `/api/app/*` route?** Validate with `web/lib/app-api/parse.ts`,
  authenticate with `getUserFromBearer`, return `unauthorizedResponse()` on 401,
  and add a case to `ApiJsonTests` — that contract test is the only thing
  stopping a JSON rename from breaking the release silently.
- **Desktop packages: bump `Version`/`FileVersion` in
  `BolsaMonitor.Desktop.csproj`, add a `RELEASE_NOTES.md` section, tag `vX.Y.Z`.**

## Open questions / things to verify before the next release

1. `/configuracoes` is **not** in `PROTECTED_ROUTES` in `web/proxy.ts`. The
   `(app)` layout still requires a user, so the page is not public — but the
   proxy (first barrier) does not cover it. Decide whether to add it for
   consistency.
2. Does the GitHub Actions workflow still need to exist alongside the Vercel
   cron, or is it redundancy kept on purpose (`web/.github/workflows/alerts-cron.yml`)?
3. Test count is documented as **88** in three places (`README.md`,
   `desktop/README.md`, `RELEASE_NOTES.md`). Re-run `dotnet test` and confirm the
   number whenever a test is added.

## Known issues / debt

| Issue | Impact | Notes |
| --- | --- | --- |
| Untracked file `des` (2,541 bytes) at repo root | None on build | Almost certainly a truncated `desktop/...` path from an interrupted command. It is the **only** stray file left — verified 2026-11-29. Safe to delete, but it is the user's tree — confirm before removing |
| `web/probe.ts` and the `tmp-*.mjs` scratch scripts do **not** exist | — | Verified 2026-11-29: all gone. They only linger as stale VSCode tabs. Do not "clean them up" again |
| `/configuracoes` absent from `PROTECTED_ROUTES` | Minor inconsistency | Layout still enforces auth; only the first barrier differs |
| README documents `/api/macro` and `/api/news` as authenticated; `/api/fx` is public by design | — | Keep `/api/fx` public: the desktop FX bar needs it before login |
| `AssemblyVersion` stays `1.0.0.0` while `Version`/`FileVersion` move | Fine for now | WPF does not need assembly version bumps; only change if something binds to it |

## Verification status (run 2026-11-29)

All four gates pass on the current tree (`8b110b5`):

| Gate | Result |
| --- | --- |
| `cd web; npx tsc --noEmit` | exit 0 |
| `cd web; npm run lint` | exit 0 |
| `cd web; npm run build` | exit 0 — 19 pages generated, all routes present |
| `dotnet test desktop/src/BolsaMonitor.Core.Tests` | 88 passed, 0 failed, 0 skipped |

## Next candidate work (not started)

- `/configuracoes`: add to `PROTECTED_ROUTES` for a uniform first barrier.
- Remove the stray `des` file at the repo root (confirm with the user first).
- Decide whether `/api/macro` and `/api/news` still have browser consumers now
  that `/api/app/macro` and `/api/app/news` exist.

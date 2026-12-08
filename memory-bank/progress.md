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
| Proventos route for the desktop (1.4.0) | ✅ | `app/api/app/dividends/route.ts` — `price` optional so the yield is `null` rather than invented; answers 401 in production |
| Signup confirmation on the right domain | ✅ (two paths) | `lib/auth/confirmation-email.ts`, `lib/email/*` — the app's own path activates with `RESEND_API_KEY`; without it the Supabase mailer is used and **now points to the Vercel domain** (Site URL fixed 2026-12-04) |
| Alert target currency: crypto in the chosen currency, B3 always BRL | ✅ verified in production | `lib/alerts/run.ts`, `app/actions/alerts.ts`, `app/(app)/alertas/page.tsx` + `0003_alert_currency.sql` applied |
| `/api/fx` fresh enough for a 5-minute client (`s-maxage=60`) | ✅ | `app/api/fx/route.ts` |
| Warning banner when the server has no e-mail provider | ✅ | `app/(app)/alertas/page.tsx` |
| Browser notification when an alert fires (1.8.0) | ✅ verified in `next dev` (401 without session) | `app/api/alerts/recent/route.ts`, `components/alerts/alert-notifier.tsx`, `notification-toggle.tsx`, `lib/alerts/run.ts` (`provider='client'`) |
| Migrations `0001_init.sql`, `0002_favorites.sql` | ✅ (applied manually) | `supabase/migrations/` |
| Migration `0003_alert_currency.sql` | ✅ applied 2026-12-04 via Management API (PAT) — columns + check constraints confirmed | `supabase/migrations/` |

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
| Automatic 5-minute refresh of the open page + FX ticker, silent (1.5.0) | ✅ verified in `--demo`: status advanced across the tick and the typed ticker survived it | `MainWindow.xaml.cs` (`DispatcherTimer`), `ViewModels/ShellViewModel.cs`, `ViewModels/PageViewModel.cs` |
| Dark theme with custom ComboBox/ScrollBar templates | ✅ | `Resources/Theme.xaml` |
| `LEIA-ME.txt` shipped inside the package | ✅ | csproj `<None Include="..\..\LEIA-ME.txt" Link="LEIA-ME.txt">` |
| Proventos card, Settings screen, portfolio split by group (1.4.0) | ✅ | `Core/Market/DividendCalculator.cs`, `Core/Preferences/*`, `Views/SettingsView.xaml`, `Core/Portfolio/PortfolioCalculator.cs` |
| Currency preference per account, `%APPDATA%\BolsaMonitor\preferences.json` | ✅ | `Core/Preferences/PreferencesStore.cs` (corrupted file treated as "no preference") |
| Painel: featured/watchlist in the preferred currency, active alerts in the alert's own currency (1.6.0) | ✅ | `ViewModels/DashboardViewModel.cs`, `Views/DashboardView.xaml` |
| `ApiUsdRateService` cache of 1 min measured from local time (was 5 min keyed on the server timestamp) | ✅ | `Core/Api/ApiUsdRateService.cs` |
| `MoneyConverter` (BRL↔USD for alerts) + alert target currency end to end | ✅ 4 new tests | `Core/Formatting/MoneyConverter.cs`, `Core.Tests/MoneyConverterTests.cs`, `Core/Api/RowsJson.cs` |
| Sidebar with icons + retract button, state per account (2026-12-05) | ✅ verified in `--demo`: open → retracted (88 px, icons only) → real click on Mercado → reopened; reopens already retracted from `preferences.json` | `ViewModels/NavIcons.cs`, `ViewModels/ShellViewModel.cs`, `MainWindow.xaml`, `Core/Preferences/SidebarPreference.cs` |
| Dark `ToolTip` style (the Windows default balloon is white) | ✅ | `Resources/Theme.xaml` |
| Alert notification in the Windows tray (1.8.0) | ✅ verified in `--demo`: alert PETR4 above R$ 10 → `1 alerta(s) disparado(s) — notificação enviada.` + live `NotifyIcon` window in the process | `Notifications/WindowsAlertNotifier.cs`, `Core/Alerts/AlertNotification.cs` |
| Update check, download, install and relaunch (1.8.0) | ✅ verified end to end: 1.8.0 installed → *Verificar* → `Versão 1.8.1 disponível (66,8 MB)` → *Baixar e instalar* → 15 s → `1.8.1.0`; `update.log` with `versao instalada: 1.8.1.0` and `reabrindo` | `Core/Updates/*`, `WindowsUpdateInstaller.cs`, `Views/SettingsView.xaml` |
| MSI installer, per user, Start Menu shortcut (1.8.0) | ✅ `msiexec /i … /qn` → 0, 307 files, shortcut; `msiexec /x` → 0 and **0 files left** | `desktop/installer/BolsaMonitor.wxs`, `build.ps1` |
| `REINSTALLMODE=amus` so an upgrade rewrites every file (1.8.1) | ✅ 1.8.1 MSI over the broken 1.8.0 install: `Core.dll` back (401.920 bytes), app opens with and without `--demo` | `desktop/installer/BolsaMonitor.wxs` |
| Published release `BolsaMonitor-win-x64-1.7.0.zip` | ✅ | GitHub Releases, tag `v1.7.0` no commit `8cd7fcd`, 78.9 MB, 528 entries, zero `.pdb`, `state=uploaded`, release id `470244247`; `.exe` publicado aberto em `--demo` (`FileVersion 1.7.0.0`, botão de retrair funcionando) |
| Published release `BolsaMonitor-win-x64-1.6.0.zip` | ✅ | GitHub Releases, tag `v1.6.0` — 78.89 MB, 528 entries, `state=uploaded`, release id `469718824`; built from the 1.6.0 commit, the same the tag points at |
| Published release `BolsaMonitor-win-x64-1.5.0.zip` | ✅ | GitHub Releases, tag `v1.5.0` — 78.89 MB, 528 entries, `state=uploaded`; built from `35a6696` |

## Tests

**Verified on 2026-12-04** for 1.6.0 — all four gates re-run together, because the
release touches both halves:

| Gate | Command | Result |
| --- | --- | --- |
| Web types | `cd web; npx tsc --noEmit` | **exit 0** |
| Web lint | `cd web; npm run lint` | **exit 0** |
| Web build | `cd web; npm run build` | **exit 0** — all routes present, `/api/app/dividends` in the map |
| Desktop tests | `dotnet test desktop/src/BolsaMonitor.Core.Tests` | **145 passed, 0 failed, 0 skipped** (1.8.x added 23: notification text, `triggered` contract, version/release parsing) |

| Suite | Count | State |
| --- | --- | --- |
| `BolsaMonitor.Core.Tests` (xUnit) | **145** | ✅ 145/145 on 2026-12-06 |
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
| `v1.8.1` | Hotfix do instalador: `REINSTALLMODE=amus` força a reescrita de todos os arquivos no upgrade (a 1.8.0 sobre uma instalação anterior podia apagar o `BolsaMonitor.Core.dll`), e o script da atualização registra a versão instalada e arquivos ausentes antes de reabrir. Só desktop, sem deploy |
| `v1.8.0` | Alerta avisa **sem e-mail**: notificação do navegador (`/api/alerts/recent` + `AlertNotifier`) e balão na bandeja do Windows (`NotifyIcon`), com `provider='client'` mantendo o claim e o cooldown. Primeiro **instalador `.msi`** per-user e **atualização dentro do app**. Web deployada (`Ready in 34s`) |
| `v1.7.0` | Menu lateral com ícones e botão para retrair: cada destino ganhou ícone, a barra encolhe de 236 px para 88 px guardando a escolha por conta em `preferences.json`, e o `ToolTip` passou a seguir o tema escuro. Release só do desktop (78.9 MB) |
| `v1.6.0` | Confirmation e-mail sent by the app on the request's own domain; BTC on the Painel follows the currency preference; crypto alerts stored in the currency they were typed in; FX bar actually refreshes every 5 min (edge cache 60 s) |
| `v1.5.0` | Windows app refreshes itself every 5 minutes, like the web: silent background reload of the open page + FX ticker, "Atualizado às HH:mm" status, `AutoRefreshMinutes` in `appsettings.json` |
| `v1.4.0` | Desktop parity: dividend card, Settings screen, portfolio split by currency group, active-alerts list, position editing; web gains `GET /api/app/dividends` (78.9 MB) |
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

- **Web**: deployed with 1.6.0 — two hand deploys on 2026-12-04,
  `bolsa-monitor-7jn80u6vd` (`Ready in 31s`) and, after the `/alertas` banner,
  `bolsa-monitor-38fz3jtzv` (`Ready in 25s`), both aliased to
  `https://bolsa-monitor.vercel.app`. Live checks after the deploy:
  `/api/fx` answers **200** with
  `cache-control: public, max-age=30, s-maxage=60, stale-while-revalidate=60`
  (the header that unsticks the 5-minute ticker) and a fresh `fetchedAt`;
  a real signup through the form **created the user** — the test account
  `paulosette07+teste1600@gmail.com` then answers **401** `emailNotConfirmed` on
  `/api/app/auth/sign-in`. The runtime log, however, shows
  `[signup] confirmação pelo app indisponível: Credenciais de e-mail ou de
  administração ausentes.` — production has **no e-mail provider**, so the
  message goes out through Supabase's mailer. That mailer is now pointed at the
  Vercel domain (*Site URL* + *Redirect URLs* fixed 2026-12-04), so the link no
  longer opens `localhost`. See "Único bloqueio restante" in
  `activeContext.md`.
- **Desktop**: **1.7.0 publicada** (tag `v1.7.0` no commit `8cd7fcd`, release `470244247`, `BolsaMonitor-win-x64-1.7.0.zip` 78.9 MB, 528 entries, zero `.pdb`, `state=uploaded`; título e corpo provados por codepoint; `.exe` publicado aberto em `--demo` com `FileVersion 1.7.0.0` e o botão de retrair funcionando). **Sem deploy da web**: nada em `web/` mudou nesta versão. Anterior: 1.6.0 published — tag `v1.6.0`, GitHub Release `469718824` with
  `BolsaMonitor-win-x64-1.6.0.zip` (**78.89 MB**, 528 entries, zero `.pdb`, no
  `appsettings.json`, one `LEIA-ME.txt`, one `BolsaMonitor.exe`,
  `state=uploaded`). Title and body proved by codepoint (`U+2014` and `U+00E7`
  present, no `U+00E2`+`U+20AC`). The published `.exe` was started in `--demo`:
  process alive, window `Bolsa Monitor`, `FileVersion 1.6.0.0`.
- **Tests**: **122** — the 119 of 1.6.0 plus 7 in `PreferencesStoreTests`, which
  now cover the currency preference *and* the retracted sidebar (round trip,
  per account, legacy file without the field, corrupted file). All green, plus
  `dotnet build` of the whole solution.
- **Order**: this release had a web half, so the web went out **first**
  (`vercel --prod --yes`) and the `.exe` came after — the desktop calls
  `/api/app/alerts` with `targetCurrency` and a server without it would answer
  400 on alert creation. Vercel is **not** wired to the GitHub repo: a push does
  not deploy; production is published by hand.
- **Verified on the published binary** (not the build output): the 1.6.0
  `BolsaMonitor.exe` was launched with `--demo`, stayed alive and reported the
  window title `Bolsa Monitor` with `FileVersion 1.6.0.0`. The deeper UI walk
  recorded for 1.5.0 (all five screens + cadence tick) still applies: this
  release changes data, not navigation.
- **Database**: `0001_init.sql`, `0002_favorites.sql` and **`0003_alert_currency.sql`
  applied** on the Supabase project (`xhrkmndctztdfimhndnn`) — the last one on
  2026-12-04 through the Management API with the user's PAT, since there is no
  `supabase` CLI here. Columns and check constraints confirmed in
  `information_schema`/`pg_constraint`. GoTrue's *Site URL* was also moved from
  `http://localhost:3000` to `https://bolsa-monitor.vercel.app`, with the app and
  preview URLs added to *Redirect URLs* — that was the root of the
  confirmation link opening the user's own machine.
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

## Current status - 1.8.1 (2026-12-06)

Os itens acima descrevem 1.6.0/1.7.0 e continuam válidos; o estado agora é:

- **Web**: deployada com a **1.8.0** — `bolsa-monitor-fznh925lw` (`Ready in 34s`),
  aliased para `https://bolsa-monitor.vercel.app`. `GET /api/alerts/recent`
  responde **401** em produção (rota existe, auth cobrada). A 1.8.1 não mudou a
  web.
- **Desktop**: **1.8.1 publicada** — tag `v1.8.1`, commit `b128879`, release
  `471165744` com `BolsaMonitor-win-x64-1.8.1.zip` (78,91 MB) **e**
  `BolsaMonitor-win-x64-1.8.1.msi` (66,84 MB), ambos `state=uploaded`. A 1.8.0
  (release `470801274`) trouxe o instalador e o alerta sem e-mail; a 1.8.1
  corrige o upgrade que apagava `BolsaMonitor.Core.dll`. O corpo da release
  1.8.0 ganhou um aviso apontando para a 1.8.1.
- **Auto-update provado de ponta a ponta** (não só compilado): 1.8.0 instalado →
  *Verificar* → `Versão 1.8.1 disponível (66,8 MB)` → *Baixar e instalar* →
  **15 s** → `1.8.1.0`; `update.log` com `msiexec saiu com 0`,
  `versao instalada: 1.8.1.0` e `reabrindo`; janela `Bolsa Monitor` de volta.
- **Instalador**: `msiexec /i … /qn` → 0 (307 arquivos, atalho no Menu Iniciar);
  `msiexec /x` → 0 e **0 arquivos**. Instalar 1.8.1 sobre a instalação 1.8.0
  quebrada restaurou o `Core.dll` (401.920 bytes).
- **Testes**: **145** (eram 122 na 1.7.0) — 23 novos em
  `AlertNotificationTests`, `UpdateTests` e no contrato de `triggered`.
  `dotnet build` sem erros; `tsc`/`eslint`/`next build` verdes na 1.8.0.
## Release 1.8.2 — instalador com marca, pt-BR e "Iniciar" no fim (2026-12-07)

Publicada: tag `v1.8.2`, release `472437040`, três assets
(`-setup.exe` 67,94 MB, `.msi` 67,19 MB, `.zip` 78,93 MB), todos `state=uploaded`.

| Entrega | Onde | Verificação |
| --- | --- | --- |
| Ícone próprio em 7 tamanhos (16–256 px) | `desktop/installer/make-icon.ps1` → `Assets/app.ico` | conferido no `.exe` instalado, no `.exe` do cache do bundle e no atalho do Menu Iniciar |
| Bundle Burn (o `.exe` que o usuário abre) | `desktop/installer/Bundle.wxs` | `setup.exe /quiet` → saída **0**, `1.8.2.0` instalado, `WixBundleElevated = 0` |
| Interface do instalador em pt-BR | `desktop/installer/thm.pt-br.xml` (gerado por `make-theme.ps1` a partir do `HyperlinkTheme.xml` com 50 textos traduzidos) + `ThemeFile` no bundle | janela `Instalador do Bolsa Monitor`, textos e botões em português |
| Marca no instalador | `LogoFile` (`desktop/installer/assets/logo.png`) | aparece no topo da janela do assistente |
| "Iniciar Bolsa Monitor" na conclusão | `Variable LaunchTarget` no bundle | `LaunchTarget` resolvido no log do Burn; a caixa é desenhada pelo WixStdBA a partir dele |
| Atualização prefere o `setup.exe` | `UpdateRelease.PreferredAsset` (bundle → msi → zip) + `-setup.exe` no `WindowsUpdateInstaller` | teste `Release_prefere_o_bundle_com_interface_ao_msi` |
| Uma entrada só em "Aplicativos instalados" | `MsiPackage Visible="no"` no bundle | ARP: *Bolsa Monitor* 1.8.2, `DisplayIcon` = setup do cache |

`dotnet test` **146/146**.

Fluxo percorrido por clique real, depois de corrigir três defeitos da automação:
`GetWindowRect` num handle errado devolvia 1407x713; a janela chegou a aparecer em
x = -1523 (clique em coordenada negativa); e o retângulo da UI Automation vinha
negativo às vezes. A solução foi posicionar a janela em 120,120, anexar a thread ao
primeiro plano (`AttachThreadInput`) e clicar em coordenadas medidas.

Dois defeitos reais do produto apareceram nesse caminho e foram corrigidos:

- `LaunchButton` herdado do tema inglês tem `Width="75"`, que cabe "Launch" e não
  "Iniciar Bolsa Monitor" — o rótulo saía cortado ("ar Bolsa Mon"). O gerador
  `desktop/installer/make-theme.ps1` (agora versionado, com as fontes base em
  `desktop/installer/theme/`) alarga o controle para 130 px.
- `desktop/installer/thm.pt-br.xml` deixou de ser artefato solto: sai do gerador,
  com 50 textos traduzidos e zero `#(loc.…)` restante.

O botão **Iniciar Bolsa Monitor** é um botão (`<Button>`), não uma caixa: clicar nele
abre o app e fecha o instalador; **Concluir** apenas fecha. As duas formas foram
exercitadas — o app subiu com janela `Bolsa Monitor` em `1.8.2.0`.

Artefatos republicados na release `v1.8.2` (setup 67,94 MB, msi 67,19 MB, zip
78,93 MB, todos `uploaded`), porque o `setup.exe` publicado antes carregava o tema
com o rótulo cortado.
## Cadastro sem confirmação por e-mail (2026-12-08)

O cadastro deixou de pedir confirmação por e-mail. **Corrige duas linhas acima:**
"Auth: login, signup, e-mail confirmation, callback/confirm routes" e "Signup
confirmation on the right domain" descrevem o fluxo antigo e estão **superadas**.

| Área | Estado | Onde |
| --- | --- | --- |
| Cadastro direto, conta já confirmada (Admin API `email_confirm: true`) + login na mesma requisição | ✅ verificado contra o Supabase em 2026-12-08 | `web/lib/auth/account-creation.ts`, `web/app/actions/auth.ts` |
| Tela de cadastro sem etapa de e-mail (sucesso = redireciona para `/painel`) | ✅ | `web/app/(auth)/cadastro/register-form.tsx` |
| Contas pendentes do fluxo antigo liberadas | ✅ migração escrita (aplicar como as demais, manualmente) | `web/supabase/migrations/0004_confirm_pending_users.sql` |
| Envio de e-mail de confirmação removido (template, `site-url`, `NEXT_PUBLIC_SITE_URL`) | ✅ | deletados `lib/auth/confirmation-email.ts`, `lib/email/confirmation-template.ts`, `lib/config/site-url.ts` |
| Alerta de preço por e-mail | ✅ intacto, não mudou | `web/lib/email/*`, `web/lib/alerts/run.ts` |

Gates re-executados em 2026-12-08: `tsc --noEmit` **exit 0**, `eslint .`
**exit 0**, `next build` **exit 0** (19 rotas). Teste real:
`node --env-file web/.env.local web/probe-signup.mjs` → `ADMIN_CREATE_OK`,
`SIGNIN: OK`, `CLEANUP: OK` (usuário descartável criado e apagado na mesma
execução; sem e-mail em nenhum passo).

**Pendências:** aplicar `0004_confirm_pending_users.sql` no projeto Supabase e
publicar a web (`vercel --prod`). O desktop **não** mudou nesta entrega.
## Release 1.9.0 publicada (2026-12-08) — correção da seção anterior

A seção "Cadastro sem confirmação por e-mail" citava
`0004_confirm_pending_users.sql` e tratava aplicá-la como pendência. **Nada disso
vale:** a migração foi **descartada e apagada** — o `/database/query` da Management
API não é dono de `auth.users` (`42501: must be owner of table users`) e a contagem
mostrou **0 contas pendentes**. A liberação de conta antiga virou código
(`confirmExistingAccount` em `web/lib/auth/account-creation.ts`, via `generateLink`
+ `updateUserById`).

Publicação concluída:

| Alvo | Estado |
| --- | --- |
| Supabase | nada a aplicar — 3 contas, todas com `email_confirmed_at` preenchido |
| Vercel | produção `bolsa-monitor-c4f7bjqr2`, `Ready in 26s`, alias `bolsa-monitor.vercel.app` |
| GitHub | `fc407a7` (web) + `ce65500` (release); tag `v1.9.0` |
| Release | `474290424` — setup 67,97 MB, msi 67,23 MB, zip 78,93 MB, todos `uploaded` |

**Cadastro provado em produção** por navegador real: `/cadastro` → preencher →
*Criar conta* → `/painel` autenticado, sem e-mail nenhum. Usuário de teste apagado
depois (`confirmed=true` antes da remoção).

Gates desta versão: `tsc --noEmit` **0**, `eslint .` **0**, `next build` **0**
(19 rotas), `dotnet test` **146/146**, `.exe` 1.9.0 aberto em `--demo` (janela
`Bolsa Monitor`, `FileVersion 1.9.0.0`).

**Ferramenta:** a Admin API do Supabase recusa a secret key via
`Invoke-RestMethod` do PowerShell (`Forbidden use of secret API key in browser`);
fora do runtime do Next, use `node --env-file web/.env.local script.mjs`.

# Release Process — Bolsa Monitor

## Order is not optional

The published desktop is a **hosted** client: it depends on `/api/app/*`,
`/api/app/dividends` and `/api/fx` existing in production. Therefore:

1. **Deploy the web first.**
2. **Then** build, zip and publish the desktop package.

Shipping the `.zip` first does not crash the app — it opens with an FX bar stuck
at "aguardando cotação" and empty screens. It simply is not useful. This is
recorded in `RELEASE_NOTES.md` under 1.3.0 §4.

Corollary for new versions: if the release adds a route the desktop calls (1.4.0
added `/api/app/dividends`), the web deploy is not just "first" — it has to be
verified on production (`curl` the route, expect `401` without a token, not
`404`) **before** the package is built.

## Versioning

- Desktop version lives in **two places** in
  `desktop/src/BolsaMonitor.Desktop/BolsaMonitor.Desktop.csproj`:
  `<Version>` and `<FileVersion>`. `AssemblyVersion` stays `1.0.0.0`.
- Tag format: `vMAJOR.MINOR.PATCH` on `main`.
- `RELEASE_NOTES.md` gets a new section at the **top**, newest first, with the
  version number in the heading: `# Versão X.Y.Z — <short headline>`.
- Package name: `BolsaMonitor-win-x64-<version>.zip`.

## Desktop build and package

```powershell
dotnet build desktop/BolsaMonitor.slnx
dotnet test desktop/src/BolsaMonitor.Core.Tests

dotnet publish desktop/src/BolsaMonitor.Desktop `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=false -p:DebugType=None -p:DebugSymbols=false `
  -o desktop/dist/BolsaMonitor-win-x64
```

`DebugType=None` tira os PDBs do projeto. Os dois PDBs que sobram vêm dos
pacotes nativos do SkiaSharp (`libSkiaSharp.pdb`, ~80 MB, e
`libHarfBuzzSharp.pdb`, ~20 MB) e são removidos pelo target
`RemovePublishSymbols` do `BolsaMonitor.Desktop.csproj`, que roda depois do
publish. Sem eles a pasta cai de ~291 MB para ~192 MB e o `.zip` de 104 MB
para **79 MB** — o publish tem que terminar com **zero** arquivos `.pdb`.

The output directory must contain `LEIA-ME.txt` (linked from
`desktop/LEIA-ME.txt` by the csproj) and `appsettings.defaults.json`.

The package is **self-contained**: the user does not install .NET. Size is around
**79 MB** since 1.3.3 (104 MB before the PDBs were stripped), which is expected.

## Secret audit before publishing

The release contract is "no credentials travel with the app". Before zipping:

1. Confirm `appsettings.defaults.json` contains **only** `ApiBaseUrl` and
   `AlertPollMinutes`. Since 1.3.3 there is no `SupabaseUrl`/`SupabaseAnonKey`
   anywhere in the package — if one appears, something was reintroduced by
   mistake.
2. Confirm no `appsettings.json` was copied into the output (it is git-ignored and
   must not be published).
3. Scan every file in the output directory for the real values of
   `SUPABASE_SERVICE_ROLE_KEY`, `CRON_SECRET` and `VERCEL_OIDC_TOKEN`, plus the
   strings `BrapiToken`, `CoinGeckoApiKey`, `ResendApiKey`, `SmtpPassword`.
   Expected: **zero hits** (1.3.2 scanned 532 files and found none).

Then zip the directory.

## Release checklist

- [ ] `cd web; npx tsc --noEmit` clean
- [ ] `cd web; npm run lint` clean
- [ ] `cd web; npm run build` clean
- [ ] `dotnet build desktop/BolsaMonitor.slnx` clean
- [ ] `dotnet test desktop/src/BolsaMonitor.Core.Tests` — all green (115 as of 1.4.0)
- [ ] Version bumped in the csproj (`Version` + `FileVersion`)
- [ ] `RELEASE_NOTES.md` section added at the top
- [ ] Any new `/api/app/*` route documented in `memory-bank/api-contracts.md`
- [ ] Web deployed **before** the package is published
- [ ] Secret audit run on the publish output
- [ ] Package tested by **running the executable**, not just the HTTP routes
- [ ] Git tag `vX.Y.Z` created and pushed **after** the last code change
- [ ] ZIP attached to the GitHub Release with a short description

## Why "run the executable" is a mandatory step

Release 1.3.0 was verified only by calling `/api/app/*` with a real token. Every
route worked. The app, however, crashed immediately after login because
`AlertsViewModel` required the concrete `AlertMonitor`, which hosted mode does not
register:

```
Unable to resolve service for type 'BolsaMonitor.Core.Alerts.AlertMonitor'
while attempting to activate 'BolsaMonitor.Desktop.ViewModels.AlertsViewModel'.
```

The shell resolves `AlertsViewModel` when it opens, so the failure happened before
any screen was drawn. HTTP tests cannot catch a DI mistake.

**Therefore, every release must be checked with a clean profile** (no saved
session): the login window must appear with the FX bar, and after logging in the
Painel must render live data. 1.3.2 was verified this way; 1.4.0 was walked screen
by screen with `--demo` plus a real login against production.

## The window-swap bug (fixed in 1.3.3) and how it is now checked

With the WPF default `ShutdownMode="OnLastWindowClose"`, closing the login window
to open the shell — or closing the shell to return to the login — left the window
collection empty for an instant and WPF killed the process. Symptom reported by
users: "clico em Entrar e o app fecha" and "clico em Sair e o app fecha em vez de
voltar para o login". The fix is `ShutdownMode="OnExplicitShutdown"` plus an
explicit `Shutdown()` in `App.xaml.cs`, and opening the login from the shell's
`Closed` handler through `Dispatcher.BeginInvoke`.

The check is mechanical and must be repeated on the published `.exe`, not on the
build output. It drives the real UI through UI Automation:

1. clean profile (`%APPDATA%\BolsaMonitor\session.dat` absent) → the window must
   be titled `Bolsa Monitor — Entrar`;
2. fill e-mail + password, invoke **Entrar** → process alive, title
   `Bolsa Monitor`, `session.dat` written;
3. kill the app and reopen it → it must go **straight to the shell** (this is the
   "abro de novo e já estou logado" half of the report);
4. invoke **Sair** from that restored shell → process alive, title back to
   `Bolsa Monitor — Entrar`, `session.dat` deleted;
5. reopen → login window again.

Any step where the process exits is the bug coming back. The 1.3.3 package passed
all five, against the local web (`ApiBaseUrl` overridden by an `appsettings.json`
inside the extracted folder — that file must be deleted before zipping).

## What 1.4.0 taught: the package freezes the UI text

1.4.0 was committed, tagged, published, zipped and uploaded — and then a subtitle
in the Painel was reworded. That single string is compiled into
`BolsaMonitor.dll`, so the `.zip` attached to `v1.4.0` no longer matched the tag.
The fix was to republish, rezip, delete the old asset, upload the new one and
**force-move the tag** (`git tag -fa v1.4.0`) to the new commit.

Rule: **the tag and the package are the last two steps, and nothing that compiles
may be edited after them.** Cosmetic copy changes are part of the code freeze, not
an exception to it. If a reword slips through anyway, republish and force-move the
tag — never ship a tag whose binary differs from what the notes describe.

Verification that the asset really is the fresh one: the GitHub API for the
release must show the new `size` and `state: uploaded`, not just the asset name.

## GitHub Release

- Target: `paulosette07/bolsaCripto`.
- Release body: the top section of `RELEASE_NOTES.md`.
- Asset: the `.zip`.
- Uploading the ~79 MB asset by hand is fine, but the API path
  (`.tmp-shots/repack.ps1` style: delete asset → upload → confirm) is what makes
  a replacement verifiable.
- The repository is **public**, which is what allows unlimited GitHub Actions
  minutes for the 5-minute alert workflow.

### Encoding when creating or editing a release through the API

`Invoke-RestMethod -Body $jsonString` sends the string as **ISO-8859-1**, so any
accented character becomes mojibake on the release page: `—` turns into `â€"`,
`Configurações` into `ConfiguraÃ§Ãµes`. This actually happened to the `v1.4.0`
title and had to be repaired with a `PATCH`.

Always send **bytes**, and prove the result by codepoint:

```powershell
$payload = @{ name = $name; body = $body } | ConvertTo-Json -Depth 4
$bytes   = [Text.Encoding]::UTF8.GetBytes($payload)
Invoke-RestMethod -Method Patch -Uri $url -Headers $headers `
  -ContentType 'application/json; charset=utf-8' -Body $bytes
```

Then reload the release and assert the codepoints — `0x2014` for the em dash,
`0x00E7`/`0x00F5` for `ç`/`õ` — instead of trusting the console, which itself
mangles the display. Mojibake shows up as `U+00E2` followed by `U+20AC`;
their presence is the failure signal.

Also read the source file with an explicit encoding
(`[IO.File]::ReadAllText($p, [Text.Encoding]::UTF8)`); `Get-Content -Raw` guesses
ANSI for a BOM-less UTF-8 file.

## Database

Migrations are **not** part of the release automation. New schema goes into
`web/supabase/migrations/NNNN_name.sql`, is reviewed for idempotency, ends with
`notify pgrst, 'reload schema'`, and is applied by hand in the Supabase SQL
Editor. The release notes should state "Nenhuma migração nesta versão" (as 1.2.2,
1.3.0 and 1.4.0 did) or list the new file.

## Rollback

- **Web**: Vercel keeps previous deployments; promote the last good one.
- **Desktop**: the GitHub Release stays downloadable by tag. Mark the bad release
  as pre-release rather than deleting it, so users can compare versions.
- **Database**: no down migrations exist. Treat schema changes as additive; never
  drop a column that a published desktop client might still read.

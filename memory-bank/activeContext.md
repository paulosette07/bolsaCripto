# Active Context — Bolsa Monitor

**Last updated:** 2026-12-07
**State of the tree:** `main`, released as **`v1.8.2`** — o release em que o
instalador passou a ter a cara do app: ícone próprio em `.exe`, janela, bandeja,
atalho e "Aplicativos instalados", assistente **em português** com a marca, e a
página final com **"Iniciar Bolsa Monitor"**. A atualização dentro do app passou
a preferir o `setup.exe`. A web não mudou desde a 1.8.0, então o deploy da
Vercel já aconteceu.

## 1.8.2 — instalador em português, com marca e com a opção de abrir no fim (2026-12-07)

O `.msi` da 1.8.0/1.8.1 instalava, mas a experiência não era de produto: tela em
**inglês**, desenho genérico do WiX no lugar da marca, o assistente fechava sem
dizer que deu certo e não havia como abrir o app ao terminar.

| Peça | Onde | Por quê |
| --- | --- | --- |
| Ícone em 7 tamanhos (16–256 px) | `desktop/installer/make-icon.ps1` → `Assets/app.ico` | um mesmo `.ico` serve `.exe`, janela, bandeja, atalho e ARP |
| Bundle Burn (`-setup.exe`) | `desktop/installer/Bundle.wxs` | só o bootstrapper tem página de conclusão; o MSI puro não tem |
| `Variable LaunchTarget` | idem | é o que faz o WixStdBA desenhar **"Iniciar Bolsa Monitor"** |
| `MsiPackage Visible="no"` | idem | o MSI entra invisível para o painel não listar o app duas vezes |
| Tema pt-BR (`ThemeFile`) | `desktop/installer/thm.pt-br.xml`, gerado por `make-theme.ps1` | `-culture pt-br` e `-d WixStdbaThemeWxl` **não** funcionam: o texto é compilado dentro do wixlib da extensão, então o caminho é entregar o XML do tema com os 50 textos já resolvidos |
| `LogoFile` | `desktop/installer/assets/logo.png` | o WixStdBA exige bitmap, não `.ico` |
| Preferência pelo bundle | `Core/Updates/UpdateRelease.cs` + `WindowsUpdateInstaller.cs` | mantém a versão em "Aplicativos instalados" igual à real |

**Armadilha registrada:** ao gravar o gerador do tema, qualquer entidade
(`&` e companhia) é decodificada pelo editor e chega ao disco como `&`, o
que invalida o XML — por isso os caracteres de escape são montados por código
(`[char]38` etc.) no `make-theme.ps1`.

**Automação da janela do instalador:** `SetForegroundWindow` é negado e
`mouse_event`/`SendKeys` são descartados enquanto a janela não estiver em
primeiro plano; anexar a thread (`AttachThreadInput`) resolve, e aí o clique chega.
Ainda assim três armadilhas custaram tempo: `GetWindowRect` num handle errado
devolvia 1407x713, a janela já apareceu em x = -1523 (clique em coordenada
negativa) e o `BoundingRectangle` da UI Automation às vezes vem negativo. O fluxo
foi percorrido por clique real depois de posicionar a janela em 120,120.

## 1.8.1 — o upgrade do MSI apagava arquivos (2026-12-06)

Defeito encontrado **testando a atualização de verdade**, não o build: instalar a
1.8.0 por cima da 1.7.9 deixou `BolsaMonitor.Core.dll` **ausente** e um
`BolsaMonitor.Desktop.dll` de **0 byte** (orfão de instalação antiga). O app
abria e morria em `System.Windows.Markup.XamlParseException` →
`NotImplementedException` em `Baml2006SchemaContext.ResolveBamlType`, sem
mensagem para o usuário. Instalação limpa sempre funcionou; só o caminho de
atualização quebrava.

Causa: o Windows Installer compara a **versão do arquivo** para decidir se
substitui, e o publish é self-contained — centenas de DLLs do runtime têm a mesma
versão entre releases, e `AssemblyVersion` fica fixa em `1.0.0.0`.

| Correção | Onde | Por quê |
| --- | --- | --- |
| `<Property Id="REINSTALLMODE" Value="amus" />` | `desktop/installer/BolsaMonitor.wxs` | força a reescrita de todos os arquivos no upgrade |
| verificação pós-instalação no script gerado | `Updates/WindowsUpdateInstaller.cs` | loga `instalacao-incompleta` se `BolsaMonitor.dll`/`Core.dll` faltarem, e a versão instalada antes de reabrir |
| `.msi` 1.8.1 instalado **sobre** a 1.8.0 quebrada | teste manual | exit **0**, `Core.dll` de volta (401.920 bytes), app abre com e sem `--demo` |

**Não confunda:** `BolsaMonitor.Desktop.dll` de 0 byte é **lixo de instalação
antiga** (o assembly real é `BolsaMonitor.dll`, 307 KB); a checagem do updater
olha `BolsaMonitor.dll`, não o orfão. O pacote publicado não tem nenhum arquivo de
0 byte (auditado: 528 arquivos, 0 `.pdb`).



## 1.8.0 — aviso no navegador/Windows, instalador e auto-update (2026-12-05)

Pedido do usuário, em duas partes: (a) os alertas precisam avisar — o projeto
está sem provedor de e-mail desde sempre, então o disparo morria em silêncio;
(b) publicar de verdade (Vercel, Supabase, GitHub, release) e, se possível,
instalador com atualização automática.

### 1. Canal de aviso (web + desktop)

| Peça | Onde | Papel |
| --- | --- | --- |
| `AlertTrigger` + `notificationsQueued` + `triggered[]` | `web/lib/alerts/run.ts` | o resumo diz **quais** alertas dispararam |
| `provider = 'client'` | `web/lib/alerts/run.ts` | sem e-mail: claim **mantido**, evento `sent` |
| `GET /api/alerts/recent` | `web/app/api/alerts/recent/route.ts` | polling por cookie, `since`/`limit` |
| `AlertNotifier` | `web/components/alerts/alert-notifier.tsx` | 60 s no `AppShell` → `new Notification` |
| `NotificationToggle` | `web/components/alerts/notification-toggle.tsx` | permissão no clique, `useSyncExternalStore` |
| `AlertNotification` + `IAlertNotifier` | `Core/Alerts/AlertNotification.cs` | título/corpo testáveis |
| `WindowsAlertNotifier` | `Desktop/Notifications/WindowsAlertNotifier.cs` | `NotifyIcon.ShowBalloonTip` |
| `AlertCheckPayload.Triggered` | `Core/Api/*` | desktop hospedado lê os disparos |

### 2. Instalador e atualização

| Peça | Onde | Papel |
| --- | --- | --- |
| `AppVersion` | `Core/Updates/AppVersion.cs` | parse `v1.8.0`/`1.8.0+hash`, `CompareTo` |
| `UpdateRelease` / `UpdateReleaseParser` | `Core/Updates/` | JSON de `releases/latest` → modelo; msi > zip, só `win-x64` |
| `GitHubUpdateService` | `Core/Updates/GitHubUpdateService.cs` | `User-Agent` (sem ele = 403), download com progresso |
| `UpdateOptions` | `Core/Updates/UpdateOptions.cs` | repositório fixo, pasta `%LOCALAPPDATA%\BolsaMonitor\updates` |
| `WindowsUpdateInstaller` | `Desktop/Updates/WindowsUpdateInstaller.cs` | gera `.ps1` que espera o PID, roda `msiexec /qn` (ou extrai zip) e reabre |
| Card "Versão e atualizações" | `SettingsView.xaml` + `SettingsViewModel` | versão instalada, *Verificar*, *Baixar e instalar* |
| `AnnouncePendingUpdateAsync` | `ShellViewModel` | consulta única ao abrir; toast se houver versão nova |
| `BolsaMonitor.wxs` + `build.ps1` | `desktop/installer/` | MSI per-user, atalho no Menu Iniciar, `Files Include` colhe o publish |
| `--accept-osmf` | — | **WiX 7 exige EULA do OSMF; 4.0.5 não tem `Files`; o parque é WiX 5.0.2** |

**Decisões que são fáceis de desfazer sem querer:**

- Sem provedor de e-mail o disparo **não é falha**: `provider='client'`,
  `status='sent'`, claim de pé. Antes o claim voltava e cada 5 min criava um
  evento `failed` novo.
- `requestPermission()` só dentro de gesto — nada de pedir em efeito. O vigia
  só consulta com permissão + preferência, e a primeira consulta só marca o
  horário (histórico não vira notificação).
- `NotifyIcon`, não WinRT: app **unpackaged**. `UseWindowsForms` traz usings
  implícitos que colidem com WPF → `<Using Remove>` de WinForms e Drawing.
- `UpgradeCode` do MSI é **imutável**: trocar cria instalação paralela em vez de
  atualizar. `Scope="perUser"` + `%LOCALAPPDATA%\Programs` = instala sem UAC.
- O motor deduplica ativos (`DistinctBy`) e o demo monta o dicionário com
  `GroupBy`: dois alertas do mesmo ticker estouravam `ToDictionary`.
- `IncludeSourceRevisionInInformationalVersion=false`: mantém a versão legível e
  igual ao nome do MSI (o parser aceita `+hash`, mas o `wix build` compara texto).

**Verificado:** `dotnet test` **145/145** (23 novos), `tsc`/`eslint`/`next build`
limpos (`/api/alerts/recent` no mapa). No `--demo`: alerta PETR4 acima de R$ 10 →
*Verificar agora* → `1 alerta(s) disparado(s) — notificação enviada.` + janela do
`NotifyIcon` viva. Em `next dev`: `/api/alerts/recent` **401**, `/alertas`
**307**. No MSI instalado (307 arquivos, atalho): app abre em `--demo` com
`Versão 1.8.0 instalada`; `msiexec /x` deixa **0** arquivos.

## Aviso de alerta no navegador e no Windows (2026-12-05)

Pedido do usuário: os alertas só existiam por e-mail — e o projeto está **sem
provedor de e-mail** desde sempre (`isEmailConfigured()` falso), então o aviso
não chegava a ninguém. Agora o disparo chega ao cliente: **notificação do
navegador** na web e **balão do Windows** no app.

| Peça | Onde | Papel |
| --- | --- | --- |
| `AlertTrigger` + `notificationsQueued` + `triggered[]` | `web/lib/alerts/run.ts` | o resumo da rodada passa a listar **quais** alertas dispararam |
| `provider = 'client'` | `web/lib/alerts/run.ts` | disparo sem e-mail: claim **mantido** e evento `sent` para os clientes lerem |
| `GET /api/alerts/recent` | `web/app/api/alerts/recent/route.ts` | polling por cookie de sessão, `since`/`limit`, só `status = 'sent'`, devolve `serverTime` |
| `AlertNotifier` | `web/components/alerts/alert-notifier.tsx` | montado no `AppShell`: consulta a cada 60 s e chama `new Notification(...)` |
| `NotificationToggle` | `web/components/alerts/notification-toggle.tsx` | pede permissão no clique (gesto obrigatório), guarda a preferência em `localStorage` |
| `lib/alerts/notifications.ts` / `notification-preference.ts` | `web/lib/alerts/` | texto da notificação e preferência, ambos puros |
| `AlertNotification` + `IAlertNotifier` | `Core/Alerts/AlertNotification.cs` | título/corpo formatados no Core (testável sem janela) |
| `WindowsAlertNotifier` | `Desktop/Notifications/WindowsAlertNotifier.cs` | `NotifyIcon.ShowBalloonTip` no Dispatcher do WPF |
| `AlertCheckPayload.Triggered` | `Core/Api/ApiContracts.cs` + `ApiJson` | o desktop hospedado lê os disparos do servidor |

**Decisões que são fáceis de desfazer sem querer:**

- Sem provedor de e-mail o disparo **não é falha**: grava `provider = 'client'`,
  `status = 'sent'` e o claim fica de pé. Antes o claim era devolvido e cada
  rodada de 5 min criava um evento `failed` novo — spam puro.
- `Notification.requestPermission()` só vale dentro de gesto do usuário, então
  nada de pedir permissão em efeito. O vigia só consulta com permissão concedida
  **e** preferência ligada.
- Primeira consulta do vigia (e ao reativar) só grava a marca do horário do
  servidor: histórico não vira notificação. Ids já mostrados ficam em
  `localStorage` para não repetir ao recarregar.
- `useSyncExternalStore` no painel de permissão (o dono do estado é o navegador):
  `useState` + `useEffect` gerava render em cascata e o ESLint reprova.
- `NotifyIcon` e não WinRT: o app é **unpackaged**, sem AUMID nem atalho no Menu
  Iniciar. `UseWindowsForms` traz usings implícitos que colidem com WPF —
  `<Using Remove="System.Windows.Forms" />` e `System.Drawing` são obrigatórios.
- O motor agora **deduplica** os ativos antes de cotar (`DistinctBy` em
  `AlertMonitor`) e o demo monta o dicionário com `GroupBy` (`ToMap`): dois
  alertas do mesmo ticker estouravam `ToDictionary` com `Stock:PETR4`.

**Verificado:** `dotnet test` **128/128** (6 novos: 4 em `AlertNotificationTests`,
2 no contrato de `triggered`); `tsc --noEmit`, `eslint .` e `next build` limpos
com `/api/alerts/recent` no mapa. No binário `--demo`, por UI Automation: criar
alerta PETR4 acima de R$ 10 e clicar *Verificar agora* → mensagem
`1 alerta(s) disparado(s) — notificação enviada.` e a janela
`WindowsForms10.Window.0.app...` do `NotifyIcon` viva no processo (o balão saiu).
Em `next dev`: `/api/alerts/recent` responde **401** com
`{"events":[],"serverTime":...}` e `/alertas` responde **307** para `/login`.

## Current focus

**1.6.0 fechou quatro defeitos relatados pelo usuário**, todos com a mesma
raiz: um valor monetário atravessando uma camada que não sabia em que moeda ele
estava.

| Sintoma | Causa | Correção |
| --- | --- | --- |
| Link do e-mail de confirmação abria `localhost` | o GoTrue monta o link com o *Site URL* do painel e descarta o `emailRedirectTo` fora da allow-list | o app gera o token (`generateLink`) e manda o próprio e-mail, com o link montado do request → `/auth/confirm` |
| BTC no Painel em reais com a cripto em dólar | `DashboardViewModel` pedia a cotação sem `currency` e formatava com `BrlFormat.Price(x)` | destaque, watchlist e posições pedem e formatam na moeda da preferência |
| Alerta de cripto só em reais | `price_alerts` não tinha moeda; o motor comparava BRL com BRL | coluna `target_currency` (migração 0003) + conversão pelo câmbio antes de comparar |
| Dólar do rodapé congelado | cache de 5 min na CDN somado ao cache de 5 min do app | `s-maxage=60` na rota e cache local de 1 min contado do relógio local |

Gates: `tsc --noEmit`, `eslint .`, `next build` limpos; `dotnet test` **119/119**
(4 novos em `MoneyConverterTests`, contrato do alerta atualizado).

## 1.7.0 — menu lateral retrátil com ícones (publicada em 2026-12-05)

Pedido do usuário, com print do app: cada item da navegação passou a ter ícone e
a barra lateral ganhou um botão para retrair/expandir. O estado é **preferência
da conta**, gravada no mesmo `preferences.json` da moeda.

| Peça | Onde | Papel |
| --- | --- | --- |
| `SidebarPreference` | `Core/Preferences/SidebarPreference.cs` | estado da sessão + gravação, ligado à conta no login |
| `Get/SetSidebarCollapsed` | `Core/Preferences/PreferencesStore.cs` | campo `sidebarCollapsed` por e-mail; ausente = menu aberto |
| `NavIcons` | `ViewModels/NavIcons.cs` | traçados `Path.Data` (24×24, só contorno) dos cinco destinos + setas |
| `NavItem.IconData` / `IsCollapsed` | `ViewModels/ShellViewModel.cs` | ícone por item e o rótulo que sai no modo recolhido |
| `ToggleSidebarCommand` | `ViewModels/ShellViewModel.cs` | alterna, propaga aos itens e grava a preferência |
| `SidebarWidthConverter` | `Converters/AppConverters.cs` | 236 px aberto, 88 px recolhido — uma medida só |
| Estilo `ToolTip` | `Resources/Theme.xaml` | o balão padrão do Windows é branco; no modo recolhido a dica é o rótulo |

**Decisões que são fáceis de desfazer sem querer:**

- O estado é lido no **construtor** da shell (e não no `InitializeAsync`): senão a
  barra abre cheia e encolhe na frente do usuário.
- `NavItem.IsCollapsed` existe para o `DataTemplate` esconder o rótulo sem
  `RelativeSource` até a shell; `ShellViewModel.IsSidebarCollapsed` cuida do
  resto da moldura (marca, textos do rodapé, avatar, Sair).
- Recuos e alinhamentos que mudam com o estado ficam **em setters do estilo**.
  Valor local no elemento vence o `DataTrigger` — foi assim que a marca ficou
  3 px fora do eixo dos ícones na primeira rodada.
- Todo item tem ícone, não é enfeite: recolhido, o ícone é a única pista do
  destino, e o `ToolTip` (escuro) aparece à direita.

**Verificado no binário `--demo`** por UI Automation: menu aberto → botão
"Retrair menu" → barra de 88 px com só ícones → clique real em Mercado troca a
página → "Expandir menu" devolve os rótulos; `preferences.json` fecha com
`"sidebarCollapsed": false` depois do vaivém. Fechar e reabrir com
`sidebarCollapsed: true` no arquivo abre **já recolhido**. `dotnet test`
**122/122** (7 novos em `PreferencesStoreTests`, que agora cobrem moeda *e* menu).

**Publicação (2026-12-05):** tag `v1.7.0` no commit `8cd7fcd`, release
`470244247`, asset `BolsaMonitor-win-x64-1.7.0.zip` — **78,9 MB, 528 arquivos,
zero `.pdb`, zero `appsettings.json`, 1 `LEIA-ME.txt`, 1 `BolsaMonitor.exe`,
`state=uploaded`**. Título e corpo provados por codepoint (`U+2014` e `U+00E7`
presentes, sem mojibake). O `.exe` **publicado** foi aberto em `--demo`:
processo vivo, `FileVersion 1.7.0.0`, botão "Retrair menu" presente, clique
aplicado e `preferences.json` gravado com `"SidebarCollapsed": true`.

**Detalhe do arquivo:** quando a conta só mexeu no menu, a entrada fica com
`"DisplayCurrency": null` — inofensivo, porque
`DisplayCurrencyExtensions.FromCode(null)` devolve `Brl`. Nenhuma migração de
arquivo é necessária.

## Configuração — feito em 2026-12-04 (Management API, PAT do usuário)

Nesta máquina não há `supabase` CLI, mas o **Personal Access Token** do usuário
resolveu tudo pela Management API (`https://api.supabase.com/v1/projects/<ref>`):

| Item | Estado | Como foi provado |
| --- | --- | --- |
| `0003_alert_currency.sql` | ✅ aplicada | `information_schema` mostra `target_currency` nas duas tabelas (`text`, default `'BRL'`, NOT NULL) e as duas constraints `*_target_currency_check`; alerta BTC **US$ 90.000** criado por `POST /api/app/alerts` e relido com `target_currency: "USD"` |
| *Site URL* do GoTrue | ✅ `https://bolsa-monitor.vercel.app` (era `http://localhost:3000`) | `GET /config/auth` |
| *Redirect URLs* | ✅ app + `/**` + `bolsa-monitor-*.vercel.app/**` + `localhost:3000/**` | idem |

Detalhe da API: o `GET /config/auth` logo depois de um `PATCH` devolve o valor
**anterior** por alguns segundos; conferir com `Start-Sleep` ou relendo depois.
O corpo precisa ir como string com `charset=utf-8` — o PowerShell 5.1 serializa
`byte[]` como `"123 34 113 …"` e a API responde `is not valid JSON`.

### Único bloqueio restante: provedor de e-mail do app

`vercel env ls` lista só `SUPABASE_SERVICE_ROLE_KEY`, `CRON_SECRET`,
`EMAIL_PROVIDER`, `NEXT_PUBLIC_SITE_URL` e as duas `NEXT_PUBLIC_SUPABASE_*` —
**não existe `RESEND_API_KEY` nem o trio SMTP**, e `smtp_host` do GoTrue está
vazio (o projeto usa o SMTP embutido do Supabase, limitado a **2 e-mails por
hora**). Consequências: `isEmailConfigured()` é `false`, o caminho de
confirmação pelo próprio app fica desativado (o cadastro cai no e-mail do
Supabase, agora correto) e o motor de alertas grava todo disparo como `failed`.
A tela `/alertas` mostra esse aviso. Basta uma `RESEND_API_KEY` (+
`RESEND_FROM`) na Vercel para ativar os dois caminhos. **Decisão do usuário em
2026-12-05: deixar sem provedor por enquanto.**

#### Checklist para quando o e-mail for configurado

1. Vercel → Settings → Environment Variables → **Production**:
   `RESEND_API_KEY` (e `RESEND_FROM` com domínio verificado; sem domínio, o
   Resend só entrega para o dono da conta e exige `onboarding@resend.dev`).
   Alternativa: `SMTP_HOST`/`SMTP_PORT`/`SMTP_USER`/`SMTP_PASS`.
2. Redeploy (`cd web; vercel --prod --yes`) — variável nova só vale em build novo.
3. Cadastro de teste: o log **não** deve mais mostrar
   `[signup] confirmação pelo app indisponível`, e o link deve abrir
   `https://bolsa-monitor.vercel.app/auth/confirm?token_hash=…`.
4. Alerta de teste: criar um alerta de BTC já atingido, chamar
   `POST /api/app/alerts/check` e conferir em `/alertas` o histórico com
   `status = sent` (hoje fica `failed` por falta de provedor).
5. Para passar de 2 e-mails/hora **no cadastro**, configurar SMTP próprio também
   em Authentication → Emails do Supabase e subir `rate_limit_email_sent`.
6. Feito isso, o caminho de confirmação do próprio app passa a ser o principal e
   o *Site URL* do painel deixa de influenciar o cadastro.

Verificação de ponta a ponta feita com uma conta de teste descartável
(`paulosette07+teste1600@gmail.com`, senha aleatória):

1. cadastro pelo formulário em produção → usuário criado e não confirmado
   (`POST /api/app/auth/sign-in` respondia **401** `emailNotConfirmed`);
2. e-mail confirmado por SQL (não tenho acesso à caixa de entrada do usuário);
3. login pelo `/api/app/auth/sign-in` → token de 996 chars;
4. `POST /api/app/alerts` com BTC, `targetPrice: 90000`, `targetCurrency: "USD"`
   → resposta `target_currency: "USD"`;
5. `GET /api/app/alerts?active=1` → mesmo alerta, `target_currency: "USD"`;
6. alerta e conta de teste **removidos** (`price_alerts` de volta a 0 linhas,
   `auth.users` de volta a 0 para aquele e-mail).

### How 1.4.0 went out (so the next release can copy it)

1. Gates green: `tsc --noEmit`, `eslint .`, `next build`,
   `dotnet test` (115/115).
2. Zip audited before publishing: 78.9 MB, zero `.pdb`, no `appsettings.json`,
   no secrets.
3. Commit + push `main`, then `git tag -a v1.4.0` and push of the tag. The tag
   was later **force-moved** from `2993627` to `34bb74e` because the compiled
   binary changed (panel subtitle); the release asset was republished from the
   new commit so tag and `.zip` match.
4. **Web deployed by hand:** `cd web; vercel --prod --yes` (Vercel is not wired
   to the repo, so a push does not deploy). The CLI session *is* valid —
   `vercel whoami` returns `paulosette07`; the earlier `Not authorized` was a
   transient state, not a permissions problem.
5. Release asset replaced through the REST API (`repack.ps1`: publish → zip →
   delete assets → upload). Confirmed afterwards by `check-release.ps1`.
6. **After the release, documentation was corrected** (commit `1466bea`): the
   whole `memory-bank/` plus `README.md`, `desktop/README.md` and
   `desktop/LEIA-ME.txt` caught up with 1.4.0 (proventos, Configurações,
   `/api/app/dividends`, 115 tests). `LEIA-ME.txt` ships inside the `.zip`, so
   the asset was rebuilt from the **same binaries** with the updated text and
   re-uploaded (same 78.89 MB, `state=uploaded`; the tag still points at
   `34bb74e` because no code changed). Verified inside the zip afterwards:
   `LEIA-ME.txt` 2859 bytes, zero `.pdb`, `BolsaMonitor.exe` present.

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
3. Test count is **119** since 1.6.0 (`MoneyConverterTests` added 4 cases; the
   alert contract test was rewritten). Re-run `dotnet test` and update every
   occurrence whenever a test is added — `RELEASE_NOTES.md` and the `progress.md`
   table still cite 115 for 1.4.0/1.5.0, which is correct for those versions.

## Known issues / debt

| Issue | Impact | Notes |
| --- | --- | --- |
| `web/probe.ts` and the `tmp-*.mjs` scratch scripts do **not** exist | — | Verified 2026-11-29: all gone. They only linger as stale VSCode tabs. Do not "clean them up" again |
| `/configuracoes` absent from `PROTECTED_ROUTES` | Minor inconsistency | Layout still enforces auth; only the first barrier differs |
| README documents `/api/macro` and `/api/news` as authenticated; `/api/fx` is public by design | — | Keep `/api/fx` public: the desktop FX bar needs it before login |
| `AssemblyVersion` stays `1.0.0.0` while `Version`/`FileVersion` move | Fine for now | WPF does not need assembly version bumps; only change if something binds to it |
| `SUPABASE_SERVICE_ROLE_KEY` in `web/.env.local` is **invalid** | Local only | Verified 2026-12-02: the value there is 41 chars (a real `sb_secret_` key is longer) and PostgREST *and* `/auth/v1/admin/users` answer **401** with an empty body, for `apikey`, `Authorization: Bearer`, and both together. Production is unaffected — `POST /api/alerts/check` returned `{"ok":true,...}` using the key in Vercel. Re-paste the secret from Supabase → Project Settings → API keys before running anything that needs the admin client locally |

## 1.5.0 — the desktop refreshes itself (released 2026-12-02)

The web has refreshed every 5 minutes since 1.2.0 (`REFRESH_INTERVAL_MINUTES`);
the desktop only reread on open, on **Atualizar** or on a currency change. 1.5.0
closed that gap without touching anything the user is in the middle of doing.

| Piece | Where | Role |
| --- | --- | --- |
| Timer | `MainWindow.xaml.cs` | `DispatcherTimer` at `AutoRefreshMinutes`; pauses on minimise, reloads on restore |
| Round | `ShellViewModel.AutoRefreshAsync` | Reloads the current page + FX and publishes the status text |
| Silent load | `PageViewModel.RefreshInBackgroundAsync` | Runs the same `LoadAsync` with no `IsBusy` and no error takeover |
| Status | `ShellViewModel` + sidebar | "Atualizado às HH:mm · a cada N min", plus a quiet failure note |
| Preservation | `PortfolioViewModel.LoadAsync` | Re-anchors the open edit panel by id after the list is rebuilt |

**Decisions that are easy to undo by accident:**

- A failed background round **keeps the previous numbers** and only changes the
  footer text. Error boxes belong to a user-initiated load.
- If a user action is in flight (`IsBusy`) or a round is already running, the
  round is **skipped**, not queued — the next tick has fresher data anyway.
- Alert checking keeps its own timer (`AlertPollMinutes`). Changing the screen
  cadence must not change the e-mail cadence.
- The sidebar and Configurações read the same number,
  `AppOptions.EffectiveAutoRefreshMinutes` (minimum 1), so the app never promises
  5 minutes and delivers another value.

**Verified on the published binary** (not the build output), `--demo`, by UI
Automation: window `Bolsa Monitor`, sidebar showing
`Atualizado às 23:31 · a cada 5 min`, all five screens rendering their own
markers (Painel `Patrim…`, Mercado `Favoritos`/`Busque por`/`Proventos`,
Carteira `Quantidade`, Alertas `Novo alerta`, Configurações `criptomoedas`),
process alive at the end. On a **copy** of the package with
`AutoRefreshMinutes: 1`, the status advanced from **23:33 to 23:34** with no user
input — the reload is real, not just a timer.

The release was published through the REST API with the body sent as **UTF-8
bytes**; the title and body were then re-read and asserted by codepoint
(`U+2014` and `U+00E7` present, no `U+00E2`+`U+20AC`).

## 1.4.0 — the desktop catches up with the web (released 2026-12-02)

Four screens' worth of parity plus one new route. Content is documented in
`RELEASE_NOTES.md`; what matters for the codebase is below.

**Web — one new route.** `GET /api/app/dividends?ticker=PETR4&price=38.42`
(`web/app/api/app/dividends/route.ts`). `price` is optional on purpose: without it
the yield comes back `null` instead of an invented number. Authentication is
`getUserFromBearer` + `unauthorizedResponse()`, the same shape as every other
`/api/app/*` handler. In production it answers **401**, not 404 — verified
2026-12-02 against `bolsa-monitor.vercel.app`.

**Desktop — new pieces.**

| Piece | Where |
| --- | --- |
| `DividendCalculator` (port of `web/lib/market/fundamentals.ts`) | `Core/Market/DividendCalculator.cs` |
| `IDividendService` seam, so dividends never break the quote | `Core/Market/IDividendService.cs` |
| Hosted implementation over the new route | `Core/Api/ApiDividendService.cs` |
| Direct implementation (Yahoo `chart?events=div`) | `Core/Market/YahooDividendClient.cs` |
| Demo catalogue | `Desktop/Demo/DemoDividends.cs` |
| Currency preference, **per account** (by e-mail) | `Core/Preferences/DisplayCurrencyPreference.cs`, `PreferencesStore.cs` |
| Settings screen | `ViewModels/SettingsViewModel.cs`, `Views/SettingsView.xaml` |
| Portfolio split into `Stocks` (BRL) and `Crypto` (chosen currency) | `Core/Portfolio/PortfolioCalculator.cs` |

**Decisions recorded here because they are easy to undo by accident:**

- `IDividendService` is **separate** from `IMarketService`. A failing dividend
  fetch must not take the quote down with it; the card shows empty, the price
  stays.
- The preference file lives at `%APPDATA%\BolsaMonitor\preferences.json`, keyed by
  e-mail, mirroring the `bm-display-currency` cookie on the web. A corrupted file
  is swallowed and treated as "no preference" — covered by a test.
- `PortfolioCalculator` returns **groups**, plus `marketValueBrl` used only by the
  allocation bar. Costs and results are only summed when both groups are in the
  same currency.
- `DashboardViewModel.Subtitle` reads the **generated** `PositionsCount` /
  `MissingQuotesCount` properties (commit `34bb74e`). Using the backing fields
  raised `MVVMTK0034`; that is why the tag was later force-moved to that commit.

**Verified:** `dotnet test` 115/115 (13 new), clean `tsc`/`eslint`/`next build`
with `/api/app/dividends` in the map, and the executable walked screen by screen in
`--demo` by UI Automation (Painel with the four cards + active alerts, Mercado with
the dividend card — yield 19,26%, R$ 7,40 paid, quarterly, average R$ 1,85 —,
Carteira with four cards + allocation bar + edit panel, Configurações with the
currency cards and the FX rate).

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

## Verification status (2026-12-02, on `34bb74e`; re-run on `1466bea`)

| Gate | Result |
| --- | --- |
| `cd web; npx tsc --noEmit` | exit 0 |
| `cd web; npm run lint` | exit 0 |
| `cd web; npm run build` | exit 0 — all routes present, `/api/app/dividends` included |
| `dotnet test desktop/src/BolsaMonitor.Core.Tests` | 115 passed, 0 failed, 0 skipped |
| `GET /api/app/dividends?ticker=PETR4` in production | **401** — route exists, auth enforced |
| `POST /api/alerts/check` with the production `CRON_SECRET` | **200** `{"ok":true,"alertsChecked":0,...}` — the service-role key in Vercel works |
| Release asset after the docs refresh | 78.89 MB, `state=uploaded`; inside the zip `LEIA-ME.txt` 2859 bytes, 0 `.pdb`, `BolsaMonitor.exe` present |

**Supabase schema audit (2026-12-02).** All five tables — `profiles`,
`portfolio`, `price_alerts`, `alert_events`, `favorites` — answer PostgREST, so
`0001_init.sql` and `0002_favorites.sql` are both applied. Every `.from(...)` in
`web/` targets one of those five tables, and the only `display_currency`
occurrences are the `DISPLAY_CURRENCY_COOKIE` constant (a cookie, not a column),
so **no migration is pending**. The `supabase` npm packages are already the latest
resolvable (`@supabase/ssr` 0.12.7, `@supabase/supabase-js` 2.119.2).

**Grants checked against the migrations** (same day, using the anon key): every
`select` on the five tables comes back `42501 "permission denied"`. That is the
**designed** state, not a missing grant — both files grant only to
`authenticated` and `service_role` (`0001_init.sql` lines 266-271,
`0002_favorites.sql` lines 55-56). Anon cannot read any user table, and the app
never asks it to: `/api/app/*` forwards the user's own token and the cron uses
`service_role`. Column-by-column checking therefore needs a real user token; the
published 1.4.0 walkthrough against production already exercises `portfolio`,
`favorites`, `price_alerts` and `alert_events` end to end.

## Next candidate work (not started)

- `/configuracoes`: add to `PROTECTED_ROUTES` for a uniform first barrier.
- Decide whether `/api/macro` and `/api/news` still have browser consumers now
  that `/api/app/macro` and `/api/app/news` exist.
## 1.8.2 — correção do rótulo "Iniciar Bolsa Monitor" (2026-12-07)

O tema do WixStdBA é desenhado para o inglês: o `LaunchButton` herdado tem
`Width="75"`, medida que cabe "Launch" e **não** cabe "Iniciar Bolsa Monitor" — na
página de conclusão o texto saía cortado ("ar Bolsa Mon").

`desktop/installer/make-theme.ps1` agora alarga o controle para 130 px ao gerar
`desktop/installer/thm.pt-br.xml`, e as fontes base (`HyperlinkTheme.xml` e
`HyperlinkTheme.wxl`) passaram a viver em `desktop/installer/theme/`, então o
tema é reprodutível a partir do repositório.

Esse controle é um `<Button>`, não uma caixa de seleção: clicar em **Iniciar Bolsa
Monitor** abre o app e fecha o instalador; **Concluir** apenas fecha. Os dois
caminhos foram exercitados, e o app subiu com janela `Bolsa Monitor` em
`1.8.2.0`.

Os três assets da release foram republicados (setup 67,94 MB, msi 67,19 MB, zip
78,93 MB) porque o `setup.exe` anterior carregava o tema com o rótulo cortado. O
`digest` devolvido pela API ficou em cache e divergiu do build local; o download
do asset foi conferido por SHA-256 e bate com o arquivo local
(`d102a9e4405b08ceb3a4012d4b60367b0df3592051bf11d47b6331adce6e749a`).
## Cadastro sem confirmação por e-mail (2026-12-08)

Pedido do usuário: o e-mail de confirmação **nunca chegava** (produção segue sem
`RESEND_API_KEY`/SMTP, e o SMTP embutido do Supabase tem cota de 2/h), então todo
cadastro virava uma conta pendente que ninguém conseguia ativar. A decisão foi
remover a etapa: **o cadastro é aceito direto**, pelo site ou pelo app.

| Peça | Onde | Papel |
| --- | --- | --- |
| `createConfirmedAccount` | `web/lib/auth/account-creation.ts` | cria o usuário com `email_confirm: true` pela Admin API (service role) |
| `signUpAction` reescrita | `web/app/actions/auth.ts` | cria a conta, faz `signInWithPassword` na mesma requisição e redireciona para `/painel` |
| `RegisterForm` sem tela de sucesso | `web/app/(auth)/cadastro/register-form.tsx` | só resta o estado de erro; sucesso = redirecionamento |
| `0004_confirm_pending_users.sql` | `web/supabase/migrations/` | confirma (`email_confirmed_at = now()`) as contas que ficaram pendentes no fluxo antigo |
| Mensagens | `web/lib/auth/messages.ts`, `web/lib/app-api/auth.ts` | "email not confirmed" agora é caso de suporte, não instrução para abrir e-mail |

**Removido (código órfão):** `lib/auth/confirmation-email.ts`,
`lib/email/confirmation-template.ts`, `lib/config/site-url.ts` (só existia para
montar o link do e-mail), os exports de template em `lib/email/index.ts` e a
variável `NEXT_PUBLIC_SITE_URL` (documentação + `lib/env.ts`). O envio de alerta
por e-mail continua intacto — o cadastro é que não manda mais nada.

**Contrato que ficou de pé:** `POST /api/app/auth/sign-in` segue igual; contas
antigas pendentes voltam a entrar depois da migração 0004. O caminho de reserva
(sem `SUPABASE_SERVICE_ROLE_KEY`) usa `signUp` e só aceita o resultado quando o
projeto já dispensa a confirmação (sessão volta preenchida); se o painel ainda
exigir confirmação, o cadastro falha com mensagem clara em vez de criar conta
inutilizável.

**Verificado em 2026-12-08:** `tsc --noEmit`, `eslint .` e `next build` com
**exit 0** (19 rotas, `/cadastro` presente) e um teste real contra o projeto
Supabase com `node --env-file web/.env.local` — `ADMIN_CREATE_OK`,
`SIGNIN: OK` sem nenhum e-mail, `CLEANUP: OK` (usuário de teste
`probe-cadastro-*@bolsamonitor.test` apagado na mesma execução).

**Nota para a próxima release:** `desktop` não mudou. Se o site for publicado,
o `NEXT_PUBLIC_SITE_URL` que ainda existe na Vercel fica sem uso — pode ser
removido de lá sem efeito colateral.
## Publicação da 1.9.0 e correção sobre a migração 0004 (2026-12-08)

A seção anterior citava `web/supabase/migrations/0004_confirm_pending_users.sql`.
**Essa migração foi descartada e o arquivo apagado:** o endpoint `/database/query`
da Management API roda com um papel que **não é dono de `auth.users`** e responde
`42501: must be owner of table users`. A verificação que acompanhou a tentativa
mostrou `pendentes-antes: 0` — não havia nenhuma conta presa em produção, então
não era preciso migrar dado nenhum.

No lugar dela, a liberação de conta antiga virou código: em
`web/lib/auth/account-creation.ts`, quando a Admin API responde "already
registered", `confirmExistingAccount` acha o usuário com `generateLink` (o link é
descartado) e chama `updateUserById(id, { email_confirm: true })`. Falha aí não
muda a resposta ao usuário — é só uma segunda chance para conta velha.

### O que foi publicado

| Alvo | Resultado |
| --- | --- |
| Supabase | nada a aplicar — 3 contas, **todas** com `email_confirmed_at` preenchido |
| Vercel | deploy de produção `bolsa-monitor-c4f7bjqr2`, `Ready in 26s`, alias `https://bolsa-monitor.vercel.app` |
| GitHub | commit `fc407a7` (código da web) + `ce65500` (release), tag `v1.9.0` |
| Release | `474290424` — `-setup.exe` 67,97 MB, `.msi` 67,23 MB, `.zip` 78,93 MB, os três `state=uploaded`; título com `U+2014` e `U+00E7`, corpo sem mojibake |
| Desktop | `Version`/`FileVersion` 1.9.0, `dotnet test` **146/146**, `BolsaMonitor.exe` aberto em `--demo` com janela `Bolsa Monitor` e `FileVersion 1.9.0.0` |

### Cadastro provado em produção (não só em build)

Fluxo real no navegador contra `https://bolsa-monitor.vercel.app/cadastro`:
preencher e-mail/senha/confirmação → **Criar conta** → redirecionou para
`/painel` **já autenticado** (`teste-cadastro-1900@bolsamonitor.test`, cabeçalho
com a conta e dados de mercado carregando). Nenhum e-mail saiu. O usuário de
teste foi apagado depois pela Admin API (`confirmed=true` antes de sair), e o
projeto voltou às 3 contas reais, todas confirmadas.

**Detalhe de ferramenta:** a Admin API do Supabase **recusa** a secret key vinda
do `Invoke-RestMethod` do PowerShell (`Forbidden use of secret API key in
browser`). Para falar com `/auth/v1/admin/*` fora do runtime do Next, use Node
(`node --env-file web/.env.local arquivo.mjs`) com `@supabase/supabase-js`.

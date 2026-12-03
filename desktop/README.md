# Bolsa Monitor — app desktop (WPF)

Cliente Windows do Bolsa Monitor: acompanha cotações da B3 e criptomoedas em reais,
controla a carteira em quantidade exata de cotas, mostra proventos e dispara alertas de preço
por e-mail.
Usa a **mesma conta** do app web (servidor e banco), então carteira, favoritos e alertas
são compartilhados entre as duas interfaces.

## Requisitos

- Windows 10/11
- [.NET SDK 8.0](https://dotnet.microsoft.com/download/dotnet/8.0) (`dotnet --version` deve responder 8.x)

## Como rodar

```powershell
# a partir da raiz do repositório
dotnet build desktop/BolsaMonitor.slnx
dotnet run --project desktop/src/BolsaMonitor.Desktop
```

O executável também fica em
`desktop/src/BolsaMonitor.Desktop/bin/Debug/net8.0-windows/BolsaMonitor.Desktop.exe`.

## Modos de dados

O app tem três montagens, escolhidas em `App.xaml.cs` e em nenhum outro lugar:

| Modo | Como é ligado | De onde vêm os dados |
| --- | --- | --- |
| **Hospedado** (padrão da release) | `appsettings.defaults.json` já traz `ApiBaseUrl` | servidor do Bolsa Monitor (`/api/app/*`), com o token do próprio usuário |
| **Direto** | `ApiBaseUrl` vazio | Brapi, CoinGecko, Yahoo e BCB consultados pelo app |
| **Demonstração** | `--demo` na linha de comando | dados em memória, sem rede |

No modo hospedado a release **não carrega chave nenhuma** — nem Brapi, nem CoinGecko, nem
Resend/SMTP, nem a URL e a chave do Supabase. O executável conhece apenas `ApiBaseUrl`.

Quem fala com o Supabase é o servidor: login, renovação de sessão, carteira, favoritos,
alertas e proventos passam por `/api/app/*`, autenticados com o token do próprio usuário. O
que o app grava em disco é apenas esse par de tokens (access + refresh), cifrado com DPAPI no
perfil do Windows — é dado do usuário, não credencial do serviço.

Precedência de configuração, do mais fraco ao mais forte: `appsettings.defaults.json` →
`appsettings.json` → variáveis de ambiente `BOLSAMONITOR_*`.

### Faixa do dólar

A cotação do dólar comercial aparece no rodapé de **todas** as telas, inclusive no login —
antes de existir sessão. Ela usa `GET /api/fx`, que é público justamente por isso, e se
atualiza junto com o refresh automático das telas (5 minutos). Se a fonte cair, a faixa
mantém o último número em vez de sumir.

### Atualização automática (5 minutos, como na web)

As informações se atualizam sozinhas, no mesmo ritmo de `REFRESH_INTERVAL_MINUTES` da web:
**Painel, Mercado, Carteira, Alertas e Configurações** releem os dados e a faixa do dólar
busca o câmbio de novo a cada `AutoRefreshMinutes` (5 por padrão, em `appsettings.json`).

Como isso funciona sem atrapalhar:

- o **timer** fica em `MainWindow.xaml.cs` (`DispatcherTimer`), então as ViewModels seguem
  sem dependência de UI e testáveis;
- a recarga é **em segundo plano** (`PageViewModel.RefreshInBackgroundAsync`): nada de tela
  de carregamento, de desabilitar os campos ou de apagar o que está sendo digitado — o range
  do gráfico, o formulário de cadastro e o painel de edição da carteira continuam como
  estavam (inclusive reancorando a edição pelo id da posição);
- se o usuário estiver no meio de uma ação (`IsBusy`), a rodada é **descartada** e a próxima
  acontece no intervalo seguinte;
- se a fonte cair, a tela **mantém os dados anteriores** e a barra lateral avisa
  ("Sem atualização às HH:mm · motivo") em vez de trocar preço por mensagem de erro;
- **minimizar** a janela pausa os timers e restaurar relê na hora — o mesmo motivo pelo qual
  o navegador estrangula o refresh de uma aba em segundo plano.

Na barra lateral, acima do status de alertas, fica o mesmo texto que a web mostra ao lado do
botão Atualizar: "Atualizado às 14:32 · a cada 5 min" (antes da primeira leitura,
"Atualiza sozinho a cada 5 min"). O botão **Atualizar** do topo de cada tela força a leitura
na hora e usa o mesmo caminho de código.

### Modo demonstração (sem chaves, sem rede)

```powershell
dotnet run --project desktop/src/BolsaMonitor.Desktop -- --demo
```

O modo demo troca as dependências externas por implementações em memória
(`desktop/src/BolsaMonitor.Desktop/Demo/`):

- catálogo fixo de nove ativos (PETR4, VALE3, ITUB4, BBDC4, HGLG11, MXRF11, BTC, ETH, SOL)
  com histórico gerado por random walk semeado — os gráficos são reais, só não são cotações vivas;
- carteira de exemplo com cinco posições;
- três alertas e três eventos de disparo no histórico;
- ficha de proventos sintética por ativo (`DemoDividends`), com datas recuadas a partir de hoje.

Serve para revisar layout e fluxo completo sem configurar nada.

## Configuração

**No modo hospedado não é preciso criar arquivo nenhum**: `appsettings.defaults.json`
(versionado, só dados públicos) traz o `ApiBaseUrl` do servidor. Baixar o executável e
abrir basta — e não há URL nem chave de banco no pacote.

Para o modo **direto**, copie o modelo e preencha as chaves do seu provedor:

```powershell
Copy-Item desktop/src/BolsaMonitor.Desktop/appsettings.example.json `
          desktop/src/BolsaMonitor.Desktop/appsettings.json
```

`appsettings.json` é copiado para o diretório de saída no build e **não é versionado**
(ver `desktop/.gitignore`). Ele sobrescreve os defaults chave por chave — dá para trocar
só o `SupabaseUrl`, por exemplo, sem repetir o resto.

| Chave | Para que serve |
| --- | --- |
| `ApiBaseUrl` | Endereço do servidor. **Preenchido = modo hospedado**; vazio = modo direto. |
| `SupabaseUrl` / `SupabaseAnonKey` | **Só no modo direto.** Login e acesso ao banco pelo próprio app. No modo hospedado são ignorados. |
| `BrapiToken` | Só no modo direto. Sem token a Brapi responde com limite menor. |
| `CoinGeckoApiKey` | Só no modo direto. Enviado como `x-cg-demo-api-key`. |
| `EmailProvider` | Só no modo direto: `resend` (padrão) ou `smtp`. |
| `ResendApiKey` / `ResendFrom` | Envio via Resend (modo direto). |
| `SmtpHost` / `SmtpPort` / `SmtpSecure` / `SmtpUser` / `SmtpPassword` / `SmtpFrom` | Envio via SMTP (modo direto; ex.: Gmail com senha de app). |
| `AutoRefreshMinutes` | Cadência do refresh automático das telas, em minutos (`5` = o mesmo ritmo da web). Mínimo 1. | 
| `AlertPollMinutes` | Cadência da verificação de alertas feita pelo app, em minutos. Mínimo 1. |

No modo direto, `SupabaseUrl`/`SupabaseAnonKey` são obrigatórios. Sem e-mail configurado o
app funciona normalmente e mostra um aviso na tela de Alertas — você continua vendo quais
alertas seriam disparados. No modo hospedado nada disso é necessário: a autenticação e o
envio são do servidor e esse aviso nem aparece.

## Configurações (tela)

A tela **Configurações** (1.4.0) concentra duas coisas:

- **Moeda das criptomoedas** — `Real` ou `Dólar`. A escolha vale imediatamente no Mercado, no
  Painel e na Carteira, porque `DisplayCurrencyPreference` é um serviço único e publica um
  evento `Changed` de que as telas dependem. Ações e FIIs **nunca** mudam de moeda: a B3
  negocia em reais e converter o preço inventaria um número.
- **Câmbio do dia** — valor de `GET /api/fx` com a fonte (`bcb`, `yahoo` ou `none`) e a data
  de referência, para o usuário saber sobre qual cotação a conversão foi feita. Com a cripto
  em **real** o bloco diz "não se aplica (cripto em reais)": não há conversão acontecendo, e
  exibir uma taxa ali sugeriria que existe.

A preferência é **do cliente, não da conta no servidor**: fica em
`%APPDATA%\BolsaMonitor\preferences.json`, com uma entrada por e-mail (o modo `--demo` usa a
chave `local`). Na web o equivalente é o cookie `bm-display-currency`. Trocar de PC não muda a
escolha do outro, exatamente como acontece entre navegadores.

O arquivo é lido de forma tolerante: corrompido ou ilegível, é ignorado e a próxima gravação
o recria — preferência perdida não pode impedir o app de abrir.

## Proventos

A ficha de proventos abre junto com a cotação no Mercado: **yield de 12 meses**, **total pago
no período**, **cadência inferida** (mensal, trimestral, semestral, anual ou irregular), **média
por pagamento**, **últimos proventos** e **estimativa do próximo**.

Quem calcula é o servidor. `ApiDividendService` chama
`GET /api/app/dividends?ticker=PETR4&price=38.42` e o `price` em reais vai na query porque o
yield é calculado sobre ele — sem preço a rota devolve `dividendYield: null` em vez de
inventar um número. No modo **direto** o app usa `YahooDividendClient`
(`chart?events=div`, sem chave) e `DividendCalculator` faz a mesma conta localmente.

A regra herdada do web: **provento nunca derruba a cotação**. Qualquer falha na ficha
(rota fora, ativo sem proventos, rede) vira `null` e o card do ativo continua com preço e
gráfico. Tudo é sempre em reais, inclusive na cripto.

## Alertas

A checagem roda em mais de um lugar, de propósito:

1. **Cron do servidor** (`web/app/api/alerts/check`, via GitHub Actions) — garante o
   disparo com o app fechado.
2. **Neste app**, a cada `AlertPollMinutes` (5 por padrão) e no botão *Verificar agora*.

Quem executa o passo 2 depende do modo de dados:

- **hospedado**: o app faz `POST /api/app/alerts/check` e o **servidor** cota, avalia e
  envia (`ApiAlertRunner`). É por isso que a release não precisa de credencial de e-mail;
- **direto/demonstração**: o `AlertMonitor` roda dentro do app, com as credenciais do
  `appsettings.json`.

Os caminhos compartilham a mesma trava (`TryClaimAsync`, que grava `last_notified_at` antes
de enviar), então nunca saem dois e-mails do mesmo alerta — nem quando o desktop e o cron
rodam no mesmo minuto.

## Testes

```powershell
dotnet test desktop/src/BolsaMonitor.Core.Tests
```

115 testes: matemática da carteira, avaliação de alertas, proventos
(`DividendCalculatorTests` — cadência, yield sobre o preço, projeção e histórico vazio),
formatação pt-BR, parsing de RSS e o **contrato JSON** de `/api/app/*` — `ApiJsonTests`
(mercado e ficha de proventos), `AccountJsonTests` (sessão) e `RowsJsonTests` (carteira,
favoritos, alertas). São testes puros: nenhum toca rede, banco ou disco.

O bloco de contrato existe porque o desktop hospedado não vê o código da web: se um campo
mudar de nome no servidor, o app quebraria em produção sem build vermelho. Cada teste fixa
o JSON que a API devolve hoje.

## Estrutura

```
desktop/
├── BolsaMonitor.slnx
└── src/
    ├── BolsaMonitor.Core/          # sem WPF: pode ser testado e reusado
    │   ├── Alerts/                 # AlertEvaluator (regras), IAlertRunner, AlertMonitor (execução local)
    │   ├── Api/                    # cliente do servidor (/api/app/*), DTOs e parsers do JSON
    │   ├── Data/                   # ISessionService + repositórios (Supabase no modo direto, API no hospedado)
    │   ├── Email/                  # Resend, SMTP e o HTML do e-mail
    │   ├── Formatting/             # BrlFormat — moeda, percentual, datas em pt-BR
    │   ├── Market/                 # Brapi, CoinGecko, Yahoo (proventos) e o serviço que unifica tudo
    │   ├── Models/                 # records de mercado, proventos e do banco
    │   ├── Options/                # AppOptions
    │   ├── Persistence/            # SessionStore (sessão do Supabase em disco)
    │   ├── Portfolio/              # PortfolioCalculator — toda a matemática da carteira
    │   └── Preferences/            # DisplayCurrencyPreference + PreferencesStore
    ├── BolsaMonitor.Desktop/       # WPF
    │   ├── Charts/                 # PriceChartFactory (LiveCharts)
    │   ├── Converters/             # conversores de binding
    │   ├── Demo/                   # implementações em memória do modo --demo (inclui DemoDividends)
    │   ├── Interop/                # DarkTitleBar (DWM)
    │   ├── Resources/Theme.xaml    # paleta e estilos compartilhados
    │   ├── ViewModels/             # MVVM com CommunityToolkit.Mvvm
    │   └── Views/                  # XAML (Painel, Mercado, Carteira, Alertas, Configurações)
    └── BolsaMonitor.Core.Tests/    # xUnit
```

`BolsaMonitor.Core` não referencia WPF: dá para rodar em teste e reaproveitar em outro host.

## Paridade com o app web

O desktop não é uma reimplementação livre — ele segue o web, que é a referência:

- **Carteira**: `PortfolioCalculator` reproduz `web/lib/portfolio.ts`, inclusive a variação
  do dia, que usa `preço / (1 + percentual/100)` para recuperar o fechamento anterior.
  Usar `preço * (1 - percentual/100)` superestimaria a alta. Os dois resumos (ações em reais,
  cripto na moeda escolhida) seguem a mesma separação de `summarizePositions`.
- **Proventos**: `DividendCalculator` reproduz `computeDividendMetrics` de
  `web/lib/market/fundamentals.ts`, com os mesmos cortes de cadência e a mesma regra de
  yield nulo sem preço.
- **Alertas**: mesmas colunas (`condition`, `target_price`, `last_notified_at`,
  `cooldown_minutes`, `provider`) e as mesmas regras de `web/lib/alerts/run.ts`.
- **Moeda**: `DisplayCurrencyExtensions.ForAsset` só deixa a preferência valer para cripto,
  igual a `displayCurrencyFor` de `web/lib/money.ts`.
- **Cotações**: mesmas fontes e o mesmo formato de chave (`Stock:PETR4`, `Crypto:BTC`),
  então as duas interfaces leem o mesmo cache e concordam nos números.

## Aparência

Tema escuro com acento esmeralda e numerais monoespaçados, espelhando o app web.
A paleta e os estilos ficam todos em `desktop/src/BolsaMonitor.Desktop/Resources/Theme.xaml`
— inclusive o template próprio de `ComboBox` e `ScrollBar`, porque os padrões do Windows
são claros e quebrariam o tema.

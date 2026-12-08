# Product Context — Bolsa Monitor

## Why this exists

A Brazilian retail investor holds B3 stocks/FIIs and some crypto, and today has to
open three or four different sites to know how the day is going: one for the
stock quote, one for the dollar, one for crypto, one for news. There is no
single place that answers "how is my money today, and did any of my target
prices hit?".

Bolsa Monitor answers exactly that, in Portuguese, with the B3 as the centre of
gravity and crypto as a companion — not the other way round.

## Problems it solves

| Problem | How the product answers |
| --- | --- |
| "I don't know my real result" | Portfolio with exact quantity, average price, profit in R$ and %, day change computed from the previous close |
| "I have to check prices manually all day" | Auto refresh every 5 minutes on Painel/Mercado/Carteira, plus a manual **Atualizar** button |
| "I missed the moment to sell/buy" | Price alerts with `above`/`below` conditions delivered by e-mail, evaluated by a server cron *and* by the desktop app |
| "Stocks and crypto in different currencies confuse me" | Two separate summaries — **Patrimônio B3** (R$) and **Cripto** (R$ or US$) — never summed into a fake single number |
| "Quotes are all over the place" | One market facade (`lib/market`) with source fallback (Brapi → Yahoo, BCB → Yahoo), so a provider outage degrades instead of breaking |
| "I want the same data on my desktop" | The WPF app logs in with the same account and reads/writes the same Supabase tables |

## How it should work (user experience goals)

**Web** — dark UI, emerald accent, monospaced numerals, Tailwind v4. Five private
screens behind a fixed shell (`AppShell`): `/painel`, `/mercado`, `/carteira`,
`/alertas`, `/configuracoes`. A public `/login` and `/cadastro`. A fixed FX bar
sits at the top of every screen showing USD/BRL with source and time.

**Desktop** — same visual language: dark theme, emerald accent,
monospaced numerals, palette and styles all in
`desktop/src/BolsaMonitor.Desktop/Resources/Theme.xaml` (including custom
`ComboBox` and `ScrollBar` templates, because Windows defaults are light and
would break the theme). The FX bar is at the *bottom* of every screen, including
the login screen — that is the one number a Brazilian wants before logging in.

### Tone and language

- Everything the user reads is **pt-BR**, second person, direct, no jargon.
- Numbers: `R$ 1.234,56` and `US$ 1,234.56`, `+1,23%` / `-1,23%`. Formatted by
  `web/lib/format.ts` (web) and `BrlFormat` (desktop). It is fine for the two to
  differ in locale style — each follows its platform's convention.
- Errors explain what to do, not what failed internally. Example:
  "A fonte de dados limitou as consultas agora (HTTP 429). Aguarde alguns
  segundos e tente novamente."
- No investment advice. `LEIA-ME.txt` states it explicitly.

### Deliberate UX decisions worth remembering

1. **A missing block beats an error screen.** If the news feeds all fail, the
   news section simply does not render. If BCB and Yahoo both fail, the FX bar
   shows "—". Nothing throws a 500 at the user for a third-party outage.
2. **The favorite star is silent on failure.** A favorite that fails to save
   must not break the quote page (`app/actions/favorites.ts` swallows errors).
3. **The crypto currency toggle is not a global switch.** It changes crypto
   only; the B3 card keeps `real (BRL)` and the toggle does not even appear for
   stocks.
4. **Editing a position never rewrites its cost.** `avg_price` is stored in BRL;
   `Position.avgPriceBase` carries the original value back to the edit form, so
   switching display currency cannot corrupt what the user typed.
5. **Favorites are not holdings.** Up to 12 tickers, no quantity, no average
   price. The portfolio remains the only source of position data.

## Users

One persona, really: a Brazilian individual investor comfortable with tickers,
who reads Portuguese and wants a fast daily check, mostly on desktop at market
hours and on the phone/desktop app otherwise. Technically able enough to run an
`.exe`, not interested in configuring anything — hence the zero-config hosted
mode.

## Screens and their job

| Screen | Job |
| --- | --- |
| `/painel` | Overview: four macro indicators, Selic/IPCA, portfolio summary, news in three cuts, holdings chart |
| `/mercado` | One asset in depth: quote, range chart, dividends card (B3), plus the favorites strip |
| `/carteira` | Positions table/cards: quantity, average price, market value, profit, allocation bar |
| `/alertas` | Create/toggle/delete alerts, see last checked price and trigger history |
| `/configuracoes` | Crypto display currency, FX rate with source/date, refresh cadence explanation |
| `/login`, `/cadastro` | Supabase e-mail/password auth with e-mail confirmation |

Desktop mirrors Painel, Mercado, Carteira and Alertas as WPF views with the same
capabilities, plus a login window.
## Atualização 2026-12-08 — cadastro sem confirmação por e-mail

A linha `/login`, `/cadastro` na tabela de telas acima citava "e-mail
confirmation" e está **superada**. O que vale agora:

- **Cadastro é imediato.** O usuário preenche nome/e-mail/senha e já entra
  autenticado em `/painel`; nenhum e-mail é enviado e nenhuma etapa de ativação
  existe. Motivo: o projeto não tem provedor de e-mail configurado (o SMTP
  embutido do Supabase limita a 2 e-mails/hora), então a confirmação nunca
  chegava e a conta ficava inutilizável.
- **Consequência de UX:** a tela de "confirme seu e-mail" desapareceu. O que o
  usuário vê é o painel, ou uma mensagem de erro clara (e-mail já cadastrado,
  senha curta, senhas diferentes).
- **Contas antigas pendentes** continuam válidas: foram liberadas pela migração
  `0004_confirm_pending_users.sql`.
- **Alertas por e-mail não mudam** — aquele canal é outro e segue como estava.
### Correção (2026-12-08)

O item acima citava a migração `0004_confirm_pending_users.sql` como forma de
liberar contas antigas. **Essa migração não existe** — foi descartada porque o
editor SQL da Management API não tem permissão sobre `auth.users`, e a contagem
mostrou zero contas pendentes. A liberação acontece no próprio cadastro: ao
receber "e-mail já cadastrado", o app confirma o e-mail daquela conta
(`confirmExistingAccount` em `web/lib/auth/account-creation.ts`) e o login passa
a funcionar na sequência.

O que o usuário vê continua sendo o descrito acima — cadastro imediato, sem
etapa de e-mail.

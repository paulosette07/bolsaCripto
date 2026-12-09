# Versão 1.12.0 — ficha completa de ativos: indicadores, especialistas, sentimento e notícias (Web + Windows)

## Por que esta versão existe

Ao abrir uma ação, FII ou criptomoeda no **Mercado**, antes apareciam apenas o preço, o gráfico e (na B3) os proventos. Agora cada ativo traz uma ficha completa de análise — no estilo das grandes plataformas — com múltiplos fundamentalistas, consenso de especialistas com preço-alvo, tokenomics e sentimento de mercado para criptos, perfil do ativo e notícias filtradas especificamente para aquela empresa ou moeda.

## O que muda

### 1. Ações e FIIs (B3)

- **Indicadores fundamentalistas e Yield:** Dividend Yield, Valor de mercado, P/L, P/VP, ROE, Margem líquida, Payout, EV/EBITDA, LPA, Crescimento de receita, Beta, Volume do dia e barra visual da **Faixa de 52 semanas**.
- **Consenso de especialistas:** recomendação consolidada (*Compra forte*, *Compra*, *Manter*, *Venda*), nota média (`1–5`), **Preço-alvo mínimo / médio / máximo** com potencial de alta/queda (%) sobre o preço atual e barra empilhada com a **distribuição de votos** dos analistas.
- **Sobre a empresa:** setor, indústria, colaboradores, site oficial e resumo corporativo.

### 2. Criptomoedas

- **Indicadores de mercado e tokenomics:** selo de **Rank**, Market Cap, Volume 24h (e relação Vol/MCap), FDV, **Máxima Histórica (ATH)** com distância percentual, **Mínima Histórica (ATL)**, variações de **7D / 30D / 1A** e barra de **Oferta em circulação vs. Oferta máxima**.
- **Sentimento e visão de mercado:** barra de **Sentimento da comunidade** (`% otimista` vs. `% pessimista`) e o **Índice Medo e Ganância Cripto (0–100)** em português.
- **Sobre o projeto:** categorias, data de gênese, site oficial e resumo.

### 3. Notícias específicas do ativo e nova rota `/api/app/asset-insights`

- **Notícias sobre o ativo:** até 6 manchetes recentes em português filtradas especificamente para a empresa ou criptomoeda aberta, clicáveis para abrir no navegador.
- **Arquitetura hospedada preservada:** o app Windows consulta `GET /api/app/asset-insights` no servidor do Bolsa Monitor com o token do usuário, sem chaves no pacote e sem derrubar a cotação caso alguma fonte secundária oscile.
- **Pacotes Windows (`1.12.0`):** novos `BolsaMonitor-win-x64-1.12.0-setup.exe`, `.msi` e `.zip`.
- **Banco de dados:** nenhuma migração nesta versão.

---

## Verificação

- Web: `tsc --noEmit`, `eslint .` e `next build` verdes, deploy publicado na Vercel e `GET /api/app/asset-insights` verificado em produção (`401` sem token).
- Desktop: `dotnet build` (`Release`, 0 avisos, 0 erros) e `dotnet test`: **163/163** aprovados (3 novos testes de contrato em `AssetInsightsJsonTests`).
- Interface Windows (`--demo`): ficha completa validada em **PETR4** (indicadores, yield, consenso de especialistas, preço-alvo, perfil e notícias) e em **BTC** (tokenomics, rank `#1`, oferta, sentimento, Medo e Ganância, sobre e notícias).

# Versão 1.11.0 — gráfico interativo profissional (Web + Windows)

## Por que esta versão existe

O gráfico de preços no aplicativo Windows era estático (sem tooltip, sem mira, sem zoom e colorido pela variação de 24h mesmo quando o ativo caía no período selecionado), e o gráfico da Web tinha apenas um tooltip básico. Agora os dois aplicativos entregam um gráfico financeiro interativo no padrão de plataformas grandes (TradingView, Google Finance, Yahoo Finance e CoinGecko).

## O que muda

### 1. Leitura interativa ao vivo (crosshair, eixos e cabeçalho)

- **Crosshair completo:** passar o mouse trava linhas guia vertical e horizontal no ponto mais próximo com marcador luminoso, pílula de preço no **eixo Y à direita**, pílula de data/hora no **eixo X** e cartão HUD flutuante (que inverte de lado perto das bordas).
- **Cabeçalho dinâmico:** ao percorrer o gráfico, o preço grande, a variação e o horário no topo da tela acompanham o ponto sob o cursor em tempo real e retornam à cotação atual ao sair.
- **Cor fiel ao período:** linha, gradiente vertical e pílula do último preço no eixo Y refletem a direção do recorte visível, com linha pontilhada de referência na abertura do período.

### 2. Zoom, navegação, régua de medição e ferramentas de análise

- **Zoom e pan:** roda do mouse aplica zoom ancorado no cursor (ou botões `−`, `+` e `Resetar`), arraste horizontal percorre a série quando ampliado com auto-ajuste do eixo Y e duplo clique (ou `Esc`) volta a 100%.
- **Medição de trecho:** arraste entre dois pontos (ou ative **Medir** / segure `Shift` + arraste) para destacar o intervalo com variação percentual, diferença absoluta, preços inicial/final e duração.
- **Resumo do período e extremos:** faixa superior com variação do recorte, **Abert.**, **Máx.** e **Mín.**, além de marcadores discretos de pico e fundo direto na curva.
- **Controles extras:** alternância **Área / Linha**, sobreposição de **Média Móvel (`MM`)** adaptativa e **escala logarítmica (`Log`)**.

### 3. Aplicativo Windows mais leve (`1.11.0`)

- O novo controle vetorial nativo em WPF substitui o LiveCharts/SkiaSharp, removendo os binários nativos pesados do pacote e deixando o aplicativo mais rápido e leve.
- Novos `BolsaMonitor-win-x64-1.11.0-setup.exe`, `.msi` e `.zip`.
- **Banco de dados:** nenhuma migração nesta versão.

---

## Verificação

- Web: `tsc --noEmit`, `eslint .` e `next build` verdes e deploy publicado na Vercel.
- Desktop: `dotnet build` (`Release`, 0 avisos, 0 erros) e `dotnet test`: **160/160** aprovados (9 novos testes em `PriceChartMathTests`).
- Interface Windows (`--demo`): barra de estatísticas (`Abert.`, `Máx.`, `Mín.`), alternância `Área`/`Linha`, `MM`, `Log`, `Medir` e fluxo de zoom (`+` → `Resetar`) verificados no executável publicado.

# Versão 1.10.0 — SMTP por conta (Web + Windows) e alerta único por cruzamento

## Por que esta versão existe

Os alertas só avisavam por notificação local porque o servidor não tinha um provedor de e-mail
configurado, e um alerta disparado continuava repetindo avisos a cada cooldown enquanto o preço
permanecesse além da marca. Agora cada conta pode configurar seu próprio servidor SMTP (na Web
ou no Windows) e cada alerta dispara **uma única vez** ao cruzar o alvo, só voltando a disparar
se o preço recuar para o lado oposto e cruzar a marca novamente.

## O que muda

### 1. Configuração de SMTP por conta (Web e Windows)

- **Configurações → E-mail de alertas (SMTP):** disponível na Web (`/configuracoes`) e no app
  Windows com host, porta, SSL/TLS direto (`465`) ou STARTTLS (`587`), usuário, senha / senha de
  app, remetente opcional, destinatário opcional e botão **Testar envio**.
- **Sincronizado e cifrado:** a configuração fica salva na conta (`user_smtp_settings`), com a
  senha cifrada em **AES-256-GCM** no servidor — configurar na Web ou no Windows vale para os
  dois aplicativos e para as verificações automáticas do servidor.
- **E-mail + notificação juntos:** quando o SMTP está ativo, todos os alertas disparam tanto a
  notificação do Windows/navegador quanto o e-mail pelo seu SMTP.

### 2. Disparo único com rearme ao recuar da marca

- **Trava `is_triggered` (`0004_smtp_and_alert_latch.sql`):** ao cruzar o preço-alvo, o alerta
  dispara uma vez e fica travado enquanto o preço permanecer além da marca.
- **Rearme automático:** assim que o preço recuar para o lado oposto (abaixo do alvo em alertas
  de alta, ou acima do alvo em alertas de baixa), o alerta rearma automaticamente para disparar
  de novo numa próxima travessia. Reativar um alerta pausado também rearma a trava.

### 3. Pacotes Windows (`1.10.0`)

- Novos `BolsaMonitor-win-x64-1.10.0-setup.exe`, `.msi` e `.zip`.

---

## Verificação

- Web: `tsc --noEmit`, `eslint .` e `next build` verdes (`/api/app/smtp` e `/api/app/smtp/test` no mapa) e deploy publicado na Vercel.
- Desktop: `dotnet build` (`Release`, 0 erros) e `dotnet test`: **151/151** aprovados.
- Interface Windows (`--demo`): card SMTP verificado em **Configurações** (salvar → `Ativo`, testar envio, remover → `Não configurado`).

# Versão 1.9.3 — busca de ativos ao digitar em Mercado, Alertas e Carteira

## Por que esta versão existe

No aplicativo Windows, a busca de ativos no **Mercado** abria as sugestões abaixo da faixa de
Favoritos (fora da área visível quando havia cards salvos) e clicar em **Buscar** ou apertar
`Enter` não carregava o ativo escolhido. Além disso, os campos **Código do ativo** em
**Alertas** e **Carteira** não tinham sugestões ao digitar.

## O que muda

- **Autocomplete flutuante reutilizável (`AssetSearchBox`):** ao digitar 2 ou mais caracteres,
  abre um dropdown escuro logo abaixo do campo com código, selo **B3 / Cripto** e nome, com
  navegação por teclado (`↑`, `↓`, `Enter`, `Esc`) e botão `×` para limpar.
- **Mercado:** removido o painel antigo de sugestões abaixo dos favoritos; selecionar um item
  do dropdown, apertar `Enter` ou clicar em **Buscar** carrega cotação, gráfico e proventos
  imediatamente (com fallback direto pelo código digitado caso a busca venha vazia).
- **Alertas e Carteira:** o campo **Código do ativo** passa a sugerir ativos da B3 e criptos
  enquanto você digita e, ao escolher, preenche automaticamente o código, o **Tipo**
  (`Bolsa` / `Criptomoeda`) e o identificador da cripto (`cryptoId`).
- **Pacotes Windows (`1.9.3`):** novos `BolsaMonitor-win-x64-1.9.3-setup.exe`, `.msi` e `.zip`.
  A web não muda nesta versão.

---

## Verificação

- `dotnet build` (`Release`, 0 erros) e `dotnet test`: 146/146 aprovados.
- Verificação na interface (`--demo`): dropdown flutuante e seleção conferidos no **Mercado**
  (`btc` → Bitcoin, `vale` + Buscar → Vale ON), em **Alertas** (`bt` → `BTC`) e na **Carteira**
  (`eth` → `ETH`, tipo ajustado automaticamente para cripto).

# Versão 1.9.2 — atualização imediata das listas de alertas e carteira

## Por que esta versão existe

Ao criar, pausar, ativar ou excluir um alerta no aplicativo Windows, a operação era salva no
servidor e a mensagem de confirmação aparecia, mas a lista na tela não era atualizada até o
usuário clicar manualmente em **Atualizar**. O mesmo acontecia ao adicionar, editar ou remover
posições na **Carteira**.

A causa estava em `PageViewModel.RunGuardedAsync`, que ignora chamadas reentrantes enquanto
`IsBusy` está ativo: as ações chamavam `LoadAsync()` (que também usa `RunGuardedAsync`) de
dentro do próprio `RunGuardedAsync`, fazendo a recarga retornar sem executar.

## O que muda

- **Alertas (`AlertsViewModel`):** criar, pausar/ativar, excluir e *Verificar agora* agora
  chamam `LoadDataAsync` diretamente dentro da mesma guarda, atualizando lista, contador de
  ativos e histórico imediatamente.
- **Carteira (`PortfolioViewModel`):** adicionar, editar e excluir posições seguem o mesmo
  padrão e atualizam tabela e totais na hora.
- **Pacotes Windows (`1.9.2`):** novos `BolsaMonitor-win-x64-1.9.2-setup.exe`, `.msi` e `.zip`.
  A web não muda nesta versão.

---

## Verificação

- `dotnet build` (`Release`, 0 erros) e `dotnet test`: 146/146 aprovados.
- Teste na interface (`--demo`): criar alerta (`ITUB4`, 3 → 4 itens), pausar (`PAUSADO`) e
  excluir (4 → 3 itens) atualizaram a lista imediatamente sem clicar em *Atualizar*.

# Versão 1.9.1 — correção na abertura da tela de login no Windows

## Por que esta versão existe

Ao instalar o Bolsa Monitor no Windows pela primeira vez (ou sem sessão salva), o aplicativo
falhava ao abrir com o erro:

> *O valor fornecido em 'System.Windows.Baml2006.TypeConverterMarkupExtension' iniciou uma exceção.*

O defeito entrou na 1.8.2 quando o ícone da janela foi adicionado a `Views/LoginWindow.xaml`
usando caminho relativo (`Icon="Assets/app.ico"`). Como a tela de login fica dentro da pasta
`Views/`, o WPF procurava o recurso em `views/assets/app.ico` em vez da raiz `assets/app.ico`.
Quem já tinha sessão salva (ou rodava em `--demo`) abria direto a janela principal na raiz e
não encontrava o erro.

## O que muda

- **Tela de login e janela principal (`Views/LoginWindow.xaml`, `MainWindow.xaml`):** o ícone
  agora usa o URI pack absoluto `pack://application:,,,/Assets/app.ico`, garantindo o
  carregamento correto independente da pasta do XAML.
- **Pacotes Windows (`1.9.1`):** novos `BolsaMonitor-win-x64-1.9.1-setup.exe`, `.msi` e `.zip`
  publicados com a correção. A web não muda nesta versão.

---

## Verificação

- Reprodução na 1.9.0 instalada: abrir sem sessão exibia a caixa de erro `#32770`; `--demo`
  abria a janela principal.
- `dotnet test`: 146/146 aprovados.
- Executável publicado e instalado (`1.9.1.0`): abertura normal sem sessão abre a janela
  **Bolsa Monitor — Entrar** sem erro; `--demo` abre **Bolsa Monitor** normalmente.

# Versão 1.9.0 — cadastro direto, sem esperar e-mail de confirmação

## Por que esta versão existe

O cadastro criava a conta **pendente** e mandava um e-mail de confirmação. Só que esse
e-mail nunca chegava: o projeto não tem provedor de e-mail próprio e o SMTP embutido do
Supabase tem cota de **2 mensagens por hora**. Resultado: quem se cadastrava ficava com uma
conta que **não podia ser ativada**, e o login respondia "e-mail não confirmado" para
sempre.

## O que muda

### 1. Cadastro entra direto no painel (web)

Ao enviar o formulário de `/cadastro`, a conta é criada **já confirmada** pela API de
administração do Supabase e a sessão é aberta na mesma requisição — o usuário cai no
Painel sem passar por nenhuma etapa de ativação. Nenhum e-mail é enviado no cadastro.

- a tela "Confirme seu e-mail" deixou de existir;
- e-mail já cadastrado responde "Este e-mail já está cadastrado. Tente entrar.";
- quem já tinha uma conta presa na confirmação é liberado automaticamente na próxima
  tentativa de cadastro com o mesmo e-mail.

### 2. Código de confirmação por e-mail removido (web)

Saíram o gerador de link (`lib/auth/confirmation-email.ts`), o template
(`lib/email/confirmation-template.ts`) e o resolvedor de domínio
(`lib/config/site-url.ts`) — junto com a variável `NEXT_PUBLIC_SITE_URL`, que só servia
para montar esse link. O envio de **alerta de preço** por e-mail não mudou.

### 3. Desktop

O aplicativo é **o mesmo da 1.8.2**: nada muda na tela, nos dados ou no instalador. A
versão subiu para que a atualização automática leve todo mundo ao pacote mais recente e
para manter instalador e release com o mesmo número.

### 4. Instalador

Continua o mesmo da 1.8.2: `BolsaMonitor-win-x64-1.9.0-setup.exe`, em português, com a
marca do app, instalação por usuário (sem UAC) e o botão **Iniciar Bolsa Monitor** no fim.
Também são publicados o `.msi` (usado pela atualização silenciosa) e o `.zip` portátil.

---

## Verificação

- `tsc --noEmit`, `eslint .` e `next build` verdes (19 rotas).
- Cadastro real contra o Supabase: conta criada, login imediato sem nenhum e-mail e
  usuário de teste removido na mesma execução.
- Web publicada na Vercel e conferida em `https://bolsa-monitor.vercel.app`.
- `dotnet test` do desktop: 146/146.

# Versão 1.8.2 — instalador com a cara do app, em português, e a opção de abrir no fim

## Por que esta versão existe

A 1.8.1 trouxe o `.msi`, mas instalar por ele era uma experiência sem cara de produto: a
tela aparecia **em inglês**, com o desenho genérico do WiX no lugar da marca, o assistente
**fechava sem dizer que tinha dado certo** e não havia como **abrir o app ao terminar**.
Faltava também o ícone do Bolsa Monitor no executável, no atalho e em "Aplicativos
instalados" — tudo saía com o ícone padrão do Windows.

## O que muda

### 1. Instalador de verdade: `BolsaMonitor-win-x64-1.8.2-setup.exe`

O download recomendado passa a ser um único `.exe` (um *bundle* do Windows Installer):

- a janela se chama **Instalador do Bolsa Monitor**, em **português**, com a **marca do
  app** no topo e os termos de licença como link;
- termina numa **página de conclusão** com o botão **Iniciar Bolsa Monitor**, que abre o
  app na hora; **Concluir** fecha o instalador sem abrir nada;
- instala em `%LOCALAPPDATA%\Programs\Bolsa Monitor` **sem pedir senha de administrador**
  (`WixBundleElevated = 0` no log do instalador);
- aparece **uma única vez** em "Aplicativos instalados": o `.msi` que o bundle carrega entra
  invisível de propósito, para não duplicar a entrada.

O `.msi` continua publicado — é o que a atualização dentro do app aplica em silêncio.

### 2. O ícone do app em todos os lugares

O ícone é gerado a partir de um script (`desktop/installer/make-icon.ps1`) e embutido no
executável em sete tamanhos (16 a 256 px): quadrado verde com três barras. Ele aparece no
`.exe`, na **janela**, na **bandeja do sistema**, no **atalho do Menu Iniciar**, no
**instalador** e em **"Aplicativos instalados"**.

### 3. A atualização dentro do app prefere o `setup.exe`

Quando existe um `setup.exe` na release, é ele que a atualização baixa e executa em
silêncio (`/quiet /norestart`), e o app reabre em seguida. O `.msi` virou a segunda opção e
o `.zip` a terceira. Assim a versão em "Aplicativos instalados" fica sempre a real.

## O que **não** muda

- Nada na web: esta versão é só do aplicativo Windows, sem deploy e sem migração.
- Alertas, carteira, favoritos, configurações e a atualização automática de 5 minutos
  seguem iguais aos da 1.8.1.
- O `.zip` continua publicado para quem prefere não instalar.

## Verificação

`dotnet build` sem erros e `dotnet test` **146/146**. Nesta máquina, com o pacote 1.8.2:

- **Instalação pelo bundle** (`setup.exe /quiet /norestart`): saída **0**, executável
  instalado em `1.8.2.0`, MSI aplicado no log e `WixBundleElevated = 0`.
- **Uma entrada só** em "Aplicativos instalados": *Bolsa Monitor* 1.8.2, com o ícone do app
  (o `DisplayIcon` aponta para o `setup.exe` do cache do bundle, que carrega a marca).
- **Ícone** conferido nos três pontos: `.exe` do cache, executável instalado e atalho do
  Menu Iniciar (`Bolsa Monitor.lnk` → `%LOCALAPPDATA%\Programs\Bolsa Monitor`).
- **App aberto** em 1.8.2 depois de instalado, janela `Bolsa Monitor` respondendo.
- **Página de conclusão, por clique**: fluxo percorrido de verdade — termos marcados,
  *Instalar* clicado, instalação concluída e a página final em português com a marca. O
  botão **Iniciar Bolsa Monitor** abre o app (`BolsaMonitor.exe`, janela `Bolsa Monitor`,
  `1.8.2.0`); **Concluir** apenas fecha. O `LaunchTarget` do bundle resolve para
  `[LocalAppDataFolder]Programs\Bolsa Monitor\BolsaMonitor.exe` no log do Burn.
- **Rótulo sem corte**: o tema é desenhado para o inglês e o botão herdado tem 75 px, o que
  cortava "Iniciar Bolsa Monitor" para "ar Bolsa Mon". `desktop/installer/make-theme.ps1`
  alarga o controle para 130 px ao gerar o tema, e a página final foi fotografada de novo
  com o texto inteiro.

---
# Versão 1.8.1 — atualização que não deixa o app quebrado

## Por que esta versão existe

A 1.8.0 instalada **por cima** de uma versão anterior podia terminar com arquivos
faltando: o Windows Installer compara a versão de cada arquivo antes de
substituí-lo, e boa parte das DLLs do pacote (runtime .NET, SkiaSharp) tem a
mesma versão entre releases. O resultado, reproduzido aqui, foi um
`BolsaMonitor.Core.dll` **apagado** e um `BolsaMonitor.Desktop.dll` de **0 byte**:
o app abria e fechava na hora, sem mensagem.

Instalação limpa sempre funcionou — o defeito era só no caminho de atualização,
que é justamente o que esta versão estreia.

## O que muda

### 1. O instalador força a reescrita dos arquivos

O `.msi` agora traz `REINSTALLMODE=amus`: numa atualização, **todos** os arquivos
são reescritos, sem depender da comparação de versão. Instalado por cima da
1.8.0 quebrada, o pacote 1.8.1 restaurou o `BolsaMonitor.Core.dll` e o app voltou
a abrir — verificado nesta máquina, nos dois modos (com login e `--demo`).

### 2. A atualização confere o que instalou, e registra

Antes de reabrir o app, o script da atualização verifica se `BolsaMonitor.dll` e
`BolsaMonitor.Core.dll` existem e não estão vazios, e grava tudo em
`%LOCALAPPDATA%\BolsaMonitor\updates\update.log`, junto da versão instalada. Se
algo faltar, o log diz — em vez de o app simplesmente morrer.

## O que **não** muda

- Nada na web: esta versão é só do aplicativo Windows, sem deploy.
- Alertas, carteira, favoritos, configurações e a atualização automática de 5
  minutos seguem iguais aos da 1.8.0.

## Verificação

`dotnet build` sem erros e `dotnet test` **145/145**. O `.msi` 1.8.1 foi instalado
com `msiexec /i … /qn` **sobre a instalação 1.8.0 quebrada**: saída **0**,
`BolsaMonitor.Core.dll` de volta (401.920 bytes), e o app abriu com e sem
`--demo`. O pacote foi auditado: 528 arquivos, zero `.pdb`, zero arquivo de 0
byte.

---
# Versão 1.8.0 — alertas que avisam de verdade, instalador com atualização automática

## O que muda para quem usa

### 1. O alerta avisa mesmo sem e-mail

Antes, o alerta só saía por e-mail — e o servidor está sem provedor configurado, então o disparo
morria em silêncio. Agora ele chega em três canais:

- **Navegador**: em `/alertas` há um botão **Ativar notificações**. Com a permissão dada, o app avisa
  na área de notificação do sistema sempre que um alerta dispara, em qualquer página aberta. Clicar no
  aviso leva direto para a lista.
- **Windows**: o app mostra um balão na bandeja do sistema, com o ativo, o alvo e o preço no momento.
  Duplo clique no ícone traz a janela de volta.
- **E-mail**: continua igual, e volta a funcionar sozinho no dia em que houver um provedor
  configurado no servidor.

O histórico em `/alertas` passou a marcar o canal: **notificado** quando saiu por aviso do sistema,
**enviado** quando saiu por e-mail.

### 2. O alerta não repete a cada cinco minutos

Quando não havia e-mail, cada verificação de 5 minutos registrava uma falha nova — o histórico enchia
de ruído e o mesmo alerta nunca respeitava o intervalo escolhido. Agora, sem provedor de e-mail, o
disparo é considerado entregue pelo canal do sistema e o cooldown vale normalmente.

### 3. Instalador do Windows, com atualização dentro do app

Até aqui o app era um `.zip` para extrair à mão. Esta versão traz um **instalador `.msi`**:

- instala em `%LOCALAPPDATA%\Programs\Bolsa Monitor`, **sem pedir senha de administrador**;
- cria atalho no Menu Iniciar e aparece em "Aplicativos instalados", com desinstalador;
- instalar uma versão nova substitui a anterior (mesmo `UpgradeCode`), sem duas cópias convivendo.

E, em **Configurações → Versão e atualizações**, o app mostra a versão instalada e um botão
**Verificar**: se houver versão publicada mais nova, ele mostra o tamanho e as notas e oferece
**Baixar e instalar**. O download vai para `%LOCALAPPDATA%\BolsaMonitor\updates`, o app fecha, o
instalador roda em silêncio e o app reabre já atualizado. Ao abrir, o app consulta a versão mais nova
uma vez e avisa no rodapé — sem travar a abertura e sem incomodar se estiver sem internet.

O `.zip` continua publicado para quem prefere não instalar; nesse caso a atualização extrai o pacote
por cima da pasta atual.

## O que **não** muda (de propósito)

- B3 em reais, cripto na preferência; nada é somado entre moedas.
- Navegação, telas e atualização automática de 5 minutos seguem iguais.
- Nenhuma migração de banco nesta versão: `alert_events.provider` é `text` livre, então o novo valor
  `client` entra sem DDL. A web, porém, **mudou** (rota nova e a página `/alertas`), então precisa de
  deploy.

## Verificação

`dotnet build` sem erros; `dotnet test` **145/145** (23 novos: 4 do texto da notificação, 2 do
contrato `triggered` e 17 de versão/release). `tsc --noEmit`, `eslint .` e `next build` limpos, com
`/api/alerts/recent` no mapa de rotas.

- **Desktop, binário `--demo`**: criar um alerta de PETR4 acima de R$ 10 e clicar em *Verificar agora*
  mostrou `1 alerta(s) disparado(s) — notificação enviada.` e a janela do `NotifyIcon` viva no
  processo (o balão saiu).
- **Web em `next dev`**: `/api/alerts/recent` responde **401** com `{"events":[],"serverTime":…}` sem
  sessão, e `/alertas` responde **307** para `/login`.
- **Instalador**: `msiexec /i … /qn` terminou com **0**, deixou 307 arquivos em
  `%LOCALAPPDATA%\Programs\Bolsa Monitor` e o atalho no Menu Iniciar; o app instalado abriu em
  `--demo` mostrando `Versão 1.8.0 instalada` e o botão *Verificar* habilitado; `msiexec /x … /qn`
  terminou com **0** e não sobrou arquivo nem atalho.

---
# Versão 1.7.0 — menu lateral com ícones e botão para retrair

## O que muda para quem usa

### 1. Cada item do menu tem ícone

Painel, Mercado, Carteira, Alertas e Configurações ganharam ícone de contorno desenhado no próprio
app — sem fonte de ícones, sem dependência nova. A pílula do item ativo acende o ícone junto com o
rótulo.

### 2. Dá para retrair o menu, e o app lembra da sua escolha

Um botão logo abaixo da marca (a seta `‹`) recolhe a barra lateral de 236 px para 88 px: sobram os
ícones, o avatar e o botão de sair. Com o menu recolhido, o nome de cada tela aparece como dica ao
passar o mouse, e os ícones continuam navegando normalmente.

A escolha é gravada **por conta**, no mesmo `preferences.json` onde já mora a preferência de moeda,
e vale na próxima vez que você abrir o app — quem trabalha em tela estreita recolhe uma vez só.

### 3. Dica de tela no tema escuro

O balão de dica padrão do Windows é branco e aparecia como um retângulo claro no meio do app. Agora
ele usa a mesma superfície elevada dos cartões, com texto claro.

## O que **não** muda (de propósito)

- B3 em reais, cripto na preferência; nada é somado entre moedas.
- Navegação, telas e atualização automática de 5 minutos seguem iguais.
- Nenhuma migração nesta versão: só o cliente desktop mudou. O servidor não foi tocado, então o
  pacote pode ser instalado sem qualquer ordem especial em relação à web.

## Verificação

`dotnet build` da solução sem erros e `dotnet test` **122/122** (7 casos novos em
`PreferencesStoreTests` cobrindo ida e volta, por conta, arquivo antigo sem o campo e arquivo
corrompido). O `.exe` foi aberto em `--demo` e dirigido por UI Automation: menu aberto → retraído →
clique real em Mercado trocando a página → reaberto, com `preferences.json` terminando em
`"sidebarCollapsed": false`; e, com `sidebarCollapsed: true` no arquivo, o app abre já recolhido.

---

# Versão 1.6.0 — link de confirmação no domínio certo, cripto na sua moeda e dólar sempre fresco

## O que muda para quem usa

### 1. O link do e-mail de confirmação abre o site, não a sua máquina

Antes o Supabase montava o link com o *Site URL* do painel — `http://localhost:3000` em um projeto
criado para desenvolvimento. Em produção o e-mail chegava com um link que abria a própria máquina
do usuário e o cadastro nunca era confirmado.

Agora o próprio app gera o token (`generateLink`) e envia o e-mail pelo mesmo provedor dos alertas,
com o link montado a partir do **domínio do request** e apontando para `/auth/confirm`. O *Site URL*
do painel deixou de influenciar o cadastro.

### 2. O Bitcoin no Painel segue a moeda escolhida

O ativo em destaque e a lista "Mercado agora" pediam a cotação **sempre em reais**, então BTC
aparecia em R$ mesmo com a cripto configurada em dólar. Os três pontos passaram a pedir a moeda da
preferência: destaque, lista lateral e as posições da carteira (que já estavam certas).

### 3. Alerta de cripto na moeda que você digita

O preço-alvo era sempre lido como reais. Com a cripto em dólar, "BTC acima de 90.000" virava
R$ 90.000 — e o aviso nunca disparava.

Agora o alerta guarda a **moeda do alvo** (migração `0003_alert_currency.sql`) e o motor de
verificação converte a cotação para essa moeda antes de comparar. A tela mostra o campo como
"Preço-alvo (US$)" quando a cripto está em dólar, e o e-mail de alerta sai com o símbolo certo.
Ação e FII continuam sempre em reais, porque é onde o papel é negociado.

Sem câmbio disponível, o alerta em dólar é **pulado** naquela rodada — nunca comparado com um
número em reais.

### 4. A faixa do dólar no rodapé atualiza de verdade a cada 5 minutos

Dois caches de 5 minutos se somavam: a resposta de `/api/fx` (CDN) e o cache do app. A rodada
automática podia receber exatamente a cópia anterior, e o valor parecia congelado.

A resposta agora fica 1 minuto no CDN e o app guarda 1 minuto — bem abaixo da cadência de 5
minutos do rodapé. O consumo no Banco Central continua protegido pelo cache do `fetch` (4 minutos).

## O que **não** muda (de propósito)

- B3 em reais, cripto na preferência; nada é somado entre moedas.
- `avg_price` continua gravado em reais.
- Sem taxa de câmbio, nada é convertido — mostra "—" em vez de inventar número.
- O e-mail de confirmação continua saindo do mesmo remetente dos alertas.

## Migração e configuração (aplicadas em 2026-12-04)

`web/supabase/migrations/0003_alert_currency.sql` foi executada no projeto:
`price_alerts.target_currency` e `alert_events.target_currency`, default `BRL`, com as duas
constraints `check (target_currency in ('BRL','USD'))`. Alertas antigos continuam com o mesmo
significado — estavam em reais. Verificado depois com um alerta de BTC em **US$ 90.000** criado
pela API do app e relido com `target_currency: "USD"` (e removido em seguida).

Também foi corrigido o **Site URL** do Supabase, que estava em `http://localhost:3000` — a causa
do link de confirmação abrir a máquina do usuário:

- *Site URL*: `https://bolsa-monitor.vercel.app`
- *Redirect URLs*: `https://bolsa-monitor.vercel.app`, `https://bolsa-monitor.vercel.app/**`,
  `https://bolsa-monitor-*.vercel.app/**` (previews) e `http://localhost:3000/**`

## Pendência de configuração: provedor de e-mail do app

A Vercel não tem `RESEND_API_KEY` nem o trio SMTP, então `isEmailConfigured()` é `false` em
produção: o caminho de confirmação pelo próprio app fica desativado (o cadastro cai no e-mail do
Supabase, que agora aponta para o domínio certo) e o motor de alertas marca cada disparo como
`failed`. O SMTP embutido do Supabase envia no máximo **2 e-mails por hora** — serve para testar,
não para produção. Adicionar `RESEND_API_KEY` (e `RESEND_FROM` com domínio verificado) resolve os
dois casos.

## Verificação

- `npx tsc --noEmit`, `npm run lint`, `npm run build`: limpos, `/api/fx` com `revalidate = 60`.
- `dotnet test`: **119/119** (4 novos em `MoneyConverterTests`, contrato do alerta atualizado).
- Desktop compilado (1.6.0) e exercitado em `--demo`.

---

# Versão 1.5.0 — o app Windows passou a atualizar sozinho a cada 5 minutos

## O que muda para quem usa

Até a 1.4.0, Painel, Mercado, Carteira, Alertas e Configurações só reliam os dados ao abrir a
tela, ao clicar em **Atualizar** ou ao trocar a moeda. Agora as informações **se atualizam
sozinhas a cada 5 minutos**, junto com a faixa do dólar — o mesmo ritmo que a versão web já
usa (`REFRESH_INTERVAL_MINUTES`).

A barra lateral, acima do status dos alertas, mostra o estado dessa atualização:

```
Atualizado às 14:32 · a cada 5 min
```

Antes da primeira leitura o texto é "Atualiza sozinho a cada 5 min"; se um ciclo falhar, ele
diz "Sem atualização às 14:37 · motivo" — e o preço anterior continua na tela, em vez de virar
mensagem de erro.

## O que **não** muda (de propósito)

- **Nada do que você digitou se perde.** A recarga é em segundo plano: não acende indicador
  de carregamento, não desabilita campo nenhum. O range do gráfico continua o mesmo, o
  formulário da Carteira segue preenchido e o painel de edição de uma posição continua aberto
  (reancorado pelo id, com os valores atualizados).
- **A cotação anterior não é descartada** quando a fonte cai: a tela mantém o último número e
  o rodapé avisa que aquele ciclo não passou.
- **Se você estiver no meio de uma ação** (salvar, cadastrar, verificar alerta), a rodada é
  pulada e a próxima acontece no intervalo seguinte.
- **Minimizar pausa a atualização.** Restaurar a janela relê na hora — o mesmo motivo pelo
  qual o navegador estrangula o refresh de uma aba em segundo plano.

## Configuração

O intervalo vem de `appsettings.json`, sem recompilar:

```json
{ "AutoRefreshMinutes": 5 }
```

O mínimo é 1 minuto. Os textos da barra lateral e da tela Configurações leem esse mesmo
número — nada de prometer 5 minutos e entregar outro valor.

## Por dentro

| Peça | Onde | Papel |
| --- | --- | --- |
| Timer | `MainWindow.xaml.cs` | `DispatcherTimer` de `AutoRefreshMinutes`; pausa ao minimizar, relê ao restaurar |
| Rodada | `ShellViewModel.AutoRefreshAsync` | Recarrega a página aberta e o câmbio, sem ocupar a tela |
| Carga silenciosa | `PageViewModel.RefreshInBackgroundAsync` | Executa o mesmo `LoadAsync` sem `IsBusy` e sem trocar dados por erro |
| Status | `ShellViewModel` + barra lateral | "Atualizado às HH:mm · a cada N min", com aviso de falha |
| Preservação | `PortfolioViewModel.LoadAsync` | Reancora o painel de edição pelo id após a lista ser reconstruída |

A verificação de alertas continua com timer próprio (`AlertPollMinutes`, 5 por padrão), então
mudar a cadência da tela não muda a cadência dos e-mails.

# Versão 1.4.0 — o desktop alcança a web: proventos, Configurações e carteira por moeda

## 1. O que entrou

| Recurso | Onde | Regra |
| --- | --- | --- |
| Ficha de **proventos** | Mercado | Yield 12m, total pago, periodicidade inferida, média, histórico e projeção de renda |
| Tela **Configurações** | Menu lateral | Moeda das criptomoedas, câmbio do dia e as regras que nunca mudam |
| **Patrimônio e resultado separados** | Painel e Carteira | Quatro cartões: B3, cripto, resultado B3 e resultado cripto — nunca somando reais com dólares |
| **Alertas ativos** | Painel | Ativo, condição, alvo e último preço verificado |
| **Editar posição** | Carteira | Quantidade e preço médio sem apagar e recadastrar |
| **Subtítulo dinâmico** | Painel | Ativos, sem cotação, alertas ativos e a moeda da cripto |

## 2. Proventos sem depender de chave

O desktop hospedado não fala com provedores — quem fala é o servidor. A ficha estreia com
uma rota nova:

```
GET /api/app/dividends?ticker=PETR4&price=38.42    (Authorization: Bearer <token>)
```

`price` é opcional: sem ele o yield vem nulo em vez de inventado. Yield, total pago e
projeção são sempre em reais. Falha de rede, ativo sem proventos ou rota fora não derrubam
a cotação — `IDividendService` é separado de `IMarketService` para isso.

No modo direto a ficha vem do Yahoo (`chart?events=div`); no `--demo`, de um catálogo fixo.
A matemática é uma porta fiel de `web/lib/market/fundamentals.ts` (`DividendCalculator`).

## 3. Configurações gravadas por conta

A escolha Real/Dólar virou preferência do app, em
`%APPDATA%\BolsaMonitor\preferences.json`, por e-mail — o equivalente ao cookie
`bm-display-currency` do site. Trocar a moeda recarrega a página atual; a B3 fica em reais.

## 4. Carteira por grupo

`PortfolioCalculator` devolve grupos separados (`Stocks` em BRL, `Crypto` na moeda
escolhida) e `marketValueBrl` só para a barra de alocação. Custos e resultados só se somam
quando os dois grupos estão na mesma moeda.

## 5. Como foi verificado

- `dotnet test` — **115/115** (13 novos: proventos, cadência, yield sem preço e a
  preferência por conta, incluindo arquivo corrompido).
- `npx tsc --noEmit`, `eslint .` e `next build` limpos, com `/api/app/dividends` no mapa.
- Executável em `--demo`, tela por tela, por UI Automation: Painel com os quatro cartões e
  a lista de alertas; Mercado com a ficha de proventos (yield 19,26%, R$ 7,40 pagos,
  trimestral, média R$ 1,85); Carteira com os quatro cartões, barra de alocação e painel de
  edição; Configurações com os cartões de moeda e o câmbio.

## 6. Ordem de publicação (importante)

**Suba a web primeiro**: o app 1.4.0 chama `/api/app/dividends`. Contra um servidor 1.3.3
a ficha fica vazia — o app não quebra, mas o recurso não existe.

## 7. Banco de dados

Nenhuma migração. Proventos vêm do provedor na hora e a preferência de moeda é arquivo
local; o Supabase segue com `0001_init.sql` e `0002_favorites.sql`.

---

# Versão 1.3.3 — o executável não carrega mais nenhuma chave do Supabase

## 1. O que mudou

Até a 1.3.2 o pacote ainda levava `SupabaseUrl` e a chave **anon**: o app falava direto
com o banco para entrar e para ler/gravar carteira, favoritos e alertas. A chave era
publishable (a mesma do navegador, limitada por RLS), mas continuava sendo uma chave
dentro de um arquivo que qualquer pessoa instala e abre.

Agora **não há chave nenhuma no pacote** — nem a do Supabase. O executável conhece apenas
`ApiBaseUrl`.

| Operação | Antes | Agora |
| --- | --- | --- |
| Login | app → GoTrue com a chave anon | app → `POST /api/app/auth/sign-in` → GoTrue |
| Renovar sessão | SDK do Supabase | app → `POST /api/app/auth/refresh` |
| Sair | SDK do Supabase | app → `POST /api/app/auth/sign-out` |
| Carteira | app → PostgREST | app → `/api/app/portfolio` |
| Favoritos | app → PostgREST | app → `/api/app/favorites` |
| Alertas | app → PostgREST | app → `/api/app/alerts` |

O servidor é quem tem a URL e a chave, e continua **sem service role** nessas rotas: ele
chama o PostgREST com o **token do próprio usuário**, então a RLS decide o que cada conta
enxerga. O que o app guarda em disco são só os tokens da sessão do usuário, cifrados com
DPAPI.

A senha passa pelo servidor (por TLS), como já acontecia no site. Ela nunca é gravada.

## 2. Rotas novas em `/api/app/*`

```
POST   /api/app/auth/sign-in      { email, password }  → tokens + usuário
POST   /api/app/auth/refresh      { refreshToken }     → tokens + usuário
POST   /api/app/auth/sign-out
GET    /api/app/portfolio                              → { positions }
POST   /api/app/portfolio                              → { position }
PATCH  /api/app/portfolio/:id     { quantity, avgPrice }
DELETE /api/app/portfolio/:id
GET    /api/app/favorites                              → { favorites }
POST   /api/app/favorites/toggle  { ticker, assetType, cryptoId } → { favorited }
GET    /api/app/alerts[?active=1]                      → { alerts }
POST   /api/app/alerts                                 → { alert }
PATCH  /api/app/alerts/:id        { isActive }
DELETE /api/app/alerts/:id
GET    /api/app/alerts/events?limit=20                 → { events }
```

Validação de entrada espelha as constraints do banco (ticker em caixa alta 1..20,
quantidade > 0, preço médio ≥ 0, cripto sempre com `cryptoId`, cooldown 5..10080). O teto
de 12 favoritos passou a ser conferido no servidor, imediatamente antes do insert.

## 3. Ordem de publicação (importante)

O app depende dessas rotas: **suba a web primeiro** e só então distribua o `.exe`.
Um app 1.3.3 contra um servidor 1.3.2 não consegue entrar — conferido hoje: a produção
responde `HTTP 404` em `POST /api/app/auth/sign-in`, e o app mostra
`O servidor do Bolsa Monitor respondeu HTTP 404.` na tela de login.

## 4. Pacote 21% menor

Os dois PDBs nativos do SkiaSharp (`libSkiaSharp.pdb`, 80 MB, e `libHarfBuzzSharp.pdb`,
20 MB) saíram do publish por um target `RemovePublishSymbols` no csproj. Eles não servem
para depurar o executável distribuído. A pasta extraída caiu de 291 MB para **192 MB** e o
`.zip` de 104 MB para **79 MB**.

## 5. Como foi verificado

- `dotnet test` — **102/102** (14 novos: contrato de sessão e das linhas de carteira,
  favoritos e alertas).
- `npx tsc --noEmit`, `eslint .` e `next build` limpos, com as 12 rotas novas no mapa.
- Rotas exercitadas contra o Supabase real: login com senha errada devolve
  `{"error":"E-mail ou senha incorretos."}` (o servidor chegou ao GoTrue e traduziu),
  corpo inválido devolve 400, refresh falso e todas as rotas de dados sem token devolvem 401.
- Executável publicado, apontado para o servidor local, com conta temporária criada no mesmo
  Supabase da web (removida no fim). Seis verificações na tela, por UI Automation:
  1. perfil limpo abre em `Bolsa Monitor — Entrar`;
  2. **Entrar** leva à shell, o processo continua vivo e a sessão é gravada em disco;
  3. fechar o app e reabrir entra **direto na shell** (sessão renovada pelo servidor) — o
     "abro de novo e já estou logado" do relato;
  4. **Sair** nessa shell restaurada volta para o login com o processo vivo e apaga a sessão
     do disco — antes era aqui que o app fechava;
  5. reabrir sem sessão pede login de novo;
  6. fechar o login encerra o app, como deve.
- Pacote medido: **528 arquivos, 79 MB**, nenhum `.pdb`.
- Auditoria do diretório de build: nenhuma ocorrência da URL ou da chave do projeto — só
  nomes de propriedade (`SupabaseUrl`) e o próprio SDK.

## 6. Modo direto (código-fonte) não mudou

Quem compila o código e aponta `ApiBaseUrl` para vazio continua falando direto com Brapi,
CoinGecko, Yahoo, BCB e com o Supabase usando o `appsettings.json` local — esse arquivo
segue fora do controle de versão e fora do publish.

---

# Versão 1.3.2 — o app baixado abre, loga e mostra os dados

## 1. A correção que faltava para a release funcionar

A 1.3.0 deixou o desktop em **modo hospedado**, mas o app **fechava logo depois do login**:

```
Não foi possível iniciar o Bolsa Monitor.
Unable to resolve service for type 'BolsaMonitor.Core.Alerts.AlertMonitor'
while attempting to activate 'BolsaMonitor.Desktop.ViewModels.AlertsViewModel'.
```

A causa era uma dependência concreta onde deveria haver uma interface. `AlertsViewModel` pedia
`AlertMonitor` (o monitor local, que cota e envia e-mail dentro do processo). No modo hospedado
quem faz isso é o servidor, então o container registra `IAlertRunner` → `ApiAlertRunner` e **não**
registra `AlertMonitor`. A shell injeta `AlertsViewModel` na abertura, então o erro aparecia
assim que a sessão era restaurada — antes de qualquer tela.

`AlertsViewModel` agora recebe `IAlertRunner`, igual à `ShellViewModel`. Os três modos
(hospedado, direto e `--demo`) registram essa interface, então o mesmo código serve para todos.

Isso passou despercebido porque a 1.3.0 só tinha sido verificada nas rotas HTTP (com um token
real), não **pelo executável**. Esta versão foi verificada pelo app publicado: conta criada no
mesmo Supabase da web, login de verdade e painel na tela (ver item 4).

## 2. Instruções dentro do pacote

`desktop/LEIA-ME.txt` agora é versionado e copiado para a saída do build, então o `.zip` sai com
ele. Diz o essencial: extraia, execute `BolsaMonitor.exe`, entre com a **mesma conta do site**
(`https://bolsa-monitor.vercel.app`), o que o app guarda no computador e o que fazer nos erros
comuns (`E-mail ou senha incorretos`, `Confirme seu e-mail`, sessão expirada).

## 3. Nenhum segredo no pacote

O `.zip` leva apenas `ApiBaseUrl`, a URL do Supabase e a chave **publishable** (a mesma que vai
no navegador, limitada por RLS). Varredura dos 532 arquivos do pacote contra os valores reais de
`SUPABASE_SERVICE_ROLE_KEY`, `CRON_SECRET` e `VERCEL_OIDC_TOKEN`: **nenhuma ocorrência**. Também
não há `BrapiToken`, `CoinGeckoApiKey`, `ResendApiKey` nem SMTP nos defaults, e o
`appsettings.json` local (o arquivo de quem desenvolve) não entra no publish.

## 4. Como foi verificado

- `dotnet test desktop/src/BolsaMonitor.Core.Tests` — **88/88**.
- Conta real criada no Supabase da web e login pelo `POST /auth/v1/token?grant_type=password`
  usando exatamente a chave que vai no pacote: token válido.
- Com esse token: `POST /api/app/quotes` (8 chaves), `GET /api/app/macro`, `/news`, `/search`
  (14 resultados) e `POST /api/app/alerts/check` — todos OK.
- Executável publicado, sem nenhuma sessão gravada (máquina limpa): abre a tela de login já com
  a faixa do dólar (`US$ 1 = R$ 5,54 · -3,51% · Banco Central`) e **sem** aviso de configuração.
- Executável publicado, com a sessão da conta de teste: entra direto no **Painel**, com dólar,
  euro, ouro, Ibovespa, patrimônio, resultado, carteira e o gráfico do PETR4 vindos do servidor.

## 5. Download e uso

1. Baixe `BolsaMonitor-win-x64-1.3.2.zip` (104 MB) na seção de assets abaixo.
2. Extraia em uma pasta e execute `BolsaMonitor.exe` (self-contained: não precisa instalar o .NET).
3. Entre com a conta do site. Não é preciso criar arquivo de configuração.

Carteira, favoritos e alertas continuam sendo os mesmos da versão web — é a mesma conta, no
mesmo banco.

---

# Versão 1.3.0 — o app desktop roda sem nenhum segredo embutido

## 1. Release do desktop em **modo hospedado**

Até aqui o executável precisava das chaves de quem o rodava: Brapi, CoinGecko e — o pior —
credencial de e-mail (Resend ou SMTP) para os alertas funcionarem. Isso impedia distribuir o
app sem entregar segredo junto.

Agora o padrão da release é o **modo hospedado**: o desktop consome `/api/app/*` do servidor
do Bolsa Monitor, autenticado com o **token do próprio usuário**. As credenciais continuam
só no servidor.

| O que | Antes | Agora |
| --- | --- | --- |
| Cotações, histórico, busca | app consultava Brapi/CoinGecko | servidor consulta e devolve JSON |
| Indicadores, juros e notícias | app consultava Yahoo/BCB/RSS | servidor consulta e devolve JSON |
| Envio de e-mail dos alertas | app precisava de chave Resend/SMTP | app pede ao servidor (`POST /api/app/alerts/check`) |
| Configuração necessária | `appsettings.json` preenchido | **nenhuma** — `appsettings.defaults.json` já vem no pacote |

O que o app ainda guarda é só `SupabaseUrl` + a chave **anon**, que é pública por design: é a
mesma que vai no navegador e o acesso real é limitado por RLS. Carteira, favoritos e alertas
continuam indo direto ao Supabase com o token do usuário — são dados dele.

Quem quiser apontar para outro servidor (ou voltar a consultar os provedores com chaves
próprias) só precisa de um `appsettings.json` ao lado do executável: ele sobrepõe os
defaults chave por chave. `ApiBaseUrl` vazio desliga o modo hospedado.

## 2. Dólar visível em todas as telas

Uma faixa com o **dólar comercial** aparece no rodapé de todas as telas do desktop —
inclusive no **login**, antes de existir sessão. Mostra a taxa, a variação do dia, a fonte
(BCB, AwesomeAPI, Yahoo) e a hora da leitura.

- Alimentada por `GET /api/fx`, que é público justamente por isso;
- atualiza junto com a verificação de alertas, a cada 5 minutos;
- se a fonte cair, mantém o último número em vez de sumir — o rodapé não é lugar de erro.

## 3. Testes de contrato com o servidor

O desktop hospedado não vê o código da web: se um campo do JSON mudar de nome, o app
quebraria em produção **sem build vermelho**. `ApiJsonTests` (18 casos) fixa o payload de
`/api/app/*`: cotações, histórico, busca, macro, notícias, câmbio, resumo de alertas e o
corpo do `POST /api/app/quotes`.

Também cobre as regras de descarte que já valiam no resto do app — entrada sem preço ou sem
ticker é ignorada, número em string é aceito, ponto de histórico sem preço não vira zero.

## 4. Ordem de publicação (importante)

O desktop hospedado depende do servidor, então **a web sobe primeiro**:

1. deploy da web (`/api/app/*` e `/api/fx`);
2. só então distribuir o executável.

Publicar o app antes das rotas deixaria a faixa em "aguardando cotação" e as telas sem
dados — o app não quebra, mas não serve para nada. Já está no ar: verificado com um usuário
real em `/api/app/quotes`, `history`, `search`, `macro`, `news` e `alerts/check`.

## 5. Como verificar

```powershell
dotnet build desktop/BolsaMonitor.slnx
dotnet test  desktop/src/BolsaMonitor.Core.Tests   # 88/88
dotnet run --project desktop/src/BolsaMonitor.Desktop -- --demo
```

Abrir o app sem `appsettings.json` mostra o login com a faixa do dólar no rodapé
(`US$ 1 = R$ 5,54 · -3,51% · Banco Central`) e, depois de entrar, dados reais vindos de
`bolsa-monitor.vercel.app`.

## 6. Banco de dados

Nenhuma migração nesta versão. O Supabase segue com `0001_init.sql` e `0002_favorites.sql`.

---

# Versão 1.2.2 — trocar Real/Dólar em cripto não estoura mais a fonte

## 1. O erro HTTP 429 ao alternar a moeda

A moeda escolhida viajava dentro da URL da CoinGecko (`vs_currency=brl` / `vs_currency=usd`).
Cada clique em **R$ ↔ US$** criava uma chave de cache nova e disparava cotação **e** histórico
na API pública, que limita por IP — resultado: `Falha ao consultar a fonte de dados (HTTP 429)`
justamente na troca de moeda.

Agora a fonte é consultada **sempre na mesma moeda (BRL)** e o dólar é derivado do câmbio do
dia (BCB, com Yahoo como reserva). Alternar a moeda deixa de gerar requisição nova: acerta o
cache do servidor.

- Preço, variação e histórico passam pelo **mesmo fator de conversão** — antes eram duas
  conversões independentes da fonte, que podiam divergir.
- Se o câmbio não estiver disponível, a fonte é consultada direto na moeda final. Nunca se
  inventa uma taxa.
- Bônus: `POST /api/quotes` com `currency: 'USD'` e preferência em real deixava de converter
  (câmbio nulo); agora o valor já vem correto do provider.

## 2. Resiliência quando a fonte limita

- Falhas **429/503** são repetidas uma vez, respeitando `Retry-After` (com teto para não
  travar a tela).
- Se o limite persistir, a CoinGecko serve a **última resposta boa** (até 15 min) em vez de
  trocar a cotação por uma caixa de erro. O horário real de atualização continua no rodapé
  do ativo, então o dado não se disfarça de novo.
- A mensagem de 429 agora diz o que fazer: "A fonte de dados limitou as consultas agora
  (HTTP 429). Aguarde alguns segundos e tente novamente."

## 3. Desktop com o mesmo tratamento

O app Windows tinha o mesmo defeito e recebeu a mesma correção:

- `UsdBrlRateProvider` (novo): dólar comercial do **BCB (SGS 10813)**, com fallback na
  AwesomeAPI e cache de 30 min.
- `CoinGeckoClient`: consulta sempre em BRL e converte preço, variação e todos os pontos do
  histórico pelo câmbio; só cai para `vs_currency=usd` quando não há câmbio.
- `JsonHttpClient`: repetição em 429/503 e mensagens específicas.

## 4. Banco de dados

Nenhuma migração nesta versão — só código. O Supabase continua com `0001_init.sql` e
`0002_favorites.sql` já aplicados.

## 5. Verificação

- API real: BRL 343.368 → exibido 343.368 em reais; USD 59.778,55 → exibido igual em dólar
  (rácio 5,745 = câmbio), sem conversão dupla, gráfico na mesma moeda.
- Rajada de 6 criptos em dólar sem cache: nenhuma falha.
- Web: `tsc --noEmit`, `eslint .` e `next build` limpos.
- Desktop: build ok e **70/70 testes** passando.

---

# Versão 1.2.1 — a moeda vale só para cripto; B3 fica em reais

## 1. Real ou dólar agora é uma escolha **das criptomoedas**

A preferência de moeda deixou de ser global. **Ações e FIIs aparecem sempre em reais**, em
qualquer configuração: preço, valor de mercado, resultado e patrimônio. A B3 negocia em
reais, o custo é digitado em reais e converter por cima seria exibir um número que não
existe. A escolha em **Configurações** afeta apenas as criptomoedas.

| Onde | Comportamento |
| --- | --- |
| Mercado | Cripto alterna Real/Dólar; ação e FII mostram `real (BRL)` e o toggle não aparece |
| Favoritos | Cada card na moeda do próprio ativo: ação em `R$`, cripto na moeda escolhida |
| Carteira e Painel | Dois cards independentes — **Patrimônio B3** (R$) e **Cripto** (US$/R$) |

## 2. Carteira e painel: dois patrimônios, sem soma enganosa

`summarizePositions` devolve grupos separados (`stocks` em BRL, `crypto` na moeda escolhida)
em vez de um total único. Somar dólar com real num só número daria um valor sem significado.
Quando a comparação faz sentido — barra de alocação e ranking de posições — os dois grupos
são convertidos para reais (`marketValueBrl`) pela PTAX do dia.

## 3. Uma fonte fora do ar não apaga a outra

`getQuoteMapPartial` (`web/lib/market/index.ts`) busca B3 e cripto em chamadas separadas.
Antes, um erro da CoinGecko (rate limit) derrubava junto os preços da bolsa e a carteira
inteira aparecia sem cotação. Agora cada grupo entra no mapa com o que respondeu.

## 4. Textos de Configurações refeitos

A tela explica o que muda e o que nunca muda: cripto seguindo a preferência, B3 sempre em
reais, preço médio gravado em reais, proventos em reais e a barra de alocação como única
comparação entre os dois grupos. A taxa USD/BRL aparece com fonte e data de referência.

## 5. API

`POST /api/quotes` mantém `currency` no corpo, mas ele vale **só para cripto**: ações e FIIs
voltam sempre em reais, e o campo `currency` da resposta repete a preferência usada.

---

# Versão 1.2.0 — moeda preferida, atualização a cada 5 min e proventos

## 1. Moeda preferida em Configurações

Nova tela **Configurações** (`/configuracoes`, item no menu lateral) com a escolha
**Real (R$)** ou **Dólar (US$)** para criptomoedas. A preferência fica em cookie
(`bm-display-currency`, 1 ano) e vale para o app inteiro:

- **Mercado**: cripto abre na moeda escolhida; o toggle `Real | Dólar` do ativo grava a
  mesma preferência, então a escolha feita na cotação vira padrão do app.
- **Painel e Carteira**: patrimônio, custo e resultado da cripto aparecem na moeda
  escolhida. *(Na 1.2.1 a regra mudou: a preferência passou a valer só para cripto e a B3
  ficou definitivamente em reais.)*
- **Sem câmbio, sem conversão**: se BCB e Yahoo falharem, o valor continua na moeda
  original em vez de exibir um número inventado. A taxa usada fica visível em
  Configurações (valor, fonte e data).
- **Preço médio** segue gravado em reais; a conversão acontece na leitura, então trocar de
  moeda nunca altera o que foi cadastrado.

## 2. Atualização automática a cada 5 minutos

Painel, Mercado e Carteira recarregam as cotações sozinhos a cada **5 minutos** via
`router.refresh()` (revalida os Server Components sem recarregar a página nem perder o
range do gráfico). Há um botão **Atualizar** manual com o horário da última atualização,
e o timer reinicia quando a aba volta ao foco.

## 3. Proventos na área de mercado

Ativos da B3 agora têm a ficha **Proventos**, com dados em reais:

- **Dividend yield 12m** sobre o preço atual
- **Total pago nos últimos 12 meses** por cota
- **Periodicidade** inferida do histórico: mensal, trimestral, semestral, anual ou irregular
- **Média por pagamento** e número de pagamentos no ano
- **Últimos proventos** (data e valor) e estimativa do próximo
- **Projeção de renda** quando você já tem o ativo na carteira (valor por ano e por mês)

Fonte: histórico de dividendos do Yahoo Finance (`events=div`), sem necessidade de chave.

## 4. API

`POST /api/quotes` aceita `currency: 'BRL' | 'USD'` no corpo; sem ele usa a preferência
salva. A resposta devolve todas as cotações na mesma moeda, mais o campo `currency`.
`GET /api/quotes` informa a moeda ativa da sessão (diagnóstico).

---

Aplicativo desktop do Bolsa Monitor para Windows 10/11 de 64 bits.

**Download:** `BolsaMonitor-win-x64-1.1.0.zip` (104 MB) — extraia a pasta e execute `BolsaMonitor.exe`.

## Correção — favoritar mantém a moeda selecionada

- **Cripto favoritada continua em dólar**: com o seletor `Real | Dólar` em dólar, os cards de favoritos mostram o preço em `US$` em vez de cair para o real. A cotação da B3 segue em reais, como sempre.
- **A escolha da moeda sobrevive à navegação**: abrir uma ação, buscar outro ativo ou clicar em um favorito não devolve a tela para o real — a preferência volta quando você abre uma cripto de novo.
- Web e desktop se comportam igual. O pacote `.zip` desta release foi regerado com a correção.

## Novidades da versão 1.1.0 — Favoritos

- **Favoritos em cards no Mercado**: os ativos marcados com a estrela aparecem em uma faixa de cards no topo da tela Mercado, com preço e variação do dia. Clicar no card abre a cotação completa.
- **Estrela no ativo aberto**: ao lado do ticker da cotação há uma estrela para favoritar/desfavoritar o ativo em um clique.
- **Até 12 favoritos** por usuário. No limite, a estrela bloqueia novos favoritos, mas remover continua liberado.
- **Favoritar não é comprar**: a lista é independente da carteira — não guarda quantidade nem preço médio.
- **Sincronizado entre web e desktop**: as duas aplicações leem e gravam a mesma tabela `public.favorites` no Supabase.
- Sem a migração aplicada, a tela continua funcionando e mostra um aviso no lugar da seção de favoritos.

## O que tem nesta versão

- **Painel**: resumo da carteira e variações do dia
- **Mercado**: cotações da B3 (Brapi) e criptomoedas (CoinGecko), com gráfico de histórico e cards de favoritos
- **Cripto em real ou dólar**: seletor `Real | Dólar` na tela Mercado, disponível apenas para criptomoedas — alterna cotação, variação e eixo do gráfico. Ações da B3 continuam em reais.
- **Carteira**: posições, preço médio e resultado
- **Alertas**: preço-alvo com envio de e-mail

## Como usar

1. Extraia o `.zip` em uma pasta (não execute de dentro do arquivo compactado).
2. Abra `BolsaMonitor.exe`. O pacote é **self-contained**: não é preciso instalar o .NET.
3. Sem configuração, o app abre em **modo demonstração** (dados de exemplo). Para usar sua conta, copie `appsettings.example.json` para `appsettings.json` e preencha Supabase e, opcionalmente, o token da Brapi.

## Versão web

Mesma base, publicada em https://bolsa-monitor.vercel.app

### Favoritos na web

A tela `/mercado` ganhou a mesma faixa de favoritos em cards, com a estrela no ativo
aberto. A ação é um *server action* (`web/app/actions/favorites.ts`): alterna entre
inserir e remover, resolve o `crypto_id` na CoinGecko antes de gravar e revalida a
página. O estado vive na tabela `public.favorites`.

**Passo único de banco:** rode `web/supabase/migrations/0002_favorites.sql` no SQL
Editor do Supabase (depois do `0001_init.sql`). É idempotente. Até isso ser feito, a
página mostra um aviso no lugar da seção e a estrela não grava — nada mais quebra.

### Moeda nos favoritos na web

A faixa de favoritos é buscada com a mesma moeda escolhida na página
(`web/app/(app)/mercado/page.tsx` → `getQuoteMap(..., { currency })`), e os links dos
cards e da busca levam `?currency=USD` adiante (`web/lib/market/types.ts` →
`assetHref`). Assim favoritar, abrir um favorito ou buscar outro ativo não troca a
moeda de exibição.

### Correções da versão anterior (1.0.x)

- **B3 sem token (erro HTTP 401 no mercado)**: a Brapi passou a exigir token em
  `/quote/{ticker}`; sem `BRAPI_TOKEN` a tela de mercado mostrava
  "Falha ao consultar a fonte de dados (HTTP 401)". Agora a camada
  `web/lib/market/stocks.ts` usa Yahoo Finance quando não há token (e como
  fallback quando a Brapi falha), então cotação, gráfico de histórico e busca
  continuam funcionando sem nenhuma credencial. Com `BRAPI_TOKEN` definido, a
  Brapi segue como fonte principal.
- **Link de confirmação de e-mail apontando para localhost**: o domínio do
  `emailRedirectTo` agora é resolvido a partir do próprio request
  (`web/lib/config/site-url.ts`) em vez de uma variável embutida no build. Se o
  Supabase ainda cair na home com `?code=`, `web/proxy.ts` reencaminha para a
  rota que troca o token por sessão.

Código-fonte completo (desktop + web) neste repositório.

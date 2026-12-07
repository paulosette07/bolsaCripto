<#
    Gera `thm.pt-br.xml` — o tema do instalador (Burn) com os textos em português.

    Por que assim: o WixStdBA carrega o tema (`thm.xml`) e os textos (`thm.wxl`)
    de dentro da extensão do WiX, e o `thm.wxl` publicado só existe em inglês.
    Passar outro `.wxl` no build não adianta — o bootstrapper ignora e cai nos
    textos compilados nele. O que o bundle aceita é `ThemeFile`, então o caminho
    é entregar o XML do tema com cada `#(loc.Chave)` já resolvido.

    Entradas (em `theme/`): `HyperlinkTheme.xml` e `HyperlinkTheme.wxl` copiados
    da extensão `WixToolset.BootstrapperApplications.wixext` 5.0.2 (licença
    MS-RL). Ficam versionados porque a extensão não expõe esses arquivos de
    forma estável entre versões nem entre máquinas.

    Os textos vêm de `thm.pt-br.wxl`; chave que não traduzimos cai no inglês
    original, para nunca aparecer `#(loc.…)` cru na tela.
#>
param(
    [string]$ThemeSource = (Join-Path $PSScriptRoot 'theme\HyperlinkTheme.xml'),
    [string]$EnglishWxl = (Join-Path $PSScriptRoot 'theme\HyperlinkTheme.wxl'),
    [string]$PortugueseWxl = (Join-Path $PSScriptRoot 'thm.pt-br.wxl'),
    [string]$OutputPath = (Join-Path $PSScriptRoot 'thm.pt-br.xml')
)

$ErrorActionPreference = 'Stop'

# O tema é desenhado para o inglês; em português alguns rótulos ficam maiores
# que o controle e aparecem cortados. Cada item aqui corrige um caso concreto:
#
# - `LaunchButton` (página final, "Iniciar Bolsa Monitor"): `Width="75"` cabe
#   "Launch", não "Iniciar Bolsa Monitor" (~118 px). Alarga para 130 e afasta
#   da borda para não encostar em "Concluir" (X negativo = distância da direita
#   até a borda direita do controle).
$layoutPatches = @(
    @{
        Description = 'LaunchButton: rótulo pt-BR completo'
        Pattern = '<Button Name="LaunchButton" X="-91" Y="-11" Width="75"'
        Replacement = '<Button Name="LaunchButton" X="-146" Y="-11" Width="130"'
    }
)

function Read-Strings {
    param([string]$Path)

    $document = New-Object System.Xml.XmlDocument
    $document.Load($Path)
    $map = @{}

    foreach ($node in $document.SelectNodes('//*[local-name()="String"]')) {
        $map[$node.GetAttribute('Id')] = $node.GetAttribute('Value')
    }

    return $map
}

function ConvertTo-MarkupText {
    param([string]$Text)

    # Os caracteres são montados por código porque qualquer entidade escrita
    # literalmente aqui seria decodificada ao salvar o script, e a função
    # viraria identidade — o tema sairia com `&` cru e XML inválido.
    $amp = [string][char]38
    $lt = [string][char]60
    $gt = [string][char]62
    $quot = [string][char]34

    return $Text.
        Replace($amp, $amp + 'amp;').
        Replace($lt, $amp + 'lt;').
        Replace($gt, $amp + 'gt;').
        Replace($quot, $amp + 'quot;')
}

if (-not (Test-Path $ThemeSource)) {
    throw "tema base não encontrado em $ThemeSource"
}

if (-not (Test-Path $EnglishWxl)) {
    throw "textos em inglês não encontrados em $EnglishWxl"
}

$english = Read-Strings -Path $EnglishWxl
$portuguese = Read-Strings -Path $PortugueseWxl

$theme = [IO.File]::ReadAllText($ThemeSource, [Text.Encoding]::UTF8)
$missing = New-Object System.Collections.Generic.List[string]
$translated = 0
$pattern = '#\(loc\.([A-Za-z0-9_]+)\)'

$result = [regex]::Replace($theme, $pattern, {
    param($match)

    $key = $match.Groups[1].Value

    if ($portuguese.ContainsKey($key)) {
        $script:translated++
        return ConvertTo-MarkupText $portuguese[$key]
    }

    if ($english.ContainsKey($key)) {
        return ConvertTo-MarkupText $english[$key]
    }

    $script:missing.Add($key) | Out-Null
    return $match.Value
})

foreach ($patch in $layoutPatches) {
    if (-not $result.Contains($patch.Pattern)) {
        throw ('ajuste de layout não aplicado (' + $patch.Description + '): padrão não encontrado')
    }

    $result = $result.Replace($patch.Pattern, $patch.Replacement)
    Write-Output ('ajuste: ' + $patch.Description)
}

[IO.File]::WriteAllText($OutputPath, $result, (New-Object Text.UTF8Encoding $false))

# Validação: precisa ser XML bem formado e não pode sobrar `#(loc.`.
$check = New-Object System.Xml.XmlDocument
$check.Load($OutputPath)

$leftover = [regex]::Matches($result, $pattern).Count

Write-Output ('tema: ' + $OutputPath)
Write-Output ('traduzidas: ' + $translated)
Write-Output ('restantes: ' + $leftover)
Write-Output ('sem-texto: ' + $(if ($missing.Count -eq 0) { 'nenhuma' } else { $missing -join ',' }))

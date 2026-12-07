param(
    [Parameter(Mandatory = $true)][string]$Version,
    [switch]$SkipPublish
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

Add-Type -AssemblyName System.IO.Compression.FileSystem

$installerDir = $PSScriptRoot
$desktopDir = Split-Path -Parent $installerDir
$distRoot = Join-Path $desktopDir 'dist'
$distDir = Join-Path $distRoot "BolsaMonitor-win-x64-$Version"
$msi = Join-Path $distRoot "BolsaMonitor-win-x64-$Version.msi"
$setup = Join-Path $distRoot "BolsaMonitor-win-x64-$Version-setup.exe"
$zip = Join-Path $distRoot "BolsaMonitor-win-x64-$Version.zip"
$icon = Join-Path $desktopDir 'src\BolsaMonitor.Desktop\Assets\app.ico'
$logo = Join-Path $installerDir 'assets\logo.png'
$theme = Join-Path $installerDir 'thm.pt-br.xml'

if (-not $SkipPublish) {
    if (Test-Path $distDir) {
        Remove-Item $distDir -Recurse -Force
    }

    Push-Location $desktopDir
    try {
        dotnet publish 'src\BolsaMonitor.Desktop\BolsaMonitor.Desktop.csproj' `
            -c Release -r win-x64 --self-contained true -o $distDir --nologo -v q
        $publishExit = $LASTEXITCODE
    }
    finally {
        Pop-Location
    }

    if ($publishExit -ne 0) {
        throw "dotnet publish falhou (exit $publishExit)"
    }
}

$exe = Join-Path $distDir 'BolsaMonitor.exe'

if (-not (Test-Path $exe)) {
    throw "executável não encontrado em $exe"
}

$fileVersion = (Get-Item $exe).VersionInfo.FileVersion
Write-Output "exe-file-version: $fileVersion"

if ($fileVersion -notlike "$Version*") {
    throw "versão do executável ($fileVersion) não bate com $Version"
}

# ---- WiX ----
$wix = (Get-Command wix -ErrorAction SilentlyContinue | Select-Object -First 1).Source

if (-not $wix) {
    $candidate = Join-Path $env:USERPROFILE '.dotnet\tools\wix.exe'

    if (-not (Test-Path $candidate)) {
        throw 'WiX não encontrado. Instale com: dotnet tool install --global wix'
    }

    $wix = $candidate
}

if (-not (Test-Path $icon)) {
    throw "ícone não encontrado em $icon (rode desktop\installer\make-icon.ps1)"
}

if (-not (Test-Path $logo)) {
    throw "logo do instalador não encontrado em $logo (rode desktop\installer\make-icon.ps1)"
}

if (-not (Test-Path $theme)) {
    throw "tema do instalador não encontrado em $theme (rode desktop\installer\make-theme.ps1)"
}

# As extensões precisam estar instaladas uma vez por máquina; `extension add`
# é idempotente. A versão é fixada de propósito: sem ela o `dotnet tool` local é
# 5.x e o NuGet entrega a extensão 7.x, que o WiX 5 recusa com WIX6101.
& $wix extension add -g WixToolset.Util.wixext/5.0.2 2>&1 | Out-Null
& $wix extension add -g WixToolset.BootstrapperApplications.wixext/5.0.2 2>&1 | Out-Null

foreach ($artifact in @($msi, $setup)) {
    if (Test-Path $artifact) {
        Remove-Item $artifact -Force
    }
}

& $wix build (Join-Path $installerDir 'BolsaMonitor.wxs') -arch x64 -d "Version=$Version" -d "PublishDir=$distDir" -d "IconPath=$icon" -o $msi 2>&1 | ForEach-Object { Write-Output $_ }
$wixExit = $LASTEXITCODE

if ($wixExit -ne 0 -or -not (Test-Path $msi)) {
    throw "wix build do MSI falhou (exit $wixExit)"
}

# ---- Bundle (o instalador que o usuário abre) ----
# `ThemeFile`: o WixStdBA só publica o texto da interface em inglês, então o
# bundle usa um `thm.xml` próprio com os textos em português já embutidos
# (`make-theme.ps1`). Sem isso o instalador de um app em português aparece em
# inglês.
& $wix build (Join-Path $installerDir 'Bundle.wxs') -arch x64 `
    -ext WixToolset.BootstrapperApplications.wixext `
    -culture pt-br `
    -d "Version=$Version" -d "MsiPath=$msi" -d "IconPath=$icon" -d "LogoPath=$logo" `
    -d "ThemePath=$theme" -o $setup 2>&1 | ForEach-Object { Write-Output $_ }
$bundleExit = $LASTEXITCODE

if ($bundleExit -ne 0 -or -not (Test-Path $setup)) {
    throw "wix build do bundle falhou (exit $bundleExit)"
}

# ---- ZIP ----
if (Test-Path $zip) {
    Remove-Item $zip -Force
}

[IO.Compression.ZipFile]::CreateFromDirectory((Resolve-Path $distDir).Path, $zip)

$zipEntries = [IO.Compression.ZipFile]::OpenRead($zip)

try {
    $names = @($zipEntries.Entries | ForEach-Object { $_.FullName })
}
finally {
    $zipEntries.Dispose()
}

Write-Output ('zip-arquivos: ' + $names.Count)
Write-Output ('zip-exe: ' + (@($names | Where-Object { $_ -like '*BolsaMonitor.exe' }).Count))
Write-Output ('zip-pdb: ' + (@($names | Where-Object { $_ -like '*.pdb' }).Count))
Write-Output ('zip-leia-me: ' + (@($names | Where-Object { $_ -like '*LEIA-ME.txt' }).Count))
Write-Output ('zip-MB: ' + [math]::Round((Get-Item $zip).Length / 1MB, 2))
Write-Output ('msi-MB: ' + [math]::Round((Get-Item $msi).Length / 1MB, 2))
Write-Output ('setup-MB: ' + [math]::Round((Get-Item $setup).Length / 1MB, 2))
Write-Output ('msi: ' + $msi)
Write-Output ('setup: ' + $setup)
Write-Output ('zip: ' + $zip)

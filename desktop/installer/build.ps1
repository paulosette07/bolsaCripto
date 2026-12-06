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
$zip = Join-Path $distRoot "BolsaMonitor-win-x64-$Version.zip"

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

if (Test-Path $msi) {
    Remove-Item $msi -Force
}

& $wix build (Join-Path $installerDir 'BolsaMonitor.wxs') -arch x64 -d "Version=$Version" -d "PublishDir=$distDir" -o $msi 2>&1 | ForEach-Object { Write-Output $_ }
$wixExit = $LASTEXITCODE

if ($wixExit -ne 0 -or -not (Test-Path $msi)) {
    throw "wix build falhou (exit $wixExit)"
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
Write-Output ('msi: ' + $msi)
Write-Output ('zip: ' + $zip)

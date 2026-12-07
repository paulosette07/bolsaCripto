using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;

namespace BolsaMonitor.Desktop.Updates;

/// <summary>
/// Aplica o arquivo baixado e reabre o app.
///
/// O Windows não deixa substituir o `.exe` em uso, então quem aplica é um
/// PowerShell solto no diretório do download: ele espera este processo sumir,
/// roda o instalador (`.msi`) ou extrai o pacote (`.zip`) e inicia o app de novo.
/// O app só chama <see cref="InstallAndRestart"/> e encerra — nada fica
/// meio-atualizado na memória.
/// </summary>
public interface IUpdateInstaller
{
    /// <summary>Agenda a troca dos arquivos e encerra o app.</summary>
    void InstallAndRestart(string downloadedFile);
}

/// <summary>Implementação Windows: `msiexec` para `.msi`, `Expand-Archive` para `.zip`.</summary>
public sealed class WindowsUpdateInstaller : IUpdateInstaller
{
    private const string ScriptName = "apply-update.ps1";
    private const string InstalledRelativePath = @"Programs\Bolsa Monitor\BolsaMonitor.exe";
    private const int WaitTimeoutSeconds = 120;

    public void InstallAndRestart(string downloadedFile)
    {
        if (string.IsNullOrWhiteSpace(downloadedFile) || !File.Exists(downloadedFile))
        {
            throw new FileNotFoundException(
                "O arquivo da atualização não está mais na pasta de downloads.",
                downloadedFile);
        }

        var exePath = Environment.ProcessPath
            ?? Path.Combine(AppContext.BaseDirectory, "BolsaMonitor.exe");

        var directory = Path.GetDirectoryName(downloadedFile)
            ?? throw new InvalidOperationException("Pasta do download desconhecida.");

        var scriptPath = Path.Combine(directory, ScriptName);

        File.WriteAllText(
            scriptPath,
            BuildScript(Environment.ProcessId, downloadedFile, AppContext.BaseDirectory, exePath),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        var startInfo = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            Arguments = $"-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"{scriptPath}\""
        };

        Process.Start(startInfo);

        Application.Current?.Shutdown();
    }

    /// <summary>
    /// O script é gerado com os caminhos já dentro: nada de argumento escapando
    /// errado, e um `'` no caminho do usuário é duplicado conforme a regra do
    /// PowerShell (aspas simples literais).
    /// </summary>
    private static string BuildScript(int processId, string file, string installDirectory, string exePath)
    {
        var target = Quote(file);
        var directory = Quote(installDirectory.TrimEnd(Path.DirectorySeparatorChar));
        var executable = Quote(exePath);

        var script = new StringBuilder();

        script.AppendLine("$ErrorActionPreference = 'Stop'");
        script.AppendLine($"$processId = {processId}");
        script.AppendLine($"$file = '{target}'");
        script.AppendLine($"$installDir = '{directory}'");
        script.AppendLine($"$exe = '{executable}'");
        script.AppendLine("$log = Join-Path (Split-Path $file -Parent) 'update.log'");
        script.AppendLine();
        script.AppendLine("function Write-Log([string] $message) {");
        script.AppendLine("    Add-Content -LiteralPath $log -Value ((Get-Date -Format 's') + ' ' + $message)");
        script.AppendLine("}");
        script.AppendLine();
        script.AppendLine("Write-Log ('atualizando com ' + $file)");
        script.AppendLine();
        script.AppendLine("for ($attempt = 0; $attempt -lt " + (WaitTimeoutSeconds * 2) + "; $attempt++) {");
        script.AppendLine("    if (-not (Get-Process -Id $processId -ErrorAction SilentlyContinue)) { break }");
        script.AppendLine("    Start-Sleep -Milliseconds 500");
        script.AppendLine("}");
        script.AppendLine();
        script.AppendLine("Start-Sleep -Milliseconds 800");
        script.AppendLine();
        script.AppendLine("try {");
        script.AppendLine("    if ($file.ToLowerInvariant().EndsWith('-setup.exe')) {");
        script.AppendLine("        # Bundle (Burn): instala o MSI por dentro e mantém a entrada do");
        script.AppendLine("        # painel de apps na versão certa. `/quiet` = sem interface.");
        script.AppendLine("        Write-Log 'rodando setup.exe /quiet'");
        script.AppendLine("        $setup = Start-Process -FilePath $file -ArgumentList '/quiet /norestart' -Wait -PassThru");
        script.AppendLine("        Write-Log ('setup saiu com ' + $setup.ExitCode)");
        script.AppendLine();
        script.AppendLine("        $installed = Join-Path $env:LOCALAPPDATA '" + InstalledRelativePath + "'");
        script.AppendLine("        if (Test-Path -LiteralPath $installed) { $exe = $installed }");
        script.AppendLine("    }");
        script.AppendLine("    elseif ($file.ToLowerInvariant().EndsWith('.msi')) {");
        script.AppendLine("        $msiLog = Join-Path (Split-Path $file -Parent) 'update-msi.log'");
        script.AppendLine("        $arguments = '/i \"' + $file + '\" /qn /norestart /l*v \"' + $msiLog + '\"'");
        script.AppendLine("        Write-Log 'rodando msiexec'");
        script.AppendLine("        $install = Start-Process msiexec.exe -ArgumentList $arguments -Wait -PassThru");
        script.AppendLine("        Write-Log ('msiexec saiu com ' + $install.ExitCode)");
        script.AppendLine();
        script.AppendLine("        if ($install.ExitCode -eq 0) {");
        script.AppendLine("            $installed = Join-Path $env:LOCALAPPDATA '" + InstalledRelativePath + "'");
        script.AppendLine("            if (Test-Path -LiteralPath $installed) { $exe = $installed }");
        script.AppendLine("        }");
        script.AppendLine("    }");
        script.AppendLine("    else {");
        script.AppendLine("        Write-Log 'extraindo pacote'");
        script.AppendLine("        Expand-Archive -LiteralPath $file -DestinationPath $installDir -Force");
        script.AppendLine("    }");
        script.AppendLine("}");
        script.AppendLine("catch {");
        script.AppendLine("    Write-Log ('falhou: ' + $_.Exception.Message)");
        script.AppendLine("}");
        script.AppendLine();
        script.AppendLine();
        script.AppendLine("# O msiexec pode sair com 0 e ainda deixar arquivo faltando: ja");
        script.AppendLine("# aconteceu de sobrar uma dll de 0 byte e faltar a Core. Registrar");
        script.AppendLine("# o estado antes de abrir, para o update.log contar a historia.");
        script.AppendLine("$installRoot = Split-Path $exe -Parent");
        script.AppendLine("$core = Join-Path $installRoot 'BolsaMonitor.Core.dll'");
        script.AppendLine("$main = Join-Path $installRoot 'BolsaMonitor.dll'");
        script.AppendLine();
        script.AppendLine("if (-not (Test-Path -LiteralPath $core)) {");
        script.AppendLine("    Write-Log 'instalacao-incompleta: BolsaMonitor.Core.dll ausente'");
        script.AppendLine("}");
        script.AppendLine();
        script.AppendLine("if ((Get-Item -LiteralPath $main -ErrorAction SilentlyContinue).Length -lt 1000) {");
        script.AppendLine("    Write-Log 'instalacao-incompleta: BolsaMonitor.dll vazia ou ausente'");
        script.AppendLine("}");
        script.AppendLine();
        script.AppendLine("if (Test-Path -LiteralPath $exe) {");
        script.AppendLine("    Write-Log ('versao instalada: ' + (Get-Item -LiteralPath $exe).VersionInfo.FileVersion)");
        script.AppendLine("    Write-Log ('reabrindo ' + $exe)");
        script.AppendLine("    Start-Process -FilePath $exe");
        script.AppendLine("}");
        script.AppendLine("else {");
        script.AppendLine("    Write-Log ('nao reabrindo: exe ausente em ' + $exe)");
        script.AppendLine("}");
        script.AppendLine();
        script.AppendLine("Remove-Item -LiteralPath $file -Force -ErrorAction SilentlyContinue");

        return script.ToString();
    }

    private static string Quote(string value) => value.Replace("'", "''", StringComparison.Ordinal);
}

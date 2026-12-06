namespace BolsaMonitor.Core.Updates;

/// <summary>
/// Descobre se existe versão nova e baixa o arquivo dela.
///
/// Separado em interface porque a tela de Configurações não pode depender de
/// rede: nos testes (e num futuro modo offline) entra uma implementação que só
/// devolve o que já está na mão.
/// </summary>
public interface IUpdateService
{
    /// <summary>Versão do executável em execução, como o release a anuncia.</summary>
    AppVersion InstalledVersion { get; }

    /// <summary>
    /// Última release publicada, ou `null` quando o projeto não tem nenhuma.
    /// Lança quando a consulta falha (sem internet, 403 de rate limit) — quem
    /// chama decide o que dizer ao usuário.
    /// </summary>
    Task<UpdateRelease?> FindLatestAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Baixa o arquivo e devolve o caminho local. `progress` vai de 0 a 1 e pode
    /// ser nulo (download silencioso).
    /// </summary>
    Task<string> DownloadAsync(
        UpdateAsset asset,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);
}

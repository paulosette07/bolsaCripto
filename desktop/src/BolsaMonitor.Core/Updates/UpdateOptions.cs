namespace BolsaMonitor.Core.Updates;

/// <summary>
/// Onde procurar a versão nova e onde guardar o download.
///
/// O repositório é fixo no código porque é dele que o app é publicado; um dia
/// pode virar configuração, e por isso já está num objeto e não espalhado em
/// strings dentro do serviço.
/// </summary>
public sealed class UpdateOptions
{
    private const string DefaultRepository = "paulosette07/bolsaCripto";
    private const string ApiBase = "https://api.github.com";

    /// <summary>`dono/repositório` das releases.</summary>
    public string GitHubRepository { get; set; } = DefaultRepository;

    /// <summary>Pasta do download; vazia usa `%LOCALAPPDATA%\BolsaMonitor\updates`.</summary>
    public string? DownloadDirectory { get; set; }

    /// <summary>Endpoint da última release publicada (a API ignora rascunhos).</summary>
    public string LatestReleaseUrl => $"{ApiBase}/repos/{GitHubRepository}/releases/latest";

    public string EffectiveDownloadDirectory =>
        string.IsNullOrWhiteSpace(DownloadDirectory)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "BolsaMonitor",
                "updates")
            : DownloadDirectory!;
}

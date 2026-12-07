namespace BolsaMonitor.Core.Updates;

/// <summary>Arquivo anexado a uma release do GitHub.</summary>
public sealed record UpdateAsset(string Name, string DownloadUrl, long SizeBytes)
{
    private const string BundleSuffix = "-setup.exe";
    private const string InstallerExtension = ".msi";
    private const string PackageExtension = ".zip";

    /// <summary>
    /// Instalador com interface (`-setup.exe`, um bundle Burn): mostra boas-vindas,
    /// progresso e a tela de conclusão com "Iniciar Bolsa Monitor".
    /// </summary>
    public bool IsBundle => Name.EndsWith(BundleSuffix, StringComparison.OrdinalIgnoreCase);

    /// <summary>Instalador silencioso (`.msi`) — instala por cima e registra no painel de apps.</summary>
    public bool IsInstaller => Name.EndsWith(InstallerExtension, StringComparison.OrdinalIgnoreCase);

    /// <summary>Pacote portátil (`.zip`) — extrai por cima da pasta atual.</summary>
    public bool IsPackage => Name.EndsWith(PackageExtension, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Uma release publicada no GitHub, já normalizada para o que o app precisa:
/// versão, notas e os arquivos baixáveis.
///
/// `Draft` e `Prerelease` nunca chegam aqui — o parser descarta as duas antes de
/// montar o registro, porque o endpoint `releases/latest` também devolve
/// pré-release quando é a mais recente.
/// </summary>
public sealed record UpdateRelease(
    AppVersion Version,
    string Tag,
    string Notes,
    string PageUrl,
    IReadOnlyList<UpdateAsset> Assets)
{
    /// <summary>
    /// Arquivo que o app baixa quando encontra esta release: instalador primeiro,
    /// pacote depois, sempre da plataforma `win-x64`. `null` quando a release não
    /// tem nada aplicável a esta máquina (só código-fonte, por exemplo).
    /// </summary>
    public UpdateAsset? PreferredAsset
    {
        get
        {
            var platform = Assets
                .Where(asset => asset.Name.Contains("win-x64", StringComparison.OrdinalIgnoreCase))
                .ToList();

            // Bundle primeiro: instalado em silêncio (`/quiet`), ele atualiza o
            // MSI e a própria entrada do painel de apps, que é o que mantém a
            // versão mostrada no Windows igual à versão instalada de verdade.
            return platform.FirstOrDefault(asset => asset.IsBundle)
                ?? platform.FirstOrDefault(asset => asset.IsInstaller)
                ?? platform.FirstOrDefault(asset => asset.IsPackage);
        }
    }
}

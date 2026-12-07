using System.Reflection;

using BolsaMonitor.Core.Updates;

using Xunit;

namespace BolsaMonitor.Core.Tests;

/// <summary>
/// Comparação de versão e leitura da release do GitHub.
///
/// Errar aqui é pior do que parece: uma comparação errada esconde a atualização
/// (usuário fica na versão velha) ou oferece a mesma versão para sempre. E o
/// parser recebe um JSON que não controlamos — todo campo pode faltar.
/// </summary>
public sealed class UpdateTests
{
    private const string ReleaseJson = """
        {
          "tag_name": "v1.8.0",
          "name": "Bolsa Monitor 1.8.0",
          "body": "# Versão 1.8.0\n\nNotificação de alerta no navegador e no Windows.",
          "html_url": "https://github.com/paulosette07/bolsaCripto/releases/tag/v1.8.0",
          "draft": false,
          "prerelease": false,
          "assets": [
            {
              "name": "BolsaMonitor-win-x64-1.8.0.zip",
              "browser_download_url": "https://example.test/pkg.zip",
              "size": 82000000
            },
            {
              "name": "BolsaMonitor-win-x64-1.8.0.msi",
              "browser_download_url": "https://example.test/setup.msi",
              "size": 83000000
            }
          ]
        }
        """;

    [Fact]
    public void Versao_aceita_tag_hash_do_git_e_dois_numeros()
    {
        Assert.True(AppVersion.TryParse("v1.8.0", out var tag));
        Assert.Equal(new AppVersion(1, 8, 0), tag);

        Assert.True(AppVersion.TryParse("1.8.0+9f2c1ab", out var withHash));
        Assert.Equal(new AppVersion(1, 8, 0), withHash);

        Assert.True(AppVersion.TryParse("2.0", out var shortVersion));
        Assert.Equal(new AppVersion(2, 0, 0), shortVersion);

        Assert.True(AppVersion.TryParse("1.8.0.0", out var fourParts));
        Assert.Equal(new AppVersion(1, 8, 0), fourParts);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("v")]
    [InlineData("beta")]
    public void Versao_invalida_nao_e_aceita(string? text)
    {
        Assert.False(AppVersion.TryParse(text, out var version));
        Assert.Equal(AppVersion.Unknown, version);
    }

    [Fact]
    public void Comparacao_e_por_major_depois_minor_depois_patch()
    {
        var installed = new AppVersion(1, 7, 0);

        Assert.True(new AppVersion(1, 8, 0).IsNewerThan(installed));
        Assert.True(new AppVersion(2, 0, 0).IsNewerThan(installed));
        Assert.True(new AppVersion(1, 7, 1).IsNewerThan(installed));
        Assert.False(installed.IsNewerThan(installed));
        Assert.False(new AppVersion(1, 6, 9).IsNewerThan(installed));
    }

    [Fact]
    public void Versao_do_assembly_vem_do_informational_version()
    {
        var assembly = Assembly.Load("BolsaMonitor.Core");

        var version = AppVersion.FromAssembly(assembly);

        // Sem versão própria, o Core usa a padrão do SDK; o que importa é que a
        // leitura não invente zero.
        Assert.True(version.Major > 0);
    }

    [Fact]
    public void Release_prefere_o_instalador_ao_pacote()
    {
        var release = UpdateReleaseParser.Parse(ReleaseJson)!;

        Assert.Equal(new AppVersion(1, 8, 0), release.Version);
        Assert.Equal("v1.8.0", release.Tag);
        Assert.Equal("https://example.test/setup.msi", release.PreferredAsset!.DownloadUrl);
        Assert.True(release.PreferredAsset.IsInstaller);
    }

    [Fact]
    public void Release_prefere_o_bundle_com_interface_ao_msi()
    {
        const string json = """
            {
              "tag_name": "v1.8.2",
              "draft": false,
              "prerelease": false,
              "assets": [
                {
                  "name": "BolsaMonitor-win-x64-1.8.2.msi",
                  "browser_download_url": "https://example.test/setup.msi",
                  "size": 70000000
                },
                {
                  "name": "BolsaMonitor-win-x64-1.8.2-setup.exe",
                  "browser_download_url": "https://example.test/setup.exe",
                  "size": 71000000
                }
              ]
            }
            """;

        var release = UpdateReleaseParser.Parse(json)!;

        // O bundle vem antes do MSI porque é ele que mantém a entrada do painel
        // de apps na versão instalada de verdade.
        Assert.Equal("https://example.test/setup.exe", release.PreferredAsset!.DownloadUrl);
        Assert.True(release.PreferredAsset.IsBundle);
        Assert.False(release.PreferredAsset.IsInstaller);
    }

    [Fact]
    public void Sem_instalador_cai_para_o_pacote_zip()
    {
        const string json = """
            {
              "tag_name": "v1.8.0",
              "draft": false,
              "prerelease": false,
              "assets": [
                {
                  "name": "BolsaMonitor-win-x64-1.8.0.zip",
                  "browser_download_url": "https://example.test/pkg.zip",
                  "size": 82000000
                }
              ]
            }
            """;

        var release = UpdateReleaseParser.Parse(json)!;

        Assert.Equal("https://example.test/pkg.zip", release.PreferredAsset!.DownloadUrl);
        Assert.True(release.PreferredAsset.IsPackage);
    }

    [Fact]
    public void Rascunho_ou_pre_release_e_ignorado()
    {
        Assert.Null(UpdateReleaseParser.Parse(ReleaseJson.Replace("\"draft\": false", "\"draft\": true", StringComparison.Ordinal)));
        Assert.Null(UpdateReleaseParser.Parse(ReleaseJson.Replace("\"prerelease\": false", "\"prerelease\": true", StringComparison.Ordinal)));
    }

    [Fact]
    public void Asset_de_outra_plataforma_nao_serve()
    {
        var json = ReleaseJson
            .Replace("win-x64", "linux-x64", StringComparison.Ordinal);

        var release = UpdateReleaseParser.Parse(json)!;

        Assert.Null(release.PreferredAsset);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nao e json")]
    [InlineData("[]")]
    [InlineData("{\"tag_name\": null}")]
    public void Json_invalido_ou_sem_tag_nao_explode(string? json)
    {
        Assert.Null(UpdateReleaseParser.Parse(json));
    }
}

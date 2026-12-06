using System.Net;
using System.Net.Http;

namespace BolsaMonitor.Core.Updates;

/// <summary>
/// Fala com a API de releases do GitHub e baixa o arquivo da versão nova.
///
/// O GitHub exige `User-Agent` — sem ele a resposta é **403** em vez de 200, e o
/// sintoma pareceria "repositório não existe". O `HttpClient` é injetado para o
/// app reaproveitar conexão e para um teste conseguir trocar por um fake.
/// </summary>
public sealed class GitHubUpdateService : IUpdateService
{
    private const string UserAgent = "BolsaMonitor";
    private const string AcceptHeader = "application/vnd.github+json";
    private const int BufferSize = 81_920;

    private readonly HttpClient _http;
    private readonly UpdateOptions _options;

    public GitHubUpdateService(HttpClient http, UpdateOptions options)
    {
        _http = http;
        _options = options;
    }

    public AppVersion InstalledVersion => AppVersion.Current;

    public async Task<UpdateRelease?> FindLatestAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, _options.LatestReleaseUrl);
        Prepare(request);

        using var response = await _http
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);

        // 404 = projeto sem nenhuma release publicada. Não é erro de rede e a
        // tela deve dizer "nada publicado", não "verifique sua conexão".
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        return UpdateReleaseParser.Parse(json);
    }

    public async Task<string> DownloadAsync(
        UpdateAsset asset,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var directory = _options.EffectiveDownloadDirectory;

        Directory.CreateDirectory(directory);

        var target = Path.Combine(directory, Path.GetFileName(asset.Name));

        using var request = new HttpRequestMessage(HttpMethod.Get, asset.DownloadUrl);
        Prepare(request);

        using var response = await _http
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);

        response.EnsureSuccessStatusCode();

        var total = response.Content.Headers.ContentLength ?? asset.SizeBytes;

        await using var source = await response.Content
            .ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);

        await using var destination = new FileStream(
            target,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            BufferSize,
            useAsync: true);

        var buffer = new byte[BufferSize];
        long written = 0;

        while (true)
        {
            var read = await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);

            if (read == 0)
            {
                break;
            }

            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            written += read;

            if (total > 0)
            {
                progress?.Report(Math.Clamp((double)written / total, 0, 1));
            }
        }

        progress?.Report(1);

        return target;
    }

    private static void Prepare(HttpRequestMessage request)
    {
        request.Headers.UserAgent.ParseAdd(UserAgent);
        request.Headers.Accept.ParseAdd(AcceptHeader);
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
    }
}

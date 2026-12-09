using System.Net;
using System.Text;

using BolsaMonitor.Core.Data;
using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Options;

namespace BolsaMonitor.Core.Api;

/// <summary>
/// Cliente HTTP do servidor do Bolsa Monitor — usado no **modo hospedado**, que
/// é o padrão da release.
///
/// A ideia central: a release não embarca token da Brapi, chave da CoinGecko,
/// credencial de e-mail **nem a chave do Supabase**. Ela conversa com
/// `bolsa-monitor.vercel.app`, que já tem tudo isso configurado, e se identifica
/// com o **token do próprio usuário** (`Authorization: Bearer`). Nenhum segredo
/// do mantenedor sai do servidor.
///
/// O token do Supabase vale cerca de uma hora. Quando uma rota responde 401, o
/// cliente renova a sessão e repete a chamada **uma vez** — o usuário não vê
/// "sessão expirada" no meio de um refresh de tela.
///
/// Toda falha chega como <see cref="MarketDataException"/> com mensagem pronta
/// para a tela — o mesmo contrato que os providers diretos usam, então as
/// ViewModels não sabem (nem precisam saber) de onde veio o número.
/// </summary>
public sealed class ApiClient
{
    private const string BearerPrefix = "Bearer ";
    private const string JsonContentType = "application/json";

    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    private readonly HttpClient _httpClient;
    private readonly ISessionService _session;
    private readonly string _baseUrl;

    public ApiClient(HttpClient httpClient, ISessionService session, AppOptions options)
    {
        _httpClient = httpClient;
        _httpClient.Timeout = RequestTimeout;
        _session = session;
        _baseUrl = options.ApiBaseUrl.TrimEnd('/');
    }

    /// <summary>GET autenticado pelo token da sessão atual.</summary>
    public Task<string> GetAsync(string path, CancellationToken cancellationToken = default) =>
        SendAuthorizedAsync(token => CreateRequest(HttpMethod.Get, path, token), cancellationToken);

    /// <summary>POST autenticado com corpo JSON (já serializado).</summary>
    public Task<string> PostAsync(
        string path,
        string jsonBody,
        CancellationToken cancellationToken = default) =>
        SendAuthorizedAsync(token => CreateRequest(HttpMethod.Post, path, token, jsonBody), cancellationToken);

    /// <summary>PATCH autenticado com corpo JSON.</summary>
    public Task<string> PatchAsync(
        string path,
        string jsonBody,
        CancellationToken cancellationToken = default) =>
        SendAuthorizedAsync(token => CreateRequest(HttpMethod.Patch, path, token, jsonBody), cancellationToken);

    /// <summary>PUT autenticado com corpo JSON.</summary>
    public Task<string> PutAsync(
        string path,
        string jsonBody,
        CancellationToken cancellationToken = default) =>
        SendAuthorizedAsync(token => CreateRequest(HttpMethod.Put, path, token, jsonBody), cancellationToken);

    /// <summary>DELETE autenticado. O corpo da resposta é ignorado pelo chamador.</summary>
    public Task<string> DeleteAsync(string path, CancellationToken cancellationToken = default) =>
        SendAuthorizedAsync(token => CreateRequest(HttpMethod.Delete, path, token), cancellationToken);

    /// <summary>GET sem token — usado pela cotação do dólar, que é pública.</summary>
    public Task<string> GetPublicAsync(string path, CancellationToken cancellationToken = default) =>
        SendPublicAsync(CreateRequest(HttpMethod.Get, path, token: null), cancellationToken);

    /// <summary>
    /// POST sem token — login e renovação de sessão. São justamente as chamadas
    /// que ainda não têm sessão para apresentar.
    /// </summary>
    public Task<string> PostPublicAsync(
        string path,
        string jsonBody,
        CancellationToken cancellationToken = default) =>
        SendPublicAsync(CreateRequest(HttpMethod.Post, path, token: null, jsonBody), cancellationToken);

    private string BuildUrl(string path) =>
        $"{_baseUrl}{(path.StartsWith('/') ? path : $"/{path}")}";

    private static HttpRequestMessage BuildRequest(
        HttpMethod method,
        string url,
        string? token,
        string? jsonBody = null)
    {
        var request = new HttpRequestMessage(method, url);

        request.Headers.TryAddWithoutValidation("accept", "application/json");

        if (token is not null)
        {
            request.Headers.TryAddWithoutValidation("authorization", BearerPrefix + token);
        }

        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, JsonContentType);
        }

        return request;
    }

    private HttpRequestMessage CreateRequest(
        HttpMethod method,
        string path,
        string? token,
        string? jsonBody = null) =>
        BuildRequest(method, BuildUrl(path), token, jsonBody);

    private async Task<string> SendAuthorizedAsync(
        Func<string, HttpRequestMessage> requestFactory,
        CancellationToken cancellationToken)
    {
        var token = await RequireTokenAsync(cancellationToken).ConfigureAwait(false);

        TransportResult result;

        using (var request = requestFactory(token))
        {
            result = await JsonTransport.SendAsync(_httpClient, request, cancellationToken).ConfigureAwait(false);
        }

        // 401 é rotina: o access token dura ~1 h e o app pode ficar aberto por
        // mais que isso. Renova e repete uma única vez.
        if (result.Status == HttpStatusCode.Unauthorized &&
            await _session.RefreshAsync(cancellationToken).ConfigureAwait(false))
        {
            token = await RequireTokenAsync(cancellationToken).ConfigureAwait(false);

            using var retry = requestFactory(token);

            result = await JsonTransport.SendAsync(_httpClient, retry, cancellationToken).ConfigureAwait(false);
        }

        if (!result.IsSuccess)
        {
            throw new MarketDataException(JsonTransport.DescribeFailure(result.Status, result.Body));
        }

        return result.Body;
    }

    private async Task<string> SendPublicAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        using (request)
        {
            var result = await JsonTransport.SendAsync(_httpClient, request, cancellationToken).ConfigureAwait(false);

            if (!result.IsSuccess)
            {
                throw new MarketDataException(JsonTransport.DescribeFailure(result.Status, result.Body));
            }

            return result.Body;
        }
    }

    private async Task<string> RequireTokenAsync(CancellationToken cancellationToken)
    {
        var token = await _session.GetAccessTokenAsync(cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(token))
        {
            throw new MarketDataException("Sua sessão expirou. Entre novamente para continuar.");
        }

        return token;
    }
}

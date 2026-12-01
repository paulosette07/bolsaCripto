using System.Text;
using System.Text.Json;

using BolsaMonitor.Core.Data;
using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Options;
using BolsaMonitor.Core.Persistence;

namespace BolsaMonitor.Core.Api;

/// <summary>
/// Sessão do **modo hospedado** (o da release): login, renovação e saída
/// conversando apenas com o servidor do Bolsa Monitor.
///
/// O motivo de existir: a chave `anon` do Supabase teria de ir no instalador se
/// o app falasse direto com o banco, e qualquer usuário poderia extraí-la. Aqui
/// a única coisa que o executável conhece é a URL do Bolsa Monitor; quem fala
/// com o GoTrue é o servidor, e o que volta são apenas os tokens da sessão
/// daquele usuário — gravados cifrados com DPAPI na máquina dele.
///
/// O refresh token do Supabase é rotacionado a cada uso, então o par novo é
/// sempre persistido: guardar o antigo faria o app perder a sessão na próxima
/// abertura.
/// </summary>
public sealed class ApiAuthGateway : ISessionService
{
    private const string SignInPath = "/api/app/auth/sign-in";
    private const string RefreshPath = "/api/app/auth/refresh";
    private const string SignOutPath = "/api/app/auth/sign-out";

    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);
    private static readonly string EmptyBody = JsonSerializer.Serialize(new { });

    private readonly HttpClient _httpClient = new() { Timeout = RequestTimeout };
    private readonly SessionStore _store;
    private readonly string _baseUrl;

    /// <summary>Serializa refresh: dez chamadas em paralelo usam um token só.</summary>
    private readonly SemaphoreSlim _refreshGate = new(1, 1);

    private StoredSession? _session;
    private SessionProfile? _profile;

    public ApiAuthGateway(SessionStore store, AppOptions options)
    {
        _store = store;
        _baseUrl = options.ApiBaseUrl.TrimEnd('/');
    }

    public bool IsSignedIn => _session is not null;

    public bool IsDemoMode => false;

    public string? UserId => _profile?.Id;

    public string? Email => _profile?.Email;

    public string? FullName => _profile?.FullName;

    public Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Abertura do app: o token está no disco, não em memória.
        _session ??= _store.Load();

        return Task.FromResult(_session?.AccessToken);
    }

    public async Task<AuthOutcome> SignInAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        var body = AccountJson.BuildSignInBody(email, password);

        try
        {
            var result = await PostAsync(SignInPath, body, token: null, cancellationToken).ConfigureAwait(false);

            if (!result.IsSuccess)
            {
                return new AuthOutcome(
                    false,
                    ApiJson.ReadError(result.Body) ?? JsonTransport.DescribeFailure(result.Status, result.Body),
                    AccountJson.ReadEmailNotConfirmed(result.Body));
            }

            Adopt(AccountJson.ParseSession(result.Body));

            return new AuthOutcome(true);
        }
        catch (MarketDataException exception)
        {
            return new AuthOutcome(false, exception.Message);
        }
    }

    /// <summary>
    /// Retoma a sessão gravada. O refresh também serve de teste de validade:
    /// se o token foi revogado, a sessão é descartada e o usuário cai no login.
    /// </summary>
    public async Task<bool> TryRestoreSessionAsync(CancellationToken cancellationToken = default)
    {
        _session ??= _store.Load();

        return _session is not null && await RefreshAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> RefreshAsync(CancellationToken cancellationToken = default)
    {
        if (!await _refreshGate.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        try
        {
            _session ??= _store.Load();

            if (_session is null)
            {
                return false;
            }

            var body = AccountJson.BuildRefreshBody(_session.RefreshToken);
            var result = await PostAsync(RefreshPath, body, token: null, cancellationToken).ConfigureAwait(false);

            if (!result.IsSuccess)
            {
                Forget();

                return false;
            }

            Adopt(AccountJson.ParseSession(result.Body));

            return true;
        }
        catch (MarketDataException)
        {
            // Rede fora: mantém os tokens. A próxima chamada tenta de novo em
            // vez de apagar a sessão do usuário por causa de Wi-Fi ruim.
            return false;
        }
        catch (JsonException)
        {
            Forget();

            return false;
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    public async Task SignOutAsync()
    {
        var token = _session?.AccessToken;

        if (token is not null)
        {
            try
            {
                await PostAsync(SignOutPath, EmptyBody, token, CancellationToken.None).ConfigureAwait(false);
            }
            catch (MarketDataException)
            {
                // Sair localmente é o que importa; o token remoto expira sozinho.
            }
        }

        Forget();
    }

    private void Adopt(RemoteSession session)
    {
        _session = new StoredSession(session.AccessToken, session.RefreshToken);
        _profile = new SessionProfile(session.UserId, session.Email, session.FullName);

        _store.Save(_session);
    }

    private void Forget()
    {
        _session = null;
        _profile = null;

        _store.Clear();
    }

    private Task<TransportResult> PostAsync(
        string path,
        string jsonBody,
        string? token,
        CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"{_baseUrl}{path}")
        {
            Content = new StringContent(jsonBody, Encoding.UTF8, "application/json")
        };

        request.Headers.TryAddWithoutValidation("accept", "application/json");

        if (token is not null)
        {
            request.Headers.TryAddWithoutValidation("authorization", $"Bearer {token}");
        }

        return JsonTransport.SendAsync(_httpClient, request, cancellationToken);
    }

    /// <summary>Identidade devolvida junto com a sessão (vem do `user_metadata`).</summary>
    private sealed record SessionProfile(string? Id, string? Email, string? FullName);
}

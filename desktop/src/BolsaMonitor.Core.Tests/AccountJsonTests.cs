using BolsaMonitor.Core.Api;
using BolsaMonitor.Core.Market;

using Xunit;

namespace BolsaMonitor.Core.Tests;

/// <summary>
/// Trava o contrato de `/api/app/auth/*` — o caminho que substituiu a chave do
/// Supabase no instalador.
///
/// O desktop da release não vê o código da web: se o servidor renomear
/// `accessToken` ou parar de mandar `user`, o login quebraria só em produção.
/// </summary>
public sealed class AccountJsonTests
{
    [Fact]
    public void ParseSession_le_os_tokens_e_a_identidade()
    {
        const string json = """
            {
              "accessToken": "eyJ.access",
              "refreshToken": "rt-123",
              "expiresAt": 1766000000,
              "user": { "id": "11111111-1111-1111-1111-111111111111", "email": "ana@exemplo.com", "fullName": "Ana Ribeiro" }
            }
            """;

        var session = AccountJson.ParseSession(json);

        Assert.Equal("eyJ.access", session.AccessToken);
        Assert.Equal("rt-123", session.RefreshToken);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1766000000), session.ExpiresAt);
        Assert.Equal("11111111-1111-1111-1111-111111111111", session.UserId);
        Assert.Equal("ana@exemplo.com", session.Email);
        Assert.Equal("Ana Ribeiro", session.FullName);
    }

    [Fact]
    public void ParseSession_aceita_usuario_sem_nome()
    {
        const string json = """
            { "accessToken": "a", "refreshToken": "r", "expiresAt": 1, "user": { "id": "x" } }
            """;

        var session = AccountJson.ParseSession(json);

        Assert.Null(session.FullName);
        Assert.Null(session.Email);
    }

    [Fact]
    public void ParseSession_falha_quando_falta_token()
    {
        var exception = Assert.Throws<MarketDataException>(
            () => AccountJson.ParseSession("""{ "user": { "id": "x" } }"""));

        Assert.False(string.IsNullOrWhiteSpace(exception.Message));
    }

    [Fact]
    public void ReadEmailNotConfirmed_le_a_flag_do_erro()
    {
        Assert.True(AccountJson.ReadEmailNotConfirmed("""{ "error": "Confirme", "emailNotConfirmed": true }"""));
        Assert.False(AccountJson.ReadEmailNotConfirmed("""{ "error": "E-mail ou senha incorretos." }"""));
        Assert.False(AccountJson.ReadEmailNotConfirmed("não é json"));
    }

    [Fact]
    public void BuildSignInBody_apara_o_email_e_preserva_a_senha()
    {
        var body = AccountJson.BuildSignInBody("  ana@exemplo.com  ", "  senha com espaço  ");

        Assert.Contains("\"email\":\"ana@exemplo.com\"", body);
        Assert.Contains("senha com espaço", body);
    }

    [Fact]
    public void BuildRefreshBody_manda_o_campo_que_a_rota_le()
    {
        Assert.Equal("""{"refreshToken":"rt-123"}""", AccountJson.BuildRefreshBody("rt-123"));
    }
}

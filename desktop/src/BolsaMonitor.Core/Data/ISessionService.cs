namespace BolsaMonitor.Core.Data;

/// <summary>Resultado de uma tentativa de login.</summary>
public sealed record AuthOutcome(bool Success, string? Error = null, bool EmailNotConfirmed = false);

/// <summary>
/// Quem o app é, neste momento: identidade, token e as três operações de sessão.
///
/// Existe uma interface — e não só a classe do Supabase — porque a release usa
/// **duas** implementações com a mesma missão:
///
///  - <c>ApiAuthGateway</c> (modo hospedado, o da release): conversa apenas com
///    o servidor do Bolsa Monitor, que é quem fala com o Supabase. O instalador
///    não carrega URL nem chave do projeto;
///  - <c>SupabaseGateway</c> (modo direto, de quem compilou o código): fala
///    direto com o Supabase usando as credenciais do `appsettings.json`.
///
/// Nada acima desta interface sabe qual das duas está em uso — e é isso que
/// permite trocar de transporte sem tocar em tela, carteira ou alertas.
/// </summary>
public interface ISessionService
{
    bool IsSignedIn { get; }

    /// <summary>`true` no modo demonstração (identidade fictícia, sem rede).</summary>
    bool IsDemoMode { get; }

    string? UserId { get; }

    string? Email { get; }

    string? FullName { get; }

    /// <summary>
    /// Token de acesso da sessão, usado em `Authorization: Bearer` nas chamadas
    /// ao servidor do Bolsa Monitor. `null` quando não há sessão.
    /// </summary>
    Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken = default);

    Task<AuthOutcome> SignInAsync(string email, string password, CancellationToken cancellationToken = default);

    /// <summary>Tenta reaproveitar a sessão gravada; falso quando não há sessão válida.</summary>
    Task<bool> TryRestoreSessionAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Renova o token de acesso. Chamado quando uma rota responde 401 (o access
    /// token do Supabase dura cerca de uma hora) e na abertura do app.
    /// </summary>
    Task<bool> RefreshAsync(CancellationToken cancellationToken = default);

    Task SignOutAsync();
}

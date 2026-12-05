namespace BolsaMonitor.Core.Preferences;

/// <summary>
/// Estado do menu lateral: aberto (padrão) ou retraído, só com os ícones.
///
/// Fica junto de <see cref="DisplayCurrencyPreference"/> porque é a mesma
/// natureza de escolha: preferência **do cliente**, por conta, gravada em
/// <see cref="PreferencesStore"/>. Um singleton no container — a shell lê no
/// login e grava a cada clique no botão de retrair.
///
/// A preferência é por conta e sobrevive a fechar o app: quem trabalha em tela
/// estreita recolhe uma vez e o menu já abre recolhido na próxima sessão.
/// </summary>
public sealed class SidebarPreference
{
    private readonly PreferencesStore _store;
    private string? _userKey;

    public SidebarPreference(PreferencesStore store)
    {
        _store = store;
    }

    /// <summary>Menu retraído? Falso até o usuário recolher.</summary>
    public bool IsCollapsed { get; private set; }

    /// <summary>
    /// Liga a preferência à conta que acabou de entrar. Chamado na inicialização
    /// da shell, antes de a janela aparecer.
    /// </summary>
    public void BindUser(string? userKey)
    {
        _userKey = userKey;
        IsCollapsed = _store.GetSidebarCollapsed(userKey);
    }

    /// <summary>Grava o estado do menu para esta conta.</summary>
    public void Set(bool collapsed)
    {
        if (IsCollapsed == collapsed)
        {
            return;
        }

        IsCollapsed = collapsed;
        _store.SetSidebarCollapsed(_userKey, collapsed);
    }
}

using BolsaMonitor.Core.Models;
using BolsaMonitor.Core.Preferences;

using Xunit;

namespace BolsaMonitor.Core.Tests;

/// <summary>
/// Trava o contrato do arquivo de preferências: cada conta tem a sua entrada,
/// gravar o menu retraído não pode zerar a moeda, e um arquivo antigo (só com
/// `displayCurrency`) continua válido — é o caso de quem já usava o app antes
/// do botão de retrair existir.
/// </summary>
public sealed class PreferencesStoreTests : IDisposable
{
    private readonly string _filePath =
        Path.Combine(Path.GetTempPath(), $"bolsa-prefs-{Guid.NewGuid():N}.json");

    public void Dispose()
    {
        if (File.Exists(_filePath))
        {
            File.Delete(_filePath);
        }
    }

    [Fact]
    public void Sem_arquivo_usa_os_padroes()
    {
        var store = new PreferencesStore(_filePath);

        Assert.Equal(DisplayCurrency.Brl, store.GetCurrency("ana@exemplo.com"));
        Assert.False(store.GetSidebarCollapsed("ana@exemplo.com"));
    }

    [Fact]
    public void Grava_e_le_o_menu_retraido()
    {
        var store = new PreferencesStore(_filePath);

        store.SetSidebarCollapsed("ana@exemplo.com", true);

        Assert.True(store.GetSidebarCollapsed("ana@exemplo.com"));
        Assert.False(store.GetSidebarCollapsed("bia@exemplo.com"));
    }

    [Fact]
    public void Escolhas_sobrevivem_ao_app_ser_reaberto()
    {
        var first = new PreferencesStore(_filePath);

        first.SetCurrency("ana@exemplo.com", DisplayCurrency.Usd);
        first.SetSidebarCollapsed("ana@exemplo.com", true);

        // Instância nova é o que acontece ao fechar e abrir o app.
        var reopened = new PreferencesStore(_filePath);

        Assert.Equal(DisplayCurrency.Usd, reopened.GetCurrency("ana@exemplo.com"));
        Assert.True(reopened.GetSidebarCollapsed("ana@exemplo.com"));
    }

    [Fact]
    public void Gravar_o_menu_nao_zera_a_moeda_e_vice_versa()
    {
        var store = new PreferencesStore(_filePath);

        store.SetCurrency("ana@exemplo.com", DisplayCurrency.Usd);
        store.SetSidebarCollapsed("ana@exemplo.com", true);

        Assert.Equal(DisplayCurrency.Usd, store.GetCurrency("ana@exemplo.com"));
        Assert.True(store.GetSidebarCollapsed("ana@exemplo.com"));

        store.SetCurrency("ana@exemplo.com", DisplayCurrency.Brl);

        Assert.Equal(DisplayCurrency.Brl, store.GetCurrency("ana@exemplo.com"));
        Assert.True(store.GetSidebarCollapsed("ana@exemplo.com"));
    }

    [Fact]
    public void Arquivo_antigo_sem_o_campo_do_menu_abre_expandido()
    {
        File.WriteAllText(
            _filePath,
            """
            {
              "entries": {
                "ana@exemplo.com": { "displayCurrency": "USD" }
              }
            }
            """);

        var store = new PreferencesStore(_filePath);

        Assert.Equal(DisplayCurrency.Usd, store.GetCurrency("ana@exemplo.com"));
        Assert.False(store.GetSidebarCollapsed("ana@exemplo.com"));
    }

    [Fact]
    public void Preferencia_e_por_conta()
    {
        var store = new PreferencesStore(_filePath);

        store.SetSidebarCollapsed("ana@exemplo.com", true);
        store.SetCurrency("bia@exemplo.com", DisplayCurrency.Usd);

        Assert.True(store.GetSidebarCollapsed("ana@exemplo.com"));
        Assert.Equal(DisplayCurrency.Brl, store.GetCurrency("ana@exemplo.com"));
        Assert.False(store.GetSidebarCollapsed("bia@exemplo.com"));
        Assert.Equal(DisplayCurrency.Usd, store.GetCurrency("bia@exemplo.com"));
    }

    [Fact]
    public void Arquivo_corrompido_nao_impede_a_leitura()
    {
        File.WriteAllText(_filePath, "{ isso não é json");

        var store = new PreferencesStore(_filePath);

        Assert.Equal(DisplayCurrency.Brl, store.GetCurrency("ana@exemplo.com"));
        Assert.False(store.GetSidebarCollapsed("ana@exemplo.com"));
    }
}

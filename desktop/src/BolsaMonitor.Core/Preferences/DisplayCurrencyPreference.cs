using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Preferences;

/// <summary>
/// A moeda de exibição da cripto, compartilhada por todas as telas.
///
/// Um singleton (registrado no container) porque a escolha feita em
/// Configurações precisa valer imediatamente no Mercado, no Painel e na
/// Carteira: cada ViewModel lê <see cref="Currency"/> ao carregar e assina
/// <see cref="Changed"/> para se atualizar sem o usuário trocar de aba.
///
/// A gravação em disco fica em <see cref="PreferencesStore"/>; aqui só vive o
/// estado da sessão. Ações e FIIs nunca usam este valor — ver
/// <see cref="DisplayCurrencyExtensions.ForAsset"/>.
/// </summary>
public sealed class DisplayCurrencyPreference
{
    private readonly PreferencesStore _store;
    private string? _userKey;

    public DisplayCurrencyPreference(PreferencesStore store)
    {
        _store = store;
    }

    /// <summary>Moeda atual da cripto. Reais até o usuário escolher dólar.</summary>
    public DisplayCurrency Currency { get; private set; } = DisplayCurrency.Brl;

    /// <summary>Disparado quando a moeda muda, para as telas recarregarem.</summary>
    public event EventHandler? Changed;

    /// <summary>
    /// Liga a preferência à conta que acabou de entrar. Chamado no login, antes
    /// de qualquer página carregar.
    /// </summary>
    public void BindUser(string? userKey)
    {
        _userKey = userKey;
        Currency = _store.GetCurrency(userKey);
    }

    /// <summary>
    /// Troca a moeda e grava a escolha para esta conta.
    /// Não dispara <see cref="Changed"/> quando o valor é o mesmo — evita recarga
    /// inútil ao abrir Configurações.
    /// </summary>
    public void Set(DisplayCurrency currency)
    {
        if (Currency == currency)
        {
            return;
        }

        Currency = currency;
        _store.SetCurrency(_userKey, currency);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Moeda efetiva de um ativo: bolsa em reais, cripto na preferência.</summary>
    public DisplayCurrency ForAsset(AssetType assetType) =>
        DisplayCurrencyExtensions.ForAsset(assetType, Currency);
}

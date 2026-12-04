using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Formatting;

/// <summary>
/// Conversão entre real e dólar no desktop.
///
/// Espelha a regra da web (`lib/money.ts`): a B3 é sempre em reais, a cripto
/// segue a preferência do usuário, e **sem câmbio nada é convertido**. Aqui a
/// falta de taxa devolve `null` em vez de repetir o número original — comparar
/// um preço em reais com um alvo em dólares produziria alerta no valor errado,
/// e é exatamente esse o caso de uso deste helper.
/// </summary>
public static class MoneyConverter
{
    /// <summary>Dólar entre 1 e 20 reais: fora disso a taxa é erro de parsing.</summary>
    private const decimal MinRate = 1m;
    private const decimal MaxRate = 20m;

    /// <summary>`true` quando a taxa permite a conversão.</summary>
    public static bool IsUsableRate(decimal? usdBrl) =>
        usdBrl is > MinRate and < MaxRate;

    /// <summary>
    /// Converte `value` de `from` para `to`. Devolve o próprio valor quando as
    /// moedas coincidem e `null` quando a conversão é impossível.
    /// </summary>
    public static decimal? Convert(
        decimal value,
        DisplayCurrency from,
        DisplayCurrency to,
        decimal? usdBrl)
    {
        if (from == to)
        {
            return value;
        }

        if (!IsUsableRate(usdBrl))
        {
            return null;
        }

        return from == DisplayCurrency.Brl
            ? value / usdBrl!.Value
            : value * usdBrl!.Value;
    }

    /// <summary>Igual a <see cref="Convert"/>, com a moeda de origem em código ISO.</summary>
    public static decimal? ConvertFromCode(
        decimal value,
        string? fromCode,
        DisplayCurrency to,
        decimal? usdBrl) =>
        Convert(value, DisplayCurrencyExtensions.FromCode(fromCode), to, usdBrl);
}

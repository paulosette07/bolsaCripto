using BolsaMonitor.Core.Formatting;
using BolsaMonitor.Core.Models;

using Xunit;

namespace BolsaMonitor.Core.Tests;

/// <summary>
/// Trava a regra de conversão usada pelo alerta de cripto na moeda escolhida:
/// sem câmbio, **nada** é convertido — devolve `null` em vez de comparar um
/// preço em reais com um alvo em dólares.
/// </summary>
public sealed class MoneyConverterTests
{
    [Fact]
    public void Convert_devolve_o_mesmo_valor_quando_a_moeda_e_igual()
    {
        var converted = MoneyConverter.Convert(350000m, DisplayCurrency.Brl, DisplayCurrency.Brl, null);

        Assert.Equal(350000m, converted);
    }

    [Fact]
    public void Convert_aplica_a_taxa_nos_dois_sentidos()
    {
        Assert.Equal(70000m, MoneyConverter.Convert(350000m, DisplayCurrency.Brl, DisplayCurrency.Usd, 5m));
        Assert.Equal(350000m, MoneyConverter.Convert(70000m, DisplayCurrency.Usd, DisplayCurrency.Brl, 5m));
    }

    [Fact]
    public void Convert_sem_taxa_utilizavel_devolve_nulo()
    {
        Assert.Null(MoneyConverter.Convert(350000m, DisplayCurrency.Brl, DisplayCurrency.Usd, null));
        Assert.Null(MoneyConverter.Convert(350000m, DisplayCurrency.Brl, DisplayCurrency.Usd, 0m));
        Assert.Null(MoneyConverter.Convert(350000m, DisplayCurrency.Brl, DisplayCurrency.Usd, 0.5m));
    }

    [Fact]
    public void ConvertFromCode_le_o_codigo_iso_da_cotacao()
    {
        Assert.Equal(70000m, MoneyConverter.ConvertFromCode(350000m, "BRL", DisplayCurrency.Usd, 5m));
        Assert.Equal(350000m, MoneyConverter.ConvertFromCode(70000m, "USD", DisplayCurrency.Brl, 5m));
        Assert.Equal(10m, MoneyConverter.ConvertFromCode(10m, null, DisplayCurrency.Brl, 5m));
    }
}

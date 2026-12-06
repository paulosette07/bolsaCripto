using BolsaMonitor.Core.Alerts;
using BolsaMonitor.Core.Models;

using Xunit;

namespace BolsaMonitor.Core.Tests;

/// <summary>
/// Texto da notificação do sistema.
///
/// O balão do Windows corta título e corpo com poucos caracteres, então a ordem
/// importa: ticker e alvo primeiro (o que o usuário escolheu), preço atual e
/// nome do ativo depois. Estes testes fixam essa ordem e a moeda — um alerta em
/// dólar não pode aparecer com "R$".
/// </summary>
public sealed class AlertNotificationTests
{
    [Fact]
    public void Título_e_corpo_em_reais_seguem_a_ordem_da_notificacao()
    {
        var notification = new AlertNotification(
            "petr4",
            AssetType.Stock,
            "Petrobras PN",
            AlertEvaluator.Above,
            45m,
            46.2m,
            DisplayCurrency.Brl);

        Assert.Equal("PETR4 acima de R$ 45,00", notification.Title);
        Assert.Equal("Agora R$ 46,20 · Petrobras PN", notification.Body);
    }

    [Fact]
    public void Condicao_below_vira_abaixo_de_e_a_moeda_do_alvo_e_respeitada()
    {
        var notification = new AlertNotification(
            "BTC",
            AssetType.Crypto,
            "Bitcoin",
            AlertEvaluator.Below,
            90_000m,
            88_000m,
            DisplayCurrency.Usd);

        Assert.Equal("BTC abaixo de US$ 90.000,00", notification.Title);
        Assert.Equal("Agora US$ 88.000,00 · Bitcoin", notification.Body);
    }

    [Fact]
    public void Nome_do_ativo_longo_e_cortado_para_caber_no_balao()
    {
        var longName = new string('A', 120);

        var notification = new AlertNotification(
            "VALE3",
            AssetType.Stock,
            longName,
            AlertEvaluator.Above,
            61.2m,
            62m,
            DisplayCurrency.Brl);

        Assert.StartsWith("Agora R$ 62,00 · AAAA", notification.Body);
        Assert.EndsWith("…", notification.Body);
        Assert.True(notification.Body.Length < 90);
    }

    [Fact]
    public void Nome_vazio_nao_deixa_separador_sobrando()
    {
        var notification = new AlertNotification(
            "ITUB4",
            AssetType.Stock,
            "   ",
            AlertEvaluator.Above,
            32m,
            33m,
            DisplayCurrency.Brl);

        Assert.Equal("Agora R$ 33,00", notification.Body);
    }
}

using BolsaMonitor.Core.Formatting;
using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Portfolio;

/// <summary>
/// Posição já enriquecida com cotação e resultado.
///
/// Cada posição carrega a sua moeda: ações e FIIs sempre em reais, cripto na
/// preferência do usuário. É por isso que os textos formatados vivem aqui e não
/// em conversores de XAML — um conversor só recebe um decimal e não saberia se
/// deve escrever R$ ou US$.
/// </summary>
public sealed record PositionView(
    Guid Id,
    string Ticker,
    AssetType AssetType,
    string? CryptoId,
    string Name,
    decimal Quantity,
    decimal? AvgPrice,
    decimal Price,
    decimal ChangePercent,
    string? LogoUrl,
    decimal MarketValue,
    decimal Cost,
    decimal? Profit,
    decimal? ProfitPercent,
    decimal? Weight,
    bool HasQuote,
    DisplayCurrency Currency = DisplayCurrency.Brl)
{
    /// <summary>Rótulo do tipo em pt-BR para a tabela.</summary>
    public string AssetTypeLabel => AssetType == AssetType.Crypto ? "Cripto" : "Bolsa";

    public string QuantityText => BrlFormat.Quantity(Quantity);

    public string PriceText => HasQuote ? BrlFormat.Price(Price, Currency) : "—";

    public string MarketValueText => HasQuote ? BrlFormat.Currency(MarketValue, Currency) : "—";

    public string CostText => BrlFormat.Currency(Cost, Currency);

    public string ProfitText => Profit is { } profit ? BrlFormat.SignedCurrency(profit, Currency) : "—";

    public string ProfitPercentText =>
        ProfitPercent is { } percent ? BrlFormat.Percent(percent) : string.Empty;

    public string DistanceText => Weight is { } weight ? BrlFormat.PercentPlain(weight * 100m) : string.Empty;

    public string ChangePercentText => BrlFormat.Percent(ChangePercent);

    public string DetailText => HasQuote
        ? $"{QuantityText} × {PriceText}"
        : "Sem cotação";
}

/// <summary>
/// Resumo de um grupo (B3 ou cripto), sempre na moeda do grupo.
///
/// Nunca somar os dois num único número: juntar reais e dólares seria uma
/// informação falsa. É a mesma regra da web.
/// </summary>
public sealed record GroupSummary(
    AssetType AssetType,
    DisplayCurrency Currency,
    int PositionsCount,
    decimal TotalValue,
    decimal TotalCost,
    decimal TotalProfit,
    decimal? TotalProfitPercent,
    decimal DayChangeValue,
    decimal DayChangePercent)
{
    public static GroupSummary Empty(AssetType assetType, DisplayCurrency currency) =>
        new(assetType, currency, 0, 0m, 0m, 0m, null, 0m, 0m);
}

/// <summary>Totais da carteira, com os dois grupos separados.</summary>
public sealed record PortfolioSummary(
    int PositionsCount,
    int MissingQuotesCount,
    decimal TotalValue,
    decimal TotalCost,
    decimal TotalProfit,
    decimal? TotalProfitPercent,
    decimal DayChangeValue,
    decimal DayChangePercent,
    decimal StockValue,
    decimal CryptoValue)
{
    /// <summary>Patrimônio da B3 — sempre em reais.</summary>
    public GroupSummary Stocks { get; init; } = GroupSummary.Empty(AssetType.Stock, DisplayCurrency.Brl);

    /// <summary>Patrimônio de cripto, na moeda escolhida em Configurações.</summary>
    public GroupSummary Crypto { get; init; } = GroupSummary.Empty(AssetType.Crypto, DisplayCurrency.Brl);

    /// <summary>
    /// Total convertido para reais, usado apenas para comparar os grupos (barra
    /// de alocação). Sem câmbio disponível a cripto entra pelo valor na moeda de
    /// origem — nunca por um câmbio inventado.
    /// </summary>
    public decimal TotalValueBrl { get; init; }

    public decimal StockValueBrl { get; init; }

    public decimal CryptoValueBrl { get; init; }
}

/// <summary>
/// Toda a matemática da carteira, sem I/O — o mesmo comportamento de
/// web/lib/portfolio.ts, para que web e desktop nunca discordem do saldo.
/// </summary>
public static class PortfolioCalculator
{
    /// <summary>
    /// Monta as posições com cotação, custo, lucro e peso.
    /// </summary>
    /// <param name="rows">Linhas da carteira no banco.</param>
    /// <param name="quotes">Cotações por Tipo:TICKER.</param>
    /// <param name="cryptoCurrency">
    /// Moeda da cripto (preferência do usuário). Ações ignoram o parâmetro: a B3
    /// negocia em reais e converter seria exibir um preço que não existe.
    /// </param>
    public static IReadOnlyList<PositionView> Build(
        IEnumerable<PortfolioRow> rows,
        IReadOnlyDictionary<string, Quote> quotes,
        DisplayCurrency cryptoCurrency = DisplayCurrency.Brl)
    {
        var positions = new List<PositionView>();

        foreach (var row in rows)
        {
            var assetType = AssetTypeExtensions.FromDbValue(row.AssetType);
            var key = $"{assetType}:{row.Ticker.ToUpperInvariant()}";
            quotes.TryGetValue(key, out var quote);

            var currency = DisplayCurrencyExtensions.ForAsset(assetType, cryptoCurrency);
            var price = quote?.Price ?? 0m;
            var marketValue = price * row.Quantity;
            var cost = (row.AvgPrice ?? 0m) * row.Quantity;
            var hasAvgPrice = row.AvgPrice.HasValue && row.AvgPrice.Value > 0m;
            var profit = hasAvgPrice ? marketValue - cost : (decimal?)null;
            var profitPercent = hasAvgPrice && cost > 0m ? (profit!.Value / cost) * 100m : (decimal?)null;

            positions.Add(new PositionView(
                row.Id,
                row.Ticker.ToUpperInvariant(),
                assetType,
                row.CryptoId,
                quote?.Name ?? row.Ticker.ToUpperInvariant(),
                row.Quantity,
                row.AvgPrice,
                price,
                quote?.ChangePercent ?? 0m,
                quote?.LogoUrl,
                marketValue,
                cost,
                profit,
                profitPercent,
                null,
                quote is not null,
                currency));
        }

        var total = positions.Sum(position => position.MarketValue);

        return positions
            .Select(position => position with
            {
                Weight = total > 0m ? position.MarketValue / total : null
            })
            .OrderByDescending(position => position.MarketValue)
            .ToList();
    }

    /// <summary>
    /// Resumo da carteira com B3 e cripto separados, cada um na sua moeda.
    /// </summary>
    /// <param name="positions">Posições de <see cref="Build"/>.</param>
    /// <param name="usdBrl">
    /// Câmbio do dia, usado só para a barra de alocação. Nulo mantém a cripto na
    /// moeda de origem — sem taxa não há conversão honesta.
    /// </param>
    public static PortfolioSummary Summarize(
        IReadOnlyList<PositionView> positions,
        decimal? usdBrl = null)
    {
        var stocks = BuildGroup(positions, AssetType.Stock);
        var crypto = BuildGroup(positions, AssetType.Crypto);

        var stockValueBrl = stocks.TotalValue;
        var cryptoValueBrl = crypto.Currency == DisplayCurrency.Usd && usdBrl is > 0m
            ? crypto.TotalValue * usdBrl.Value
            : crypto.TotalValue;

        var totalValue = stockValueBrl + cryptoValueBrl;

        // Custos e lucros só se somam com os dois grupos na mesma moeda. Quando
        // não é o caso, os totais combinados repetem a B3 e a tela usa os grupos.
        var comparable = crypto.PositionsCount == 0 || crypto.Currency == DisplayCurrency.Brl;

        var totalCost = comparable ? stocks.TotalCost + crypto.TotalCost : stocks.TotalCost;
        var totalProfit = comparable ? stocks.TotalProfit + crypto.TotalProfit : stocks.TotalProfit;

        return new PortfolioSummary(
            positions.Count,
            positions.Count(position => !position.HasQuote),
            totalValue,
            totalCost,
            totalProfit,
            totalCost > 0m ? (totalProfit / totalCost) * 100m : null,
            stocks.DayChangeValue + (comparable ? crypto.DayChangeValue : 0m),
            stocks.DayChangePercent,
            stocks.TotalValue,
            crypto.TotalValue)
        {
            Stocks = stocks,
            Crypto = crypto,
            TotalValueBrl = totalValue,
            StockValueBrl = stockValueBrl,
            CryptoValueBrl = cryptoValueBrl
        };
    }

    /// <summary>
    /// Compra adicional do mesmo ativo: soma quantidade e recalcula o preço médio
    /// ponderado. Preço médio desconhecido de qualquer lado vira nulo — inventar
    /// um número aqui produziria lucro falso.
    /// </summary>
    public static (decimal Quantity, decimal? AvgPrice) Merge(
        decimal currentQuantity,
        decimal? currentAvgPrice,
        decimal addedQuantity,
        decimal? addedAvgPrice)
    {
        var quantity = currentQuantity + addedQuantity;

        // Mesma regra de mergeAveragePrice na web: uma compra sem preço não
        // descarta o custo já conhecido, e um histórico sem custo passa a valer
        // o preço da compra nova em vez de diluir para zero.
        if (addedAvgPrice is null)
        {
            return (quantity, currentAvgPrice);
        }

        if (currentAvgPrice is null || currentQuantity <= 0m)
        {
            return (quantity, addedAvgPrice);
        }

        if (quantity <= 0m)
        {
            return (quantity, currentAvgPrice);
        }

        var totalCost = (currentQuantity * currentAvgPrice.Value) + (addedQuantity * addedAvgPrice.Value);

        return (quantity, totalCost / quantity);
    }

    private static GroupSummary BuildGroup(IReadOnlyList<PositionView> positions, AssetType assetType)
    {
        var group = positions.Where(position => position.AssetType == assetType).ToList();

        if (group.Count == 0)
        {
            return GroupSummary.Empty(assetType, DisplayCurrency.Brl);
        }

        var currency = group[0].Currency;
        var totalValue = group.Sum(position => position.MarketValue);
        var totalCost = group.Where(position => position.AvgPrice.HasValue).Sum(position => position.Cost);
        var totalProfit = group.Where(position => position.Profit.HasValue).Sum(position => position.Profit!.Value);

        // Variação do dia com a mesma fórmula da web: o percentual informado pela
        // fonte é relativo ao fechamento anterior, então o preço de ontem é
        // price / (1 + pct/100). Usar price * (1 - pct/100) superestima a alta.
        var dayChangeValue = 0m;
        var previousTotal = 0m;

        foreach (var position in group)
        {
            if (!position.HasQuote)
            {
                continue;
            }

            var divisor = 1m + (position.ChangePercent / 100m);

            if (divisor == 0m)
            {
                continue;
            }

            var previous = position.Price / divisor;

            previousTotal += position.Quantity * previous;
            dayChangeValue += position.Quantity * (position.Price - previous);
        }

        return new GroupSummary(
            assetType,
            currency,
            group.Count,
            totalValue,
            totalCost,
            totalProfit,
            totalCost > 0m ? (totalProfit / totalCost) * 100m : null,
            dayChangeValue,
            previousTotal != 0m ? (dayChangeValue / previousTotal) * 100m : 0m);
    }
}

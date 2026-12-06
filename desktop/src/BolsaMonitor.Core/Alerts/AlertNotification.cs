using BolsaMonitor.Core.Formatting;
using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Alerts;

/// <summary>
/// Um alerta que disparou, no formato que a notificação do Windows precisa.
///
/// Vive no Core (e não no projeto WPF) porque quem descobre o disparo é o motor
/// de alertas, que também roda fora da UI. O texto é montado aqui para o app
/// poder ser testado sem abrir janela: título e corpo são função pura dos
/// campos, formatados com <see cref="BrlFormat"/> na moeda do alvo.
/// </summary>
public sealed record AlertNotification(
    string Ticker,
    AssetType AssetType,
    string AssetName,
    string Condition,
    decimal TargetPrice,
    decimal CurrentPrice,
    DisplayCurrency Currency)
{
    /// <summary>O balão do Windows corta o corpo cedo; nome comprido vira ruído.</summary>
    private const int MaxAssetNameLength = 60;

    /// <summary>`PETR4 acima de R$ 45,00` — o alvo é o que o usuário escolheu.</summary>
    public string Title =>
        $"{Ticker.ToUpperInvariant()} {ConditionLabel} {BrlFormat.Price(TargetPrice, Currency)}";

    /// <summary>`Agora R$ 46,20 · Petrobras PN` — o número que disparou vem primeiro.</summary>
    public string Body
    {
        get
        {
            var price = $"Agora {BrlFormat.Price(CurrentPrice, Currency)}";
            var name = AssetName.Trim();

            if (name.Length == 0)
            {
                return price;
            }

            if (name.Length > MaxAssetNameLength)
            {
                name = name[..MaxAssetNameLength].TrimEnd() + "…";
            }

            return $"{price} · {name}";
        }
    }

    private string ConditionLabel =>
        string.Equals(Condition, AlertEvaluator.Below, StringComparison.OrdinalIgnoreCase)
            ? "abaixo de"
            : "acima de";
}

/// <summary>
/// Mostra a notificação do sistema. Implementado no projeto WPF (o Windows só
/// aceita isso de dentro de um processo com interface), consumido pelo Core.
/// </summary>
public interface IAlertNotifier
{
    void Notify(AlertNotification notification);
}

/// <summary>Implementação vazia: usada em teste e onde não há interface gráfica.</summary>
public sealed class NullAlertNotifier : IAlertNotifier
{
    public static readonly NullAlertNotifier Instance = new();

    private NullAlertNotifier()
    {
    }

    public void Notify(AlertNotification notification)
    {
        // Intencionalmente vazio.
    }
}

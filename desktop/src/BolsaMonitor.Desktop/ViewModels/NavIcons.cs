namespace BolsaMonitor.Desktop.ViewModels;

/// <summary>
/// Traçados dos ícones da navegação lateral, em sintaxe de `Path.Data`.
///
/// Ficam numa classe só (e não espalhados em XAML) porque cada item da
/// navegação leva o seu: com o menu retraído o ícone é a única pista do
/// destino, e com o menu aberto ele acompanha o rótulo. Todos desenham num
/// viewbox 24×24, só contorno, com traço de espessura uniforme — é o que faz a
/// coluna de ícones parecer alinhada de verdade.
/// </summary>
internal static class NavIcons
{
    /// <summary>Quatro quadrantes: as áreas do painel.</summary>
    public const string Dashboard =
        "M4 4h6v6H4z M14 4h6v6h-6z M4 14h6v6H4z M14 14h6v6h-6z";

    /// <summary>Linha de tendência sobre a base da tabela.</summary>
    public const string Market =
        "M3 20h18 M6 16l4.5-5.5L14 13l5-7";

    /// <summary>Carteira fechada, com o fecho à direita.</summary>
    public const string Portfolio =
        "M3 9a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z M3 9V7a2 2 0 0 1 2-2h11 M15 13h2";

    /// <summary>Sino de alerta.</summary>
    public const string Alerts =
        "M12 3a5 5 0 0 1 5 5v4l2 3.5H5L7 12V8a5 5 0 0 1 5-5z M9.5 18.5a2.5 2.5 0 0 0 5 0";

    /// <summary>Dois controles deslizantes: a tela de ajustes.</summary>
    public const string Settings =
        "M3 8h4 M12 8h9 M3 16h8 M15 16h6 M7 5.5h3v5H7z M12 13.5h3v5h-3z";

    /// <summary>Seta para a esquerda: retrair o menu.</summary>
    public const string ChevronLeft = "M14 6l-6 6 6 6";

    /// <summary>Seta para a direita: expandir o menu.</summary>
    public const string ChevronRight = "M10 6l6 6-6 6";

    /// <summary>Porta com seta: sair da conta no menu retraído.</summary>
    public const string SignOut =
        "M15 4h2a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-2 M10 8l-4 4 4 4 M6 12h8";
}

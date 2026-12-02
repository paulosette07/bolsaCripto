using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Desktop.ViewModels;

/// <summary>Item do seletor de tipo de ativo.</summary>
public sealed record AssetTypeOption(AssetType Type, string Label, string Placeholder)
{
    // O ComboBox desenha o item pelo ToString quando não há ItemTemplate.
    public override string ToString() => Label;
}

using System.Text.Json;

namespace BolsaMonitor.Core.Updates;

/// <summary>
/// Traduz o JSON de `releases/latest` do GitHub no que o app usa.
///
/// Puro e sem rede de propósito: o formato da API muda de tempos em tempos, e um
/// campo novo (ou ausente) não pode derrubar a tela de Configurações. Nada aqui
/// lança — JSON estranho resulta em `null` e a tela diz "não foi possível
/// verificar".
/// </summary>
public static class UpdateReleaseParser
{
    private const int MaxNotesLength = 4000;

    public static UpdateRelease? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            if (ReadBool(root, "draft") || ReadBool(root, "prerelease"))
            {
                return null;
            }

            if (!AppVersion.TryParse(ReadString(root, "tag_name"), out var version))
            {
                return null;
            }

            return new UpdateRelease(
                version,
                ReadString(root, "tag_name")!,
                Trim(ReadString(root, "body")),
                ReadString(root, "html_url") ?? string.Empty,
                ReadAssets(root));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static List<UpdateAsset> ReadAssets(JsonElement root)
    {
        var assets = new List<UpdateAsset>();

        if (!root.TryGetProperty("assets", out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return assets;
        }

        foreach (var item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var name = ReadString(item, "name");
            var url = ReadString(item, "browser_download_url");

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(url))
            {
                continue;
            }

            assets.Add(new UpdateAsset(name, url, ReadLong(item, "size")));
        }

        return assets;
    }

    private static string? ReadString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static bool ReadBool(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.True;

    private static long ReadLong(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.TryGetInt64(out var number) ? number : 0;

    private static string Trim(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes))
        {
            return string.Empty;
        }

        var text = notes.Trim();

        return text.Length <= MaxNotesLength ? text : text[..MaxNotesLength].TrimEnd() + "…";
    }
}

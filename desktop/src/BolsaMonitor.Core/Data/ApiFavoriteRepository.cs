using BolsaMonitor.Core.Api;
using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Data;

/// <summary>
/// Favoritos no **modo hospedado**: lista e toggle passam por
/// `/api/app/favorites`, que é quem fala com o Supabase.
///
/// O teto de favoritos é conferido no servidor — o cliente não precisa (nem
/// deve) contar para não estourar: a rota devolve a mensagem pronta quando o
/// limite é atingido, e ela chega à tela como qualquer outra falha.
/// </summary>
public sealed class ApiFavoriteRepository : IFavoriteRepository
{
    private const string ListPath = "/api/app/favorites";
    private const string TogglePath = "/api/app/favorites/toggle";

    private readonly ApiClient _client;

    public ApiFavoriteRepository(ApiClient client)
    {
        _client = client;
    }

    public async Task<IReadOnlyList<FavoriteRow>> ListAsync(CancellationToken cancellationToken = default)
    {
        var json = await _client.GetAsync(ListPath, cancellationToken).ConfigureAwait(false);

        return RowsJson.ParseFavorites(json);
    }

    public async Task<bool> ToggleAsync(AssetRef asset, CancellationToken cancellationToken = default)
    {
        var body = RowsJson.BuildFavoriteToggleBody(asset);
        var json = await _client.PostAsync(TogglePath, body, cancellationToken).ConfigureAwait(false);

        return RowsJson.ParseFavorited(json);
    }
}

using BolsaMonitor.Core.Market;
using BolsaMonitor.Core.Models;

namespace BolsaMonitor.Core.Api;

/// <summary>
/// Dólar servido por `GET /api/fx` — modo hospedado.
///
/// A rota é pública (não exige token): o app mostra a faixa do dólar já na tela
/// de login, antes de existir sessão. O servidor é quem fala com o BCB, então
/// o desktop não precisa saber a URL do Banco Central.
///
/// **Cache curto, de 1 minuto, contado do relógio local.** Antes eram 5 minutos
/// medidos pelo `fetchedAt` do servidor — o mesmo intervalo do timer do rodapé,
/// o que na prática podia devolver a cópia anterior em toda rodada (o servidor
/// tem cache próprio de CDN, então o `fetchedAt` recebido já chegava velho): a
/// faixa ficava congelada. Agora cada rodada de 5 minutos sempre busca de novo, e
/// o cache só protege contra chamadas repetidas dentro do mesmo minuto (login +
/// shell, por exemplo).
/// </summary>
public sealed class ApiUsdRateService : IUsdRateService
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(1);

    private readonly ApiClient _api;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private UsdRateSnapshot? _cached;
    private DateTimeOffset _cachedAt;

    public ApiUsdRateService(ApiClient api)
    {
        _api = api;
    }

    public async Task<UsdRateSnapshot?> GetAsync(CancellationToken cancellationToken = default)
    {
        var cached = ReadCache();

        if (cached is not null)
        {
            return cached;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            cached = ReadCache();

            if (cached is not null)
            {
                return cached;
            }

            var json = await _api.GetPublicAsync("/api/fx", cancellationToken).ConfigureAwait(false);
            var snapshot = ApiJson.ParseFx(json);

            _cached = snapshot;
            _cachedAt = DateTimeOffset.UtcNow;

            return snapshot;
        }
        finally
        {
            _gate.Release();
        }
    }

    private UsdRateSnapshot? ReadCache() =>
        _cached is not null && DateTimeOffset.UtcNow - _cachedAt < CacheLifetime ? _cached : null;
}

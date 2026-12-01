using System.Net;

using BolsaMonitor.Core.Market;

namespace BolsaMonitor.Core.Api;

/// <summary>Resposta crua (status + corpo) de uma chamada HTTP.</summary>
public sealed record TransportResult(HttpStatusCode Status, string Body)
{
    public bool IsSuccess => (int)Status is >= 200 and < 300;
}

/// <summary>
/// Uma chamada HTTP para o servidor do Bolsa Monitor, sem interpretar o corpo.
///
/// Separado de <see cref="ApiClient"/> porque há dois clientes: o de dados (que
/// exige token e renova a sessão no 401) e o de autenticação (que não tem token
/// nenhum para mandar). Os dois compartilham só a parte chata — timeout, falha
/// de rede e leitura do corpo.
///
/// Falha de transporte vira <see cref="MarketDataException"/>; status HTTP não é
/// erro aqui: quem chama decide (401 do login é "senha errada", 401 de uma rota
/// de dados é "renove o token").
/// </summary>
public static class JsonTransport
{
    public static async Task<TransportResult> SendAsync(
        HttpClient httpClient,
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        HttpResponseMessage response;

        try
        {
            response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new MarketDataException("O servidor do Bolsa Monitor demorou demais para responder.", exception);
        }
        catch (HttpRequestException exception)
        {
            throw new MarketDataException(
                "Não foi possível conectar ao servidor do Bolsa Monitor. Verifique sua internet.",
                exception);
        }

        using (response)
        {
            var body = await response.Content
                .ReadAsStringAsync(cancellationToken)
                .ConfigureAwait(false);

            return new TransportResult(response.StatusCode, body);
        }
    }

    /// <summary>Mensagem pronta para a tela a partir do status e do corpo.</summary>
    public static string DescribeFailure(HttpStatusCode status, string body)
    {
        var serverMessage = ApiJson.ReadError(body);

        if (!string.IsNullOrWhiteSpace(serverMessage))
        {
            return serverMessage!;
        }

        return status switch
        {
            HttpStatusCode.Unauthorized =>
                "Sua sessão expirou. Entre novamente para continuar.",
            HttpStatusCode.TooManyRequests =>
                "O servidor limitou as consultas agora. Aguarde alguns segundos.",
            HttpStatusCode.ServiceUnavailable =>
                "O servidor está indisponível agora. Tente novamente em instantes.",
            _ => $"O servidor do Bolsa Monitor respondeu HTTP {(int)status}."
        };
    }
}

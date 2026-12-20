using System.Text.Json;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Utilitário compartilhado pelos clientes HTTP do Blazor para converter respostas <c>ProblemDetails</c> em <see cref="Error"/>.
/// </summary>
internal static class ApiErrorReader
{
    /// <summary>
    /// Lê o corpo JSON de uma resposta HTTP de erro e extrai código, mensagem e <see cref="ErrorType"/>.
    /// </summary>
    /// <param name="response">Resposta HTTP com status de falha.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Instância de <see cref="Error"/> pronta para uso em <see cref="Result"/>.</returns>
    public static async Task<Error> LerErroHttpAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(json))
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                var detail = root.TryGetProperty("detail", out var detailProp) ? detailProp.GetString() : null;
                var code = root.TryGetProperty("errorCode", out var codeProp) ? codeProp.GetString() : null;
                var typeStr = root.TryGetProperty("errorType", out var typeProp) ? typeProp.GetString() : null;

                var errorType = Enum.TryParse<ErrorType>(typeStr, out var parsed)
                    ? parsed
                    : ErrorType.Failure;

                return new Error(
                    code ?? $"Http.{(int)response.StatusCode}",
                    detail ?? "Não foi possível concluir a solicitação.",
                    errorType);
            }
        }
        catch (JsonException)
        {
            // Fallback para erro HTTP genérico quando o corpo não é ProblemDetails JSON.
        }

        return Error.Failure($"Http.{(int)response.StatusCode}", "Erro ao comunicar com a API do VetApp.");
    }
}

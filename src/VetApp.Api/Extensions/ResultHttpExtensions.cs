using VetApp.Shared.Results;

namespace VetApp.Api.Extensions;

/// <summary>
/// Métodos de extensão para traduzir <see cref="Result"/> e <see cref="Result{T}"/> em respostas HTTP padronizadas.
/// </summary>
public static class ResultHttpExtensions
{
    /// <summary>
    /// Converte um <see cref="Result"/> sem valor para HTTP <c>204 No Content</c> em sucesso ou <c>ProblemDetails</c> em falha.
    /// </summary>
    /// <param name="result">Resultado da operação de domínio ou aplicação.</param>
    /// <returns>Resposta HTTP compatível com Minimal APIs.</returns>
    public static IResult ToHttpResult(this Result result) =>
        result.IsSuccess
            ? Results.NoContent()
            : ToProblemDetails(result.Error);

    /// <summary>
    /// Converte um <see cref="Result{T}"/> para HTTP <c>200 OK</c> com o valor em sucesso ou <c>ProblemDetails</c> em falha.
    /// </summary>
    /// <typeparam name="T">Tipo do valor retornado em caso de sucesso.</typeparam>
    /// <param name="result">Resultado da operação de domínio ou aplicação.</param>
    /// <returns>Resposta HTTP compatível com Minimal APIs.</returns>
    public static IResult ToHttpResult<T>(this Result<T> result) =>
        result.IsSuccess
            ? Results.Ok(result.Value)
            : ToProblemDetails(result.Error);

    /// <summary>
    /// Converte um <see cref="Result{T}"/> para HTTP <c>201 Created</c> apontando para <paramref name="uri"/> em sucesso ou <c>ProblemDetails</c> em falha.
    /// </summary>
    /// <typeparam name="T">Tipo do recurso criado.</typeparam>
    /// <param name="result">Resultado da operação de criação.</param>
    /// <param name="uri">URI do recurso recém-criado para o cabeçalho <c>Location</c>.</param>
    /// <returns>Resposta HTTP compatível com Minimal APIs.</returns>
    public static IResult ToCreatedHttpResult<T>(this Result<T> result, string uri) =>
        result.IsSuccess
            ? Results.Created(uri, result.Value)
            : ToProblemDetails(result.Error);

    private static IResult ToProblemDetails(Error error)
    {
        var (statusCode, title) = error.Type switch
        {
            ErrorType.Validation => (StatusCodes.Status400BadRequest, "Requisição inválida"),
            ErrorType.Unauthorized => (StatusCodes.Status401Unauthorized, "Não autenticado"),
            ErrorType.PaymentRequired => (StatusCodes.Status402PaymentRequired, "Plano expirado"),
            ErrorType.Forbidden => (StatusCodes.Status403Forbidden, "Acesso negado"),
            ErrorType.NotFound => (StatusCodes.Status404NotFound, "Recurso não encontrado"),
            ErrorType.Conflict => (StatusCodes.Status409Conflict, "Conflito de estado"),
            _ => (StatusCodes.Status500InternalServerError, "Erro interno")
        };

        return Results.Problem(
            title: title,
            detail: error.Message,
            statusCode: statusCode,
            extensions: new Dictionary<string, object?>
            {
                ["errorCode"] = error.Code,
                ["errorType"] = error.Type.ToString()
            });
    }
}

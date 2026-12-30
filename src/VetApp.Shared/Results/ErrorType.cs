namespace VetApp.Shared.Results;

/// <summary>
/// Classifica a categoria de um erro de domínio ou aplicação para orientar o tratamento e o mapeamento HTTP.
/// </summary>
public enum ErrorType
{
    /// <summary>
    /// Erro de validação de entrada ou regra de negócio (HTTP 400 Bad Request).
    /// </summary>
    Validation = 0,

    /// <summary>
    /// Recurso solicitado não encontrado (HTTP 404 Not Found).
    /// </summary>
    NotFound = 1,

    /// <summary>
    /// Falha de autenticação ou credenciais inválidas (HTTP 401 Unauthorized).
    /// </summary>
    Unauthorized = 2,

    /// <summary>
    /// Usuário autenticado sem permissão para executar a operação (HTTP 403 Forbidden).
    /// </summary>
    Forbidden = 3,

    /// <summary>
    /// Conflito de estado ou violação de unicidade (HTTP 409 Conflict).
    /// </summary>
    Conflict = 4,

    /// <summary>
    /// Falha inesperada ou interna na execução da operação (HTTP 500 Internal Server Error).
    /// </summary>
    Failure = 5,

    /// <summary>
    /// Plano ou período de teste expirado, exigindo ativação/assinatura para operações de escrita (HTTP 402 Payment Required).
    /// </summary>
    PaymentRequired = 6
}

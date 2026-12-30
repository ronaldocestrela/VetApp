namespace VetApp.Shared.Results;

/// <summary>
/// Representa um erro tipado retornado por serviços e casos de uso no padrão <see cref="Result"/>.
/// </summary>
/// <param name="Code">Código único e estável que identifica o erro (ex.: <c>Animal.NaoEncontrado</c>).</param>
/// <param name="Message">Mensagem descritiva voltada ao diagnóstico ou exibição ao cliente.</param>
/// <param name="Type">Categoria semântica do erro utilizada para mapeamento HTTP.</param>
public sealed record Error(string Code, string Message, ErrorType Type)
{
    /// <summary>
    /// Representa a ausência de erro em um resultado bem-sucedido.
    /// </summary>
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.Failure);

    /// <summary>
    /// Cria um erro de validação (<see cref="ErrorType.Validation"/>).
    /// </summary>
    /// <param name="code">Código identificador do erro.</param>
    /// <param name="message">Descrição do problema de validação.</param>
    /// <returns>Instância de <see cref="Error"/> tipada como validação.</returns>
    public static Error Validation(string code, string message) =>
        new(code, message, ErrorType.Validation);

    /// <summary>
    /// Cria um erro de recurso não encontrado (<see cref="ErrorType.NotFound"/>).
    /// </summary>
    /// <param name="code">Código identificador do erro.</param>
    /// <param name="message">Descrição do recurso não localizado.</param>
    /// <returns>Instância de <see cref="Error"/> tipada como não encontrado.</returns>
    public static Error NotFound(string code, string message) =>
        new(code, message, ErrorType.NotFound);

    /// <summary>
    /// Cria um erro de autenticação (<see cref="ErrorType.Unauthorized"/>).
    /// </summary>
    /// <param name="code">Código identificador do erro.</param>
    /// <param name="message">Descrição da falha de autenticação.</param>
    /// <returns>Instância de <see cref="Error"/> tipada como não autorizado.</returns>
    public static Error Unauthorized(string code, string message) =>
        new(code, message, ErrorType.Unauthorized);

    /// <summary>
    /// Cria um erro de permissão negada (<see cref="ErrorType.Forbidden"/>).
    /// </summary>
    /// <param name="code">Código identificador do erro.</param>
    /// <param name="message">Descrição da restrição de acesso.</param>
    /// <returns>Instância de <see cref="Error"/> tipada como proibido.</returns>
    public static Error Forbidden(string code, string message) =>
        new(code, message, ErrorType.Forbidden);

    /// <summary>
    /// Cria um erro de conflito de estado ou unicidade (<see cref="ErrorType.Conflict"/>).
    /// </summary>
    /// <param name="code">Código identificador do erro.</param>
    /// <param name="message">Descrição do conflito encontrado.</param>
    /// <returns>Instância de <see cref="Error"/> tipada como conflito.</returns>
    public static Error Conflict(string code, string message) =>
        new(code, message, ErrorType.Conflict);

    /// <summary>
    /// Cria um erro de falha geral (<see cref="ErrorType.Failure"/>).
    /// </summary>
    /// <param name="code">Código identificador do erro.</param>
    /// <param name="message">Descrição da falha ocorrida.</param>
    /// <returns>Instância de <see cref="Error"/> tipada como falha.</returns>
    public static Error Failure(string code, string message) =>
        new(code, message, ErrorType.Failure);

    /// <summary>
    /// Cria um erro de plano/trial expirado (<see cref="ErrorType.PaymentRequired"/>).
    /// </summary>
    /// <param name="code">Código identificador do erro (ex.: <c>TRIAL_EXPIRED</c>).</param>
    /// <param name="message">Descrição do bloqueio por expiração de plano ou período de teste.</param>
    /// <returns>Instância de <see cref="Error"/> tipada como pagamento requerido.</returns>
    public static Error PaymentRequired(string code, string message) =>
        new(code, message, ErrorType.PaymentRequired);
}

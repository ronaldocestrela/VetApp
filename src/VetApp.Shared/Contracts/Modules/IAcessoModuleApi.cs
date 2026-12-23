using VetApp.Shared.Results;

namespace VetApp.Shared.Contracts.Modules;

/// <summary>
/// Contrato público do módulo <c>Acesso</c> exposto via DI padrão do .NET para validação de permissões
/// concedidas por proprietários a médicos veterinários.
/// </summary>
public interface IAcessoModuleApi
{
    /// <summary>
    /// Verifica se o médico veterinário possui permissão ativa para acessar o animal informado.
    /// </summary>
    /// <param name="veterinarioId">Identificador único do médico veterinário.</param>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> contendo <c>true</c> quando o acesso estiver ativo; caso contrário, <c>false</c>.</returns>
    Task<Result<bool>> VeterinarioPossuiAcessoAsync(
        Guid veterinarioId,
        Guid animalId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifica se o médico veterinário possui permissão ativa com nível de edição total sobre o animal informado.
    /// </summary>
    /// <param name="veterinarioId">Identificador único do médico veterinário.</param>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> contendo <c>true</c> quando o acesso estiver ativo com <c>EdicaoTotal</c>; caso contrário, <c>false</c>.</returns>
    Task<Result<bool>> VeterinarioPossuiPermissaoEdicaoAsync(
        Guid veterinarioId,
        Guid animalId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os identificadores de todos os animais para os quais o médico veterinário possui acesso ativo.
    /// </summary>
    /// <param name="veterinarioId">Identificador único do médico veterinário.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a lista somente leitura de identificadores de animais autorizados.</returns>
    Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAutorizadosAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Concede automaticamente acesso ativo ao médico veterinário para um animal recém-cadastrado por ele
    /// em nome de um proprietário pendente (operação idempotente).
    /// </summary>
    /// <param name="animalId">Identificador único do animal cadastrado.</param>
    /// <param name="proprietarioId">Identificador único do proprietário pendente vinculado ao animal.</param>
    /// <param name="veterinarioId">Identificador único do médico veterinário.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result"/> indicando sucesso da concessão.</returns>
    Task<Result> ConcederAcessoAutomaticoAsync(
        Guid animalId,
        Guid proprietarioId,
        Guid veterinarioId,
        CancellationToken cancellationToken = default);
}

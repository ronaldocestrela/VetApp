using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Results;

namespace VetApp.Shared.Contracts.Modules;

/// <summary>
/// Contrato público do módulo de Identidade exposto via DI padrão do .NET para outros módulos do Monólito Modular.
/// </summary>
public interface IIdentidadeModuleApi
{
    /// <summary>
    /// Obtém os dados resumidos de um usuário cadastrado pelo seu identificador, sem expor o <c>DbContext</c> interno.
    /// </summary>
    /// <param name="userId">Identificador único do usuário.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="UsuarioResumoDto"/> ou <see cref="ErrorType.NotFound"/>.</returns>
    Task<Result<UsuarioResumoDto>> ObterResumoUsuarioAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém em lote os dados resumidos de múltiplos usuários cadastrados pelos seus identificadores.
    /// </summary>
    /// <param name="userIds">Coleção de identificadores únicos de usuários.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> contendo dicionário indexado por <c>UserId</c>.</returns>
    Task<Result<IReadOnlyDictionary<Guid, UsuarioResumoDto>>> ObterResumosUsuariosAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default);
}

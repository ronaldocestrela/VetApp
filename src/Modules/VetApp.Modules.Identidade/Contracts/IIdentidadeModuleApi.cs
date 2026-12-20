using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Results;

namespace VetApp.Modules.Identidade.Contracts;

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
}

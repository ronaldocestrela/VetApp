using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Results;

namespace VetApp.Shared.Contracts.Modules;

/// <summary>
/// Contrato público do módulo <c>Animais</c> exposto via DI padrão do .NET para consulta por outros módulos
/// sem expor entidades internas ou o <c>AnimaisDbContext</c>.
/// </summary>
public interface IAnimaisModuleApi
{
    /// <summary>
    /// Obtém os metadados resumidos de um animal ativo pelo seu identificador.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="AnimalResumoDto"/> ou <see cref="ErrorType.NotFound"/>.</returns>
    Task<Result<AnimalResumoDto>> ObterResumoAnimalAsync(
        Guid animalId,
        CancellationToken cancellationToken = default);
}

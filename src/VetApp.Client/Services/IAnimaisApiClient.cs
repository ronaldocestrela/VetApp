using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Contrato do cliente HTTP de animais utilizado pela interface Blazor e pelo <see cref="OfflineSyncService"/>.
/// </summary>
public interface IAnimaisApiClient
{
    /// <summary>
    /// Cadastra um novo animal pelo veterinário vinculado a um proprietário pendente.
    /// </summary>
    /// <param name="request">Dados do animal e do proprietário pendente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="AnimalDto"/> criado ou erro tipado.</returns>
    Task<Result<AnimalDto>> CriarPeloVeterinarioAsync(
        CriarAnimalPeloVeterinarioRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os proprietários pendentes pré-cadastrados pelo veterinário autenticado.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="ProprietarioPendenteDto"/>.</returns>
    Task<Result<IReadOnlyList<ProprietarioPendenteDto>>> ListarProprietariosPendentesAsync(
        CancellationToken cancellationToken = default);
}

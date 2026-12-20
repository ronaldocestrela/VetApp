using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Api.Services;

/// <summary>
/// Implementação padrão <em>fail-closed</em> de <see cref="IAcessoModuleApi"/> utilizada até a implementação
/// do módulo <c>Acesso</c> na Fase 4, garantindo que nenhum veterinário acesse animais sem autorização explícita.
/// </summary>
public sealed class DenyAllAcessoModuleApi : IAcessoModuleApi
{
    /// <inheritdoc />
    public Task<Result<bool>> VeterinarioPossuiAcessoAsync(
        Guid veterinarioId,
        Guid animalId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Success(false));

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAutorizadosAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Success<IReadOnlyList<Guid>>([]));
}

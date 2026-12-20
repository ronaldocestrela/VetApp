using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Animais.Data;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Modules.Animais.Contracts;

/// <summary>
/// Implementação do contrato público <see cref="IAnimaisModuleApi"/> para consumo por outros módulos via DI.
/// </summary>
public sealed class AnimaisModuleApi : IAnimaisModuleApi
{
    private readonly AnimaisDbContext _dbContext;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AnimaisModuleApi"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo de Animais.</param>
    public AnimaisModuleApi(AnimaisDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public async Task<Result<AnimalResumoDto>> ObterResumoAnimalAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var resumo = await _dbContext.Animais
            .AsNoTracking()
            .Where(a => a.Id == animalId && a.Ativo)
            .Select(a => new AnimalResumoDto(
                a.Id,
                a.ProprietarioId,
                a.Nome,
                a.Especie,
                a.Raca,
                a.Ativo))
            .FirstOrDefaultAsync(cancellationToken);

        return resumo is null
            ? Result.Failure<AnimalResumoDto>(Error.NotFound("Animais.NaoEncontrado", "Animal não encontrado."))
            : Result.Success(resumo);
    }
}

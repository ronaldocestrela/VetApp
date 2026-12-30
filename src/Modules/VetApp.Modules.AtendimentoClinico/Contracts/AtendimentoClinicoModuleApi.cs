using Microsoft.EntityFrameworkCore;
using VetApp.Modules.AtendimentoClinico.Data;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Modules.AtendimentoClinico.Contracts;

/// <summary>
/// Implementação do contrato público <see cref="IAtendimentoClinicoModuleApi"/> consumido por outros módulos via DI,
/// sem expor o <see cref="AtendimentoClinicoDbContext"/> ou entidades internas do módulo.
/// </summary>
public sealed class AtendimentoClinicoModuleApi : IAtendimentoClinicoModuleApi
{
    private readonly AtendimentoClinicoDbContext _dbContext;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AtendimentoClinicoModuleApi"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo de Atendimento Clínico.</param>
    public AtendimentoClinicoModuleApi(AtendimentoClinicoDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyDictionary<Guid, DateTime>>> ObterUltimosAtendimentosPorAnimaisAsync(
        IReadOnlyCollection<Guid> animalIds,
        CancellationToken cancellationToken = default)
    {
        if (animalIds.Count == 0)
        {
            return Result.Success<IReadOnlyDictionary<Guid, DateTime>>(new Dictionary<Guid, DateTime>());
        }

        var idsDistintos = animalIds.Distinct().ToArray();

        var ultimos = await _dbContext.AtendimentosClinicos
            .AsNoTracking()
            .Where(a => idsDistintos.Contains(a.AnimalId))
            .GroupBy(a => a.AnimalId)
            .Select(g => new
            {
                AnimalId = g.Key,
                UltimoAtendimentoUtc = g.Max(a => a.DataAtendimentoUtc)
            })
            .ToListAsync(cancellationToken);

        var dicionario = ultimos.ToDictionary(x => x.AnimalId, x => x.UltimoAtendimentoUtc);
        return Result.Success<IReadOnlyDictionary<Guid, DateTime>>(dicionario);
    }

    /// <inheritdoc />
    public async Task<Result<AtendimentoResumoModuloDto>> ObterResumoAtendimentoAsync(
        Guid atendimentoId,
        CancellationToken cancellationToken = default)
    {
        var atendimento = await _dbContext.AtendimentosClinicos
            .AsNoTracking()
            .Where(a => a.Id == atendimentoId)
            .Select(a => new AtendimentoResumoModuloDto(a.Id, a.AnimalId, a.VeterinarioId))
            .FirstOrDefaultAsync(cancellationToken);

        if (atendimento is null)
        {
            return Result.Failure<AtendimentoResumoModuloDto>(Error.NotFound(
                "AtendimentoClinico.NaoEncontrado",
                "Atendimento clínico não encontrado."));
        }

        return Result.Success(atendimento);
    }
}

using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Manejo.Data;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Modules.Manejo.Contracts;

/// <summary>
/// Implementação do contrato público <see cref="IManejoModuleApi"/> para consumo por outros módulos via DI,
/// sem expor o <see cref="ManejoDbContext"/> ou entidades internas do módulo.
/// </summary>
public sealed class ManejoModuleApi : IManejoModuleApi
{
    private readonly ManejoDbContext _dbContext;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="ManejoModuleApi"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo Manejo.</param>
    public ManejoModuleApi(ManejoDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAtivosDoLoteAsync(
        Guid loteId,
        CancellationToken cancellationToken = default)
    {
        var loteExiste = await _dbContext.Lotes
            .AsNoTracking()
            .AnyAsync(l => l.Id == loteId && l.Ativo, cancellationToken);

        if (!loteExiste)
        {
            return Result.Failure<IReadOnlyList<Guid>>(Error.NotFound(
                "Manejo.LoteNaoEncontrado",
                "Lote não encontrado."));
        }

        IReadOnlyList<Guid> ids = await _dbContext.LotesAnimais
            .AsNoTracking()
            .Where(la => la.LoteId == loteId && la.DataSaidaUtc == null)
            .Select(la => la.AnimalId)
            .ToListAsync(cancellationToken);

        return Result.Success(ids);
    }

    /// <inheritdoc />
    public async Task<Result<int>> ContarAnimaisAtivosDoLoteAsync(
        Guid loteId,
        CancellationToken cancellationToken = default)
    {
        var loteExiste = await _dbContext.Lotes
            .AsNoTracking()
            .AnyAsync(l => l.Id == loteId && l.Ativo, cancellationToken);

        if (!loteExiste)
        {
            return Result.Failure<int>(Error.NotFound(
                "Manejo.LoteNaoEncontrado",
                "Lote não encontrado."));
        }

        var total = await _dbContext.LotesAnimais
            .AsNoTracking()
            .CountAsync(la => la.LoteId == loteId && la.DataSaidaUtc == null, cancellationToken);

        return Result.Success(total);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<Guid>>> ListarLotesAtivosDoAnimalAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Guid> loteIds = await _dbContext.LotesAnimais
            .AsNoTracking()
            .Where(la => la.AnimalId == animalId && la.DataSaidaUtc == null)
            .Join(
                _dbContext.Lotes.AsNoTracking().Where(l => l.Ativo),
                la => la.LoteId,
                l => l.Id,
                (la, _) => la.LoteId)
            .Distinct()
            .ToListAsync(cancellationToken);

        return Result.Success(loteIds);
    }

    /// <inheritdoc />
    public async Task<Result<LoteResumoModuloDto>> ObterResumoLoteAsync(
        Guid loteId,
        CancellationToken cancellationToken = default)
    {
        var lote = await _dbContext.Lotes
            .AsNoTracking()
            .Where(l => l.Id == loteId && l.Ativo)
            .Select(l => new { l.Id, l.ProprietarioId, l.Nome, l.Ativo })
            .FirstOrDefaultAsync(cancellationToken);

        if (lote is null)
        {
            return Result.Failure<LoteResumoModuloDto>(Error.NotFound(
                "Manejo.LoteNaoEncontrado",
                "Lote não encontrado."));
        }

        var totalAnimaisAtivos = await _dbContext.LotesAnimais
            .AsNoTracking()
            .CountAsync(la => la.LoteId == loteId && la.DataSaidaUtc == null, cancellationToken);

        return Result.Success(new LoteResumoModuloDto(
            Id: lote.Id,
            ProprietarioId: lote.ProprietarioId,
            Nome: lote.Nome,
            Ativo: lote.Ativo,
            TotalAnimaisAtivos: totalAnimaisAtivos));
    }
}

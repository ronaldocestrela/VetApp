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
                a.Ativo,
                a.CadastradoPorVeterinarioId,
                a.IdadeMeses,
                a.PesoKg))
            .FirstOrDefaultAsync(cancellationToken);

        return resumo is null
            ? Result.Failure<AnimalResumoDto>(Error.NotFound("Animais.NaoEncontrado", "Animal não encontrado."))
            : Result.Success(resumo);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisAsync(
        IReadOnlyCollection<Guid> animalIds,
        CancellationToken cancellationToken = default)
    {
        if (animalIds.Count == 0)
        {
            return Result.Success<IReadOnlyList<AnimalResumoDto>>([]);
        }

        var idsDistintos = animalIds.Distinct().ToArray();

        IReadOnlyList<AnimalResumoDto> resumos = await _dbContext.Animais
            .AsNoTracking()
            .Where(a => idsDistintos.Contains(a.Id) && a.Ativo)
            .OrderBy(a => a.Nome)
            .Select(a => new AnimalResumoDto(
                a.Id,
                a.ProprietarioId,
                a.Nome,
                a.Especie,
                a.Raca,
                a.Ativo,
                a.CadastradoPorVeterinarioId,
                a.IdadeMeses,
                a.PesoKg))
            .ToListAsync(cancellationToken);

        return Result.Success(resumos);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<AnimalResumoDto>>> ListarResumosAnimaisPorProprietarioAsync(
        Guid proprietarioId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<AnimalResumoDto> resumos = await _dbContext.Animais
            .AsNoTracking()
            .Where(a => a.ProprietarioId == proprietarioId && a.Ativo)
            .OrderBy(a => a.Nome)
            .Select(a => new AnimalResumoDto(
                a.Id,
                a.ProprietarioId,
                a.Nome,
                a.Especie,
                a.Raca,
                a.Ativo,
                a.CadastradoPorVeterinarioId,
                a.IdadeMeses,
                a.PesoKg))
            .ToListAsync(cancellationToken);

        return Result.Success(resumos);
    }

    /// <inheritdoc />
    public async Task<Result<int>> AtualizarPesosEmLoteAsync(
        IReadOnlyDictionary<Guid, decimal> pesosPorAnimalId,
        CancellationToken cancellationToken = default)
    {
        if (pesosPorAnimalId.Count == 0)
        {
            return Result.Success(0);
        }

        if (pesosPorAnimalId.Values.Any(p => p <= 0m))
        {
            return Result.Failure<int>(Error.Validation(
                "Animais.PesoInvalido",
                "Todos os pesos informados para atualização devem ser maiores que zero."));
        }

        var ids = pesosPorAnimalId.Keys.ToArray();
        var animais = await _dbContext.Animais
            .Where(a => ids.Contains(a.Id) && a.Ativo)
            .ToListAsync(cancellationToken);

        var agoraUtc = DateTime.UtcNow;
        foreach (var animal in animais)
        {
            if (pesosPorAnimalId.TryGetValue(animal.Id, out var novoPeso))
            {
                animal.PesoKg = novoPeso;
                animal.DataAtualizacaoUtc = agoraUtc;
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success(animais.Count);
    }

    /// <inheritdoc />
    public async Task<Result> VincularFiliacaoCriaAsync(
        Guid animalCriaId,
        Guid maeId,
        Guid? paiId,
        CancellationToken cancellationToken = default)
    {
        if (animalCriaId == Guid.Empty || maeId == Guid.Empty)
        {
            return Result.Failure(Error.Validation(
                "Animais.FiliacaoInvalida",
                "Identificadores da cria e da mãe são obrigatórios."));
        }

        if (animalCriaId == maeId || (paiId.HasValue && (animalCriaId == paiId.Value || paiId.Value == maeId)))
        {
            return Result.Failure(Error.Validation(
                "Animais.CicloGenealogico",
                "A filiação informada cria uma referência circular inválida."));
        }

        var cria = await _dbContext.Animais
            .FirstOrDefaultAsync(a => a.Id == animalCriaId && a.Ativo, cancellationToken);

        if (cria is null)
        {
            return Result.Failure(Error.NotFound("Animais.NaoEncontrado", "Animal cria não encontrado."));
        }

        var maeExiste = await _dbContext.Animais
            .AnyAsync(a => a.Id == maeId && a.Ativo, cancellationToken);

        if (!maeExiste)
        {
            return Result.Failure(Error.NotFound("Animais.MaeNaoEncontrada", "Animal mãe não encontrado."));
        }

        if (paiId.HasValue)
        {
            var paiExiste = await _dbContext.Animais
                .AnyAsync(a => a.Id == paiId.Value && a.Ativo, cancellationToken);

            if (!paiExiste)
            {
                return Result.Failure(Error.NotFound("Animais.PaiNaoEncontrado", "Animal pai não encontrado."));
            }
        }

        var alterado = false;
        if (!cria.MaeId.HasValue)
        {
            cria.MaeId = maeId;
            alterado = true;
        }

        if (paiId.HasValue && !cria.PaiId.HasValue)
        {
            cria.PaiId = paiId;
            alterado = true;
        }

        if (alterado)
        {
            cria.DataAtualizacaoUtc = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }
}

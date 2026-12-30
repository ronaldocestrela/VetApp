using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Acesso.Data;
using VetApp.Modules.Acesso.Data.Entities;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Modules.Acesso.Contracts;

/// <summary>
/// Implementação do contrato público <see cref="IAcessoModuleApi"/> exposto via DI para validação de permissões
/// de médicos veterinários por outros módulos do Monólito Modular.
/// </summary>
public sealed class AcessoModuleApi : IAcessoModuleApi
{
    private readonly AcessoDbContext _dbContext;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AcessoModuleApi"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo de Acesso.</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    public AcessoModuleApi(AcessoDbContext dbContext, TimeProvider? timeProvider = null)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public async Task<Result<bool>> VeterinarioPossuiAcessoAsync(
        Guid veterinarioId,
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var possuiAcesso = await _dbContext.AcessosVeterinarios
            .AsNoTracking()
            .AnyAsync(
                a => a.VeterinarioId == veterinarioId && a.AnimalId == animalId && a.Ativo,
                cancellationToken);

        return Result.Success(possuiAcesso);
    }

    /// <inheritdoc />
    public async Task<Result<bool>> VeterinarioPossuiPermissaoEdicaoAsync(
        Guid veterinarioId,
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var possuiPermissaoEdicao = await _dbContext.AcessosVeterinarios
            .AsNoTracking()
            .AnyAsync(
                a => a.VeterinarioId == veterinarioId
                     && a.AnimalId == animalId
                     && a.Ativo
                     && a.NivelPermissao == NivelPermissaoAcesso.EdicaoTotal,
                cancellationToken);

        return Result.Success(possuiPermissaoEdicao);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<Guid>>> ListarAnimaisAutorizadosAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Guid> ids = await _dbContext.AcessosVeterinarios
            .AsNoTracking()
            .Where(a => a.VeterinarioId == veterinarioId && a.Ativo)
            .Select(a => a.AnimalId)
            .Distinct()
            .ToListAsync(cancellationToken);

        return Result.Success(ids);
    }

    /// <inheritdoc />
    public async Task<Result> ConcederAcessoAutomaticoAsync(
        Guid animalId,
        Guid proprietarioId,
        Guid veterinarioId,
        CancellationToken cancellationToken = default)
    {
        var jaExiste = await _dbContext.AcessosVeterinarios
            .AnyAsync(
                a => a.AnimalId == animalId && a.VeterinarioId == veterinarioId && a.Ativo,
                cancellationToken);

        if (jaExiste)
        {
            return Result.Success();
        }

        var acesso = new AcessoVeterinario
        {
            Id = Guid.NewGuid(),
            AnimalId = animalId,
            ProprietarioId = proprietarioId,
            VeterinarioId = veterinarioId,
            NivelPermissao = NivelPermissaoAcesso.EdicaoTotal,
            DataConcessaoUtc = _timeProvider.GetUtcNow().UtcDateTime,
            Ativo = true
        };

        _dbContext.AcessosVeterinarios.Add(acesso);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

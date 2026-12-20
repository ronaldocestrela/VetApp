using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Animais.Data;
using VetApp.Modules.Animais.Data.Entities;
using VetApp.Modules.Animais.Validation;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Modules.Animais.Services;

/// <summary>
/// Implementação do serviço de domínio e aplicação do módulo <c>Animais</c>.
/// </summary>
public sealed class AnimaisService : IAnimaisService
{
    private readonly AnimaisDbContext _dbContext;
    private readonly IAcessoModuleApi _acessoModuleApi;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AnimaisService"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo de Animais.</param>
    /// <param name="acessoModuleApi">Contrato público de permissões de acesso de veterinários.</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    public AnimaisService(
        AnimaisDbContext dbContext,
        IAcessoModuleApi acessoModuleApi,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _acessoModuleApi = acessoModuleApi;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public async Task<Result<AnimalDto>> CriarAnimalAsync(
        Guid proprietarioId,
        CriarAnimalRequest request,
        CancellationToken cancellationToken = default)
    {
        var validacao = AnimaisValidacoes.ValidarDadosAnimal(
            request.Nome,
            request.Especie,
            request.Raca,
            request.IdadeMeses,
            request.TamanhoCm,
            request.PesoKg,
            request.Alimentacao,
            request.AmbienteVive);

        if (validacao.IsFailure)
        {
            return Result.Failure<AnimalDto>(validacao.Error);
        }

        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var animal = new Animal
        {
            Id = Guid.NewGuid(),
            ProprietarioId = proprietarioId,
            Nome = request.Nome.Trim(),
            Especie = request.Especie,
            Raca = NormalizarOpcional(request.Raca),
            IdadeMeses = request.IdadeMeses,
            TamanhoCm = request.TamanhoCm,
            PesoKg = request.PesoKg,
            Alimentacao = NormalizarOpcional(request.Alimentacao),
            AmbienteVive = NormalizarOpcional(request.AmbienteVive),
            Ativo = true,
            DataCadastroUtc = agoraUtc,
            DataAtualizacaoUtc = agoraUtc
        };

        _dbContext.Animais.Add(animal);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(MapearDto(animal));
    }

    /// <inheritdoc />
    public async Task<Result<AnimalDto>> AtualizarAnimalAsync(
        Guid animalId,
        Guid proprietarioId,
        AtualizarAnimalRequest request,
        CancellationToken cancellationToken = default)
    {
        var validacao = AnimaisValidacoes.ValidarDadosAnimal(
            request.Nome,
            request.Especie,
            request.Raca,
            request.IdadeMeses,
            request.TamanhoCm,
            request.PesoKg,
            request.Alimentacao,
            request.AmbienteVive);

        if (validacao.IsFailure)
        {
            return Result.Failure<AnimalDto>(validacao.Error);
        }

        var animal = await _dbContext.Animais
            .FirstOrDefaultAsync(a => a.Id == animalId && a.Ativo, cancellationToken);

        if (animal is null)
        {
            return Result.Failure<AnimalDto>(
                Error.NotFound("Animais.NaoEncontrado", "Animal não encontrado."));
        }

        // Isolamento estrito: somente o proprietário dono pode editar os dados cadastrais do animal.
        if (animal.ProprietarioId != proprietarioId)
        {
            return Result.Failure<AnimalDto>(
                Error.Forbidden("Animais.AcessoNegado", "Você não tem permissão para alterar este animal."));
        }

        animal.Nome = request.Nome.Trim();
        animal.Especie = request.Especie;
        animal.Raca = NormalizarOpcional(request.Raca);
        animal.IdadeMeses = request.IdadeMeses;
        animal.TamanhoCm = request.TamanhoCm;
        animal.PesoKg = request.PesoKg;
        animal.Alimentacao = NormalizarOpcional(request.Alimentacao);
        animal.AmbienteVive = NormalizarOpcional(request.AmbienteVive);
        animal.DataAtualizacaoUtc = _timeProvider.GetUtcNow().UtcDateTime;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(MapearDto(animal));
    }

    /// <inheritdoc />
    public async Task<Result> InativarAnimalAsync(
        Guid animalId,
        Guid proprietarioId,
        CancellationToken cancellationToken = default)
    {
        var animal = await _dbContext.Animais
            .FirstOrDefaultAsync(a => a.Id == animalId && a.Ativo, cancellationToken);

        if (animal is null)
        {
            return Result.Failure(
                Error.NotFound("Animais.NaoEncontrado", "Animal não encontrado."));
        }

        if (animal.ProprietarioId != proprietarioId)
        {
            return Result.Failure(
                Error.Forbidden("Animais.AcessoNegado", "Você não tem permissão para inativar este animal."));
        }

        animal.Ativo = false;
        animal.DataAtualizacaoUtc = _timeProvider.GetUtcNow().UtcDateTime;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<AnimalDto>> ObterPorIdAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var animal = await _dbContext.Animais
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == animalId && a.Ativo, cancellationToken);

        if (animal is null)
        {
            return Result.Failure<AnimalDto>(
                Error.NotFound("Animais.NaoEncontrado", "Animal não encontrado."));
        }

        if (string.Equals(role, VetAppRoles.Proprietario, StringComparison.Ordinal))
        {
            if (animal.ProprietarioId != usuarioId)
            {
                return Result.Failure<AnimalDto>(
                    Error.Forbidden("Animais.AcessoNegado", "Você não tem permissão para visualizar este animal."));
            }

            return Result.Success(MapearDto(animal));
        }

        if (string.Equals(role, VetAppRoles.Veterinario, StringComparison.Ordinal))
        {
            var acessoResult = await _acessoModuleApi.VeterinarioPossuiAcessoAsync(usuarioId, animalId, cancellationToken);
            if (acessoResult.IsFailure)
            {
                return Result.Failure<AnimalDto>(acessoResult.Error);
            }

            if (!acessoResult.Value)
            {
                return Result.Failure<AnimalDto>(
                    Error.Forbidden("Animais.AcessoNegado", "Você não possui autorização ativa para visualizar este animal."));
            }

            return Result.Success(MapearDto(animal));
        }

        return Result.Failure<AnimalDto>(
            Error.Forbidden("Animais.AcessoNegado", "Perfil sem permissão para acessar dados do animal."));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<AnimalDto>>> ListarPorProprietarioAsync(
        Guid proprietarioId,
        EspecieAnimal? especie = null,
        string? busca = null,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Animais
            .AsNoTracking()
            .Where(a => a.ProprietarioId == proprietarioId && a.Ativo);

        if (especie.HasValue)
        {
            query = query.Where(a => a.Especie == especie.Value);
        }

        var animais = await query
            .OrderBy(a => a.Nome)
            .ToListAsync(cancellationToken);

        // Filtragem case-insensitive em memória sobre a lista do proprietário para compatibilidade uniforme entre SQL Server e SQLite.
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim();
            animais = animais
                .Where(a => a.Nome.Contains(termo, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        IReadOnlyList<AnimalDto> dtos = animais.Select(MapearDto).ToList();
        return Result.Success(dtos);
    }

    private static string? NormalizarOpcional(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    private static AnimalDto MapearDto(Animal animal) =>
        new(
            Id: animal.Id,
            ProprietarioId: animal.ProprietarioId,
            Nome: animal.Nome,
            Especie: animal.Especie,
            Raca: animal.Raca,
            IdadeMeses: animal.IdadeMeses,
            TamanhoCm: animal.TamanhoCm,
            PesoKg: animal.PesoKg,
            Alimentacao: animal.Alimentacao,
            AmbienteVive: animal.AmbienteVive,
            Ativo: animal.Ativo,
            DataCadastroUtc: animal.DataCadastroUtc,
            DataAtualizacaoUtc: animal.DataAtualizacaoUtc);
}

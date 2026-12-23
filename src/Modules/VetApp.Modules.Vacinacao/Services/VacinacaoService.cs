using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Vacinacao.Data;
using VetApp.Modules.Vacinacao.Data.Entities;
using VetApp.Modules.Vacinacao.Validation;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Shared.Results;

namespace VetApp.Modules.Vacinacao.Services;

/// <summary>
/// Implementação do serviço de aplicação do módulo <c>Vacinacao</c>,
/// comunicando-se exclusivamente por contratos públicos (<see cref="IAnimaisModuleApi"/> e <see cref="IAcessoModuleApi"/>).
/// </summary>
public sealed class VacinacaoService : IVacinacaoService
{
    private readonly VacinacaoDbContext _dbContext;
    private readonly IAnimaisModuleApi _animaisModuleApi;
    private readonly IAcessoModuleApi _acessoModuleApi;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="VacinacaoService"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo de Vacinação.</param>
    /// <param name="animaisModuleApi">Contrato público do módulo de Animais.</param>
    /// <param name="acessoModuleApi">Contrato público do módulo de Acesso.</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    public VacinacaoService(
        VacinacaoDbContext dbContext,
        IAnimaisModuleApi animaisModuleApi,
        IAcessoModuleApi acessoModuleApi,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _animaisModuleApi = animaisModuleApi;
        _acessoModuleApi = acessoModuleApi;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public async Task<Result<RegistroVacinaDto>> RegistrarAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CriarRegistroVacinaRequest request,
        CancellationToken cancellationToken = default)
    {
        var autorizacao = await ValidarAcessoAoAnimalAsync(animalId, usuarioId, role, exigirEdicao: true, cancellationToken);
        if (autorizacao.IsFailure)
        {
            return Result.Failure<RegistroVacinaDto>(autorizacao.Error);
        }

        var hoje = ObterDataHojeUtc();

        // Resolução idempotente para sincronização offline: se o mesmo ClientRequestId já foi gravado para este animal, retorna o registro existente.
        if (request.ClientRequestId.HasValue && request.ClientRequestId.Value != Guid.Empty)
        {
            var existente = await _dbContext.RegistrosVacinasVermifugos
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    r => r.AnimalId == animalId && r.ClientRequestId == request.ClientRequestId.Value,
                    cancellationToken);

            if (existente is not null)
            {
                return Result.Success(MapearDto(existente, hoje));
            }
        }

        var validacao = VacinacaoValidacoes.ValidarRegistro(
            request.Tipo,
            request.NomeProduto,
            request.DataAplicacao,
            request.ProximaDose,
            request.Observacoes,
            hoje);

        if (validacao.IsFailure)
        {
            return Result.Failure<RegistroVacinaDto>(validacao.Error);
        }

        var registro = new RegistroVacinaVermifugo
        {
            Id = Guid.NewGuid(),
            AnimalId = animalId,
            Tipo = request.Tipo,
            NomeProduto = request.NomeProduto.Trim(),
            DataAplicacao = request.DataAplicacao,
            ProximaDose = request.ProximaDose,
            Observacoes = string.IsNullOrWhiteSpace(request.Observacoes) ? null : request.Observacoes.Trim(),
            RegistradoPorUserId = usuarioId,
            DataCadastroUtc = _timeProvider.GetUtcNow().UtcDateTime,
            ClientRequestId = request.ClientRequestId is { } cid && cid != Guid.Empty ? cid : null
        };

        _dbContext.RegistrosVacinasVermifugos.Add(registro);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(MapearDto(registro, hoje));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<RegistroVacinaDto>>> ListarPorAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var autorizacao = await ValidarAcessoAoAnimalAsync(animalId, usuarioId, role, exigirEdicao: false, cancellationToken);
        if (autorizacao.IsFailure)
        {
            return Result.Failure<IReadOnlyList<RegistroVacinaDto>>(autorizacao.Error);
        }

        var hoje = ObterDataHojeUtc();
        var registros = await _dbContext.RegistrosVacinasVermifugos
            .AsNoTracking()
            .Where(r => r.AnimalId == animalId)
            .OrderByDescending(r => r.DataAplicacao)
            .ThenByDescending(r => r.DataCadastroUtc)
            .ToListAsync(cancellationToken);

        IReadOnlyList<RegistroVacinaDto> dtos = registros
            .Select(r => MapearDto(r, hoje))
            .ToList();

        return Result.Success(dtos);
    }

    /// <inheritdoc />
    public async Task<Result<RegistroVacinaDto>> AtualizarAsync(
        Guid animalId,
        Guid registroId,
        Guid usuarioId,
        string role,
        AtualizarRegistroVacinaRequest request,
        CancellationToken cancellationToken = default)
    {
        var autorizacao = await ValidarAcessoAoAnimalAsync(animalId, usuarioId, role, exigirEdicao: true, cancellationToken);
        if (autorizacao.IsFailure)
        {
            return Result.Failure<RegistroVacinaDto>(autorizacao.Error);
        }

        var registro = await _dbContext.RegistrosVacinasVermifugos
            .FirstOrDefaultAsync(r => r.Id == registroId && r.AnimalId == animalId, cancellationToken);

        if (registro is null)
        {
            return Result.Failure<RegistroVacinaDto>(
                Error.NotFound("Vacinacao.RegistroNaoEncontrado", "Registro de vacinação não encontrado."));
        }

        // Somente o proprietário dono do animal ou o próprio autor do lançamento pode alterar o registro.
        if (autorizacao.Value.ProprietarioId != usuarioId && registro.RegistradoPorUserId != usuarioId)
        {
            return Result.Failure<RegistroVacinaDto>(
                Error.Forbidden("Vacinacao.AcessoNegado", "Você não tem permissão para alterar este registro sanitário."));
        }

        var hoje = ObterDataHojeUtc();
        var validacao = VacinacaoValidacoes.ValidarRegistro(
            request.Tipo,
            request.NomeProduto,
            request.DataAplicacao,
            request.ProximaDose,
            request.Observacoes,
            hoje);

        if (validacao.IsFailure)
        {
            return Result.Failure<RegistroVacinaDto>(validacao.Error);
        }

        registro.Tipo = request.Tipo;
        registro.NomeProduto = request.NomeProduto.Trim();
        registro.DataAplicacao = request.DataAplicacao;
        registro.ProximaDose = request.ProximaDose;
        registro.Observacoes = string.IsNullOrWhiteSpace(request.Observacoes) ? null : request.Observacoes.Trim();

        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(MapearDto(registro, hoje));
    }

    /// <inheritdoc />
    public async Task<Result> ExcluirAsync(
        Guid animalId,
        Guid registroId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var autorizacao = await ValidarAcessoAoAnimalAsync(animalId, usuarioId, role, exigirEdicao: true, cancellationToken);
        if (autorizacao.IsFailure)
        {
            return Result.Failure(autorizacao.Error);
        }

        var registro = await _dbContext.RegistrosVacinasVermifugos
            .FirstOrDefaultAsync(r => r.Id == registroId && r.AnimalId == animalId, cancellationToken);

        if (registro is null)
        {
            return Result.Failure(
                Error.NotFound("Vacinacao.RegistroNaoEncontrado", "Registro de vacinação não encontrado."));
        }

        if (autorizacao.Value.ProprietarioId != usuarioId && registro.RegistradoPorUserId != usuarioId)
        {
            return Result.Failure(
                Error.Forbidden("Vacinacao.AcessoNegado", "Você não tem permissão para excluir este registro sanitário."));
        }

        _dbContext.RegistrosVacinasVermifugos.Remove(registro);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    private async Task<Result<AnimalResumoDto>> ValidarAcessoAoAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        bool exigirEdicao,
        CancellationToken cancellationToken)
    {
        var animalResult = await _animaisModuleApi.ObterResumoAnimalAsync(animalId, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<AnimalResumoDto>(animalResult.Error);
        }

        var animal = animalResult.Value;
        if (string.Equals(role, VetAppRoles.Proprietario, StringComparison.Ordinal))
        {
            if (animal.ProprietarioId != usuarioId)
            {
                return Result.Failure<AnimalResumoDto>(
                    Error.Forbidden("Vacinacao.AcessoNegado", "Você não tem permissão para acessar o cartão sanitário deste animal."));
            }

            return Result.Success(animal);
        }

        if (string.Equals(role, VetAppRoles.Veterinario, StringComparison.Ordinal))
        {
            var acessoResult = exigirEdicao
                ? await _acessoModuleApi.VeterinarioPossuiPermissaoEdicaoAsync(usuarioId, animalId, cancellationToken)
                : await _acessoModuleApi.VeterinarioPossuiAcessoAsync(usuarioId, animalId, cancellationToken);

            if (acessoResult.IsFailure)
            {
                return Result.Failure<AnimalResumoDto>(acessoResult.Error);
            }

            if (!acessoResult.Value)
            {
                var mensagem = exigirEdicao
                    ? "Você não possui permissão de edição total ativa para alterar o cartão sanitário deste animal."
                    : "Você não possui autorização ativa para acessar o cartão sanitário deste animal.";

                return Result.Failure<AnimalResumoDto>(Error.Forbidden("Vacinacao.AcessoNegado", mensagem));
            }

            return Result.Success(animal);
        }

        return Result.Failure<AnimalResumoDto>(
            Error.Forbidden("Vacinacao.AcessoNegado", "Perfil sem permissão para acessar o cartão sanitário."));
    }

    private DateOnly ObterDataHojeUtc() => DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);

    private static RegistroVacinaDto MapearDto(RegistroVacinaVermifugo registro, DateOnly hoje)
    {
        var (vencida, proximaDoVencimento, status) = VacinacaoValidacoes.CalcularStatus(registro.ProximaDose, hoje);

        return new RegistroVacinaDto(
            Id: registro.Id,
            AnimalId: registro.AnimalId,
            Tipo: registro.Tipo,
            NomeProduto: registro.NomeProduto,
            DataAplicacao: registro.DataAplicacao,
            ProximaDose: registro.ProximaDose,
            Observacoes: registro.Observacoes,
            RegistradoPorUserId: registro.RegistradoPorUserId,
            Vencida: vencida,
            ProximaDoVencimento: proximaDoVencimento,
            Status: status);
    }
}

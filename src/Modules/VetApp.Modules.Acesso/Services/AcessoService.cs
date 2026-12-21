using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Acesso.Data;
using VetApp.Modules.Acesso.Data.Entities;
using VetApp.Modules.Acesso.Validation;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Modules.Acesso.Services;

/// <summary>
/// Implementação do serviço de domínio e aplicação do módulo <c>Acesso</c>.
/// </summary>
public sealed class AcessoService : IAcessoService
{
    private const int MaxTentativasGeracaoCodigo = 5;

    private readonly AcessoDbContext _dbContext;
    private readonly IAnimaisModuleApi _animaisModuleApi;
    private readonly IIdentidadeModuleApi _identidadeModuleApi;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AcessoService"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo de Acesso.</param>
    /// <param name="animaisModuleApi">Contrato público de leitura de animais.</param>
    /// <param name="identidadeModuleApi">Contrato público de leitura de usuários.</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    public AcessoService(
        AcessoDbContext dbContext,
        IAnimaisModuleApi animaisModuleApi,
        IIdentidadeModuleApi identidadeModuleApi,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _animaisModuleApi = animaisModuleApi;
        _identidadeModuleApi = identidadeModuleApi;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public async Task<Result<ConviteAcessoDto>> GerarConviteAsync(
        Guid proprietarioId,
        GerarConviteAcessoRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.AnimalId == Guid.Empty)
        {
            return Result.Failure<ConviteAcessoDto>(
                Error.Validation("Acesso.AnimalObrigatorio", "Informe um animal válido para gerar o convite."));
        }

        var animalResult = await _animaisModuleApi.ObterResumoAnimalAsync(request.AnimalId, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<ConviteAcessoDto>(animalResult.Error);
        }

        var animal = animalResult.Value;
        if (animal.ProprietarioId != proprietarioId)
        {
            return Result.Failure<ConviteAcessoDto>(
                Error.Forbidden("Acesso.AcessoNegado", "Somente o proprietário dono do animal pode gerar códigos de acesso."));
        }

        var codigo = await GerarCodigoUnicoAsync(cancellationToken);
        if (codigo is null)
        {
            return Result.Failure<ConviteAcessoDto>(
                Error.Failure("Acesso.FalhaGeracaoCodigo", "Não foi possível gerar um código de acesso único. Tente novamente."));
        }

        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var convite = new ConviteAcesso
        {
            Id = Guid.NewGuid(),
            AnimalId = animal.Id,
            ProprietarioId = proprietarioId,
            CodigoAcesso = codigo,
            DataCriacaoUtc = agoraUtc,
            ExpiraEmUtc = agoraUtc.AddHours(AcessoValidacoes.ValidadeConviteHoras),
            Utilizado = false
        };

        _dbContext.ConvitesAcesso.Add(convite);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(new ConviteAcessoDto(
            Id: convite.Id,
            AnimalId: convite.AnimalId,
            NomeAnimal: animal.Nome,
            CodigoAcesso: convite.CodigoAcesso,
            DataCriacaoUtc: convite.DataCriacaoUtc,
            ExpiraEmUtc: convite.ExpiraEmUtc,
            Utilizado: convite.Utilizado));
    }

    /// <inheritdoc />
    public async Task<Result<AcessoVeterinarioDto>> ResgatarConviteAsync(
        Guid veterinarioId,
        ResgatarConviteAcessoRequest request,
        CancellationToken cancellationToken = default)
    {
        var codigoResult = AcessoValidacoes.ValidarENormalizarCodigoAcesso(request.CodigoAcesso);
        if (codigoResult.IsFailure)
        {
            return Result.Failure<AcessoVeterinarioDto>(codigoResult.Error);
        }

        var convite = await _dbContext.ConvitesAcesso
            .FirstOrDefaultAsync(c => c.CodigoAcesso == codigoResult.Value, cancellationToken);

        if (convite is null)
        {
            return Result.Failure<AcessoVeterinarioDto>(
                Error.NotFound("Acesso.ConviteNaoEncontrado", "Código de acesso não encontrado."));
        }

        if (convite.Utilizado)
        {
            return Result.Failure<AcessoVeterinarioDto>(
                Error.Conflict("Acesso.ConviteJaUtilizado", "Este código de acesso já foi utilizado."));
        }

        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        if (agoraUtc > convite.ExpiraEmUtc)
        {
            return Result.Failure<AcessoVeterinarioDto>(
                Error.Validation("Acesso.ConviteExpirado", "Este código de acesso expirou. Solicite um novo código ao proprietário."));
        }

        // Valida se o animal ainda está ativo antes de conceder a permissão.
        var animalResult = await _animaisModuleApi.ObterResumoAnimalAsync(convite.AnimalId, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<AcessoVeterinarioDto>(animalResult.Error);
        }

        // Regra de negócio: se o veterinário já possui acesso ativo, retorna 409 sem consumir o convite.
        var jaPossuiAcessoAtivo = await _dbContext.AcessosVeterinarios
            .AnyAsync(a => a.AnimalId == convite.AnimalId && a.VeterinarioId == veterinarioId && a.Ativo, cancellationToken);

        if (jaPossuiAcessoAtivo)
        {
            return Result.Failure<AcessoVeterinarioDto>(
                Error.Conflict("Acesso.JaAutorizado", "Você já possui acesso ativo a este animal."));
        }

        // Sempre cria um novo registro de AcessoVeterinario (preservando histórico de eventuais revogações anteriores).
        var novoAcesso = new AcessoVeterinario
        {
            Id = Guid.NewGuid(),
            AnimalId = convite.AnimalId,
            ProprietarioId = convite.ProprietarioId,
            VeterinarioId = veterinarioId,
            DataConcessaoUtc = agoraUtc,
            Ativo = true
        };

        convite.Utilizado = true;
        convite.DataUtilizacaoUtc = agoraUtc;

        _dbContext.AcessosVeterinarios.Add(novoAcesso);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var vetResult = await _identidadeModuleApi.ObterResumoUsuarioAsync(veterinarioId, cancellationToken);
        var vet = vetResult.IsSuccess ? vetResult.Value : null;

        return Result.Success(MapearAcessoDto(novoAcesso, vet));
    }

    /// <inheritdoc />
    public async Task<Result> RevogarAcessoAsync(
        Guid acessoId,
        Guid proprietarioId,
        CancellationToken cancellationToken = default)
    {
        var acesso = await _dbContext.AcessosVeterinarios
            .FirstOrDefaultAsync(a => a.Id == acessoId, cancellationToken);

        if (acesso is null)
        {
            return Result.Failure(
                Error.NotFound("Acesso.NaoEncontrado", "Registro de acesso não encontrado."));
        }

        if (acesso.ProprietarioId != proprietarioId)
        {
            return Result.Failure(
                Error.Forbidden("Acesso.AcessoNegado", "Somente o proprietário dono do animal pode revogar este acesso."));
        }

        if (acesso.Ativo)
        {
            acesso.Ativo = false;
            acesso.DataRevogacaoUtc = _timeProvider.GetUtcNow().UtcDateTime;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<AcessoVeterinarioDto>>> ListarAcessosPorAnimalAsync(
        Guid animalId,
        Guid proprietarioId,
        CancellationToken cancellationToken = default)
    {
        var animalResult = await _animaisModuleApi.ObterResumoAnimalAsync(animalId, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<AcessoVeterinarioDto>>(animalResult.Error);
        }

        if (animalResult.Value.ProprietarioId != proprietarioId)
        {
            return Result.Failure<IReadOnlyList<AcessoVeterinarioDto>>(
                Error.Forbidden("Acesso.AcessoNegado", "Você não tem permissão para consultar os acessos deste animal."));
        }

        var acessos = await _dbContext.AcessosVeterinarios
            .AsNoTracking()
            .Where(a => a.AnimalId == animalId)
            .OrderByDescending(a => a.Ativo)
            .ThenByDescending(a => a.DataConcessaoUtc)
            .ToListAsync(cancellationToken);

        if (acessos.Count == 0)
        {
            return Result.Success<IReadOnlyList<AcessoVeterinarioDto>>([]);
        }

        var vetIds = acessos.Select(a => a.VeterinarioId).Distinct().ToArray();
        var usuariosResult = await _identidadeModuleApi.ObterResumosUsuariosAsync(vetIds, cancellationToken);
        if (usuariosResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<AcessoVeterinarioDto>>(usuariosResult.Error);
        }

        var usuarios = usuariosResult.Value;
        IReadOnlyList<AcessoVeterinarioDto> dtos = acessos
            .Select(a => MapearAcessoDto(a, usuarios.GetValueOrDefault(a.VeterinarioId)))
            .ToList();

        return Result.Success(dtos);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PacienteAutorizadoDto>>> ListarMeusPacientesAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default)
    {
        var acessosAtivos = await _dbContext.AcessosVeterinarios
            .AsNoTracking()
            .Where(a => a.VeterinarioId == veterinarioId && a.Ativo)
            .ToListAsync(cancellationToken);

        if (acessosAtivos.Count == 0)
        {
            return Result.Success<IReadOnlyList<PacienteAutorizadoDto>>([]);
        }

        var animalIds = acessosAtivos.Select(a => a.AnimalId).Distinct().ToArray();
        var animaisResult = await _animaisModuleApi.ListarResumosAnimaisAsync(animalIds, cancellationToken);
        if (animaisResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<PacienteAutorizadoDto>>(animaisResult.Error);
        }

        var animaisAtivos = animaisResult.Value;
        if (animaisAtivos.Count == 0)
        {
            return Result.Success<IReadOnlyList<PacienteAutorizadoDto>>([]);
        }

        var proprietarioIds = animaisAtivos.Select(a => a.ProprietarioId).Distinct().ToArray();
        var proprietariosResult = await _identidadeModuleApi.ObterResumosUsuariosAsync(proprietarioIds, cancellationToken);
        if (proprietariosResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<PacienteAutorizadoDto>>(proprietariosResult.Error);
        }

        var proprietarios = proprietariosResult.Value;
        var acessoPorAnimal = acessosAtivos
            .GroupBy(a => a.AnimalId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.DataConcessaoUtc).First());

        IReadOnlyList<PacienteAutorizadoDto> pacientes = animaisAtivos
            .Select(animal =>
            {
                var acesso = acessoPorAnimal[animal.Id];
                var prop = proprietarios.GetValueOrDefault(animal.ProprietarioId);
                var nomeProprietario = prop?.NomeCompleto ?? "Proprietário";
                var proprietarioPendente = prop?.CadastroPendente ?? false;
                var podeEditar = proprietarioPendente && animal.CadastradoPorVeterinarioId == veterinarioId;

                return new PacienteAutorizadoDto(
                    AcessoId: acesso.Id,
                    AnimalId: animal.Id,
                    NomeAnimal: animal.Nome,
                    Especie: animal.Especie,
                    Raca: animal.Raca,
                    ProprietarioId: animal.ProprietarioId,
                    NomeProprietario: nomeProprietario,
                    DataConcessaoUtc: acesso.DataConcessaoUtc,
                    ProprietarioCadastroPendente: proprietarioPendente,
                    PodeEditarAnimal: podeEditar);
            })
            .OrderBy(p => p.NomeAnimal, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Result.Success(pacientes);
    }

    private async Task<string?> GerarCodigoUnicoAsync(CancellationToken cancellationToken)
    {
        for (var tentativa = 0; tentativa < MaxTentativasGeracaoCodigo; tentativa++)
        {
            var candidato = AcessoValidacoes.GerarCodigoAcesso();
            var existe = await _dbContext.ConvitesAcesso
                .AnyAsync(c => c.CodigoAcesso == candidato, cancellationToken);

            if (!existe)
            {
                return candidato;
            }
        }

        return null;
    }

    private static AcessoVeterinarioDto MapearAcessoDto(AcessoVeterinario acesso, UsuarioResumoDto? vet) =>
        new(
            Id: acesso.Id,
            AnimalId: acesso.AnimalId,
            VeterinarioId: acesso.VeterinarioId,
            NomeVeterinario: vet?.NomeCompleto ?? "Médico Veterinário",
            EmailVeterinario: vet?.Email ?? string.Empty,
            Crmv: vet?.Crmv,
            UfCrmv: vet?.UfCrmv,
            DataConcessaoUtc: acesso.DataConcessaoUtc,
            DataRevogacaoUtc: acesso.DataRevogacaoUtc,
            Ativo: acesso.Ativo);
}

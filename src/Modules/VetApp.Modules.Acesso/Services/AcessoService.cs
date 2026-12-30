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
    private readonly IVacinacaoModuleApi _vacinacaoModuleApi;
    private readonly IAtendimentoClinicoModuleApi _atendimentoClinicoModuleApi;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AcessoService"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo de Acesso.</param>
    /// <param name="animaisModuleApi">Contrato público de leitura de animais.</param>
    /// <param name="identidadeModuleApi">Contrato público de leitura de usuários.</param>
    /// <param name="vacinacaoModuleApi">Contrato público de leitura de pendências sanitárias.</param>
    /// <param name="atendimentoClinicoModuleApi">Contrato público de leitura de últimos atendimentos clínicos.</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    public AcessoService(
        AcessoDbContext dbContext,
        IAnimaisModuleApi animaisModuleApi,
        IIdentidadeModuleApi identidadeModuleApi,
        IVacinacaoModuleApi vacinacaoModuleApi,
        IAtendimentoClinicoModuleApi atendimentoClinicoModuleApi,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _animaisModuleApi = animaisModuleApi;
        _identidadeModuleApi = identidadeModuleApi;
        _vacinacaoModuleApi = vacinacaoModuleApi;
        _atendimentoClinicoModuleApi = atendimentoClinicoModuleApi;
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

        var validacaoNivel = AcessoValidacoes.ValidarNivelPermissao(request.NivelPermissao);
        if (validacaoNivel.IsFailure)
        {
            return Result.Failure<ConviteAcessoDto>(validacaoNivel.Error);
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
            NivelPermissao = request.NivelPermissao,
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
            Utilizado: convite.Utilizado,
            NivelPermissao: convite.NivelPermissao));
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
            NivelPermissao = convite.NivelPermissao,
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
                    PodeEditarAnimal: podeEditar,
                    NivelPermissao: acesso.NivelPermissao);
            })
            .OrderBy(p => p.NomeAnimal, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Result.Success(pacientes);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PropriedadePacientesDto>>> ListarMeusPacientesPorPropriedadeAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default)
    {
        var acessosAtivos = await _dbContext.AcessosVeterinarios
            .AsNoTracking()
            .Where(a => a.VeterinarioId == veterinarioId && a.Ativo)
            .ToListAsync(cancellationToken);

        if (acessosAtivos.Count == 0)
        {
            return Result.Success<IReadOnlyList<PropriedadePacientesDto>>([]);
        }

        var animalIds = acessosAtivos.Select(a => a.AnimalId).Distinct().ToArray();
        var animaisResult = await _animaisModuleApi.ListarResumosAnimaisAsync(animalIds, cancellationToken);
        if (animaisResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<PropriedadePacientesDto>>(animaisResult.Error);
        }

        var animaisAtivos = animaisResult.Value;
        if (animaisAtivos.Count == 0)
        {
            return Result.Success<IReadOnlyList<PropriedadePacientesDto>>([]);
        }

        var animalIdsAtivos = animaisAtivos.Select(a => a.Id).ToArray();
        var proprietarioIds = animaisAtivos.Select(a => a.ProprietarioId).Distinct().ToArray();

        // Consulta os módulos provedores via contratos públicos (DI padrão do .NET) sem acesso cruzado de DbContext.
        var proprietariosResult = await _identidadeModuleApi.ObterResumosUsuariosAsync(proprietarioIds, cancellationToken);
        if (proprietariosResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<PropriedadePacientesDto>>(proprietariosResult.Error);
        }

        var vacinacaoResult = await _vacinacaoModuleApi.ObterResumosSanitariosAnimaisAsync(animalIdsAtivos, cancellationToken);
        if (vacinacaoResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<PropriedadePacientesDto>>(vacinacaoResult.Error);
        }

        var atendimentosResult = await _atendimentoClinicoModuleApi.ObterUltimosAtendimentosPorAnimaisAsync(animalIdsAtivos, cancellationToken);
        if (atendimentosResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<PropriedadePacientesDto>>(atendimentosResult.Error);
        }

        var proprietarios = proprietariosResult.Value;
        var resumosSanitarios = vacinacaoResult.Value;
        var ultimosAtendimentos = atendimentosResult.Value;

        var acessoPorAnimal = acessosAtivos
            .GroupBy(a => a.AnimalId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.DataConcessaoUtc).First());

        IReadOnlyList<PropriedadePacientesDto> propriedades = animaisAtivos
            .GroupBy(a => a.ProprietarioId)
            .Select(grupo =>
            {
                var proprietarioId = grupo.Key;
                var prop = proprietarios.GetValueOrDefault(proprietarioId);
                var nomeProprietario = prop?.NomeCompleto ?? "Proprietário";
                var proprietarioPendente = prop?.CadastroPendente ?? false;

                var animaisPropriedade = grupo
                    .Select(animal =>
                    {
                        var acesso = acessoPorAnimal[animal.Id];
                        var sanitario = resumosSanitarios.GetValueOrDefault(animal.Id);
                        var vencidas = sanitario?.TotalVencidas ?? 0;
                        var proximas = sanitario?.TotalProximasDoVencimento ?? 0;
                        DateTime? ultimoAtendimento = ultimosAtendimentos.TryGetValue(animal.Id, out var dataUtc)
                            ? dataUtc
                            : null;
                        var podeEditar = proprietarioPendente && animal.CadastradoPorVeterinarioId == veterinarioId;

                        return new PacientePropriedadeResumoDto(
                            AcessoId: acesso.Id,
                            AnimalId: animal.Id,
                            NomeAnimal: animal.Nome,
                            Especie: animal.Especie,
                            Raca: animal.Raca,
                            DataConcessaoUtc: acesso.DataConcessaoUtc,
                            NivelPermissao: acesso.NivelPermissao,
                            PodeEditarAnimal: podeEditar,
                            TotalVacinasVencidas: vencidas,
                            TotalVacinasProximas: proximas,
                            TotalPendenciasSanitarias: vencidas + proximas,
                            UltimoAtendimentoUtc: ultimoAtendimento);
                    })
                    .OrderBy(a => a.NomeAnimal, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var totalVencidas = animaisPropriedade.Sum(a => a.TotalVacinasVencidas);
                var totalProximas = animaisPropriedade.Sum(a => a.TotalVacinasProximas);
                var ultimoAtendimentoPropriedade = animaisPropriedade
                    .Where(a => a.UltimoAtendimentoUtc.HasValue)
                    .Select(a => a.UltimoAtendimentoUtc)
                    .DefaultIfEmpty(null)
                    .Max();

                return new PropriedadePacientesDto(
                    ProprietarioId: proprietarioId,
                    NomeProprietario: nomeProprietario,
                    NomePropriedade: prop?.NomePropriedade,
                    Cidade: prop?.Cidade,
                    Estado: prop?.Estado,
                    ProprietarioCadastroPendente: proprietarioPendente,
                    TotalAnimais: animaisPropriedade.Count,
                    TotalVacinasVencidas: totalVencidas,
                    TotalVacinasProximas: totalProximas,
                    TotalPendenciasSanitarias: totalVencidas + totalProximas,
                    UltimoAtendimentoUtc: ultimoAtendimentoPropriedade,
                    Animais: animaisPropriedade);
            })
            .OrderBy(p => string.IsNullOrWhiteSpace(p.NomePropriedade) ? p.NomeProprietario : p.NomePropriedade, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.NomeProprietario, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Result.Success(propriedades);
    }

    /// <inheritdoc />
    public async Task<Result<AcessoVeterinarioDto>> AtualizarPermissaoAsync(
        Guid acessoId,
        Guid proprietarioId,
        AtualizarPermissaoAcessoRequest request,
        CancellationToken cancellationToken = default)
    {
        var validacaoNivel = AcessoValidacoes.ValidarNivelPermissao(request.NivelPermissao);
        if (validacaoNivel.IsFailure)
        {
            return Result.Failure<AcessoVeterinarioDto>(validacaoNivel.Error);
        }

        var acesso = await _dbContext.AcessosVeterinarios
            .FirstOrDefaultAsync(a => a.Id == acessoId, cancellationToken);

        if (acesso is null)
        {
            return Result.Failure<AcessoVeterinarioDto>(
                Error.NotFound("Acesso.NaoEncontrado", "Registro de acesso não encontrado."));
        }

        if (acesso.ProprietarioId != proprietarioId)
        {
            return Result.Failure<AcessoVeterinarioDto>(
                Error.Forbidden("Acesso.AcessoNegado", "Somente o proprietário dono do animal pode alterar o nível de permissão."));
        }

        if (!acesso.Ativo)
        {
            return Result.Failure<AcessoVeterinarioDto>(
                Error.Conflict("Acesso.AcessoRevogado", "Não é possível alterar o nível de permissão de um acesso revogado."));
        }

        acesso.NivelPermissao = request.NivelPermissao;
        await _dbContext.SaveChangesAsync(cancellationToken);

        var vetResult = await _identidadeModuleApi.ObterResumoUsuarioAsync(acesso.VeterinarioId, cancellationToken);
        var vet = vetResult.IsSuccess ? vetResult.Value : null;

        return Result.Success(MapearAcessoDto(acesso, vet));
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<VeterinarioBuscaDto>>> BuscarVeterinariosAsync(
        string termo,
        CancellationToken cancellationToken = default)
    {
        return _identidadeModuleApi.BuscarVeterinariosAsync(termo, limite: 10, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<AcessoVeterinarioDto>> ConcederAcessoDiretoAsync(
        Guid proprietarioId,
        ConcederAcessoDiretoRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.AnimalId == Guid.Empty)
        {
            return Result.Failure<AcessoVeterinarioDto>(
                Error.Validation("Acesso.AnimalObrigatorio", "Informe um animal válido para conceder acesso."));
        }

        if (request.VeterinarioId == Guid.Empty)
        {
            return Result.Failure<AcessoVeterinarioDto>(
                Error.Validation("Acesso.VeterinarioObrigatorio", "Informe o médico veterinário para conceder acesso."));
        }

        var validacaoNivel = AcessoValidacoes.ValidarNivelPermissao(request.NivelPermissao);
        if (validacaoNivel.IsFailure)
        {
            return Result.Failure<AcessoVeterinarioDto>(validacaoNivel.Error);
        }

        var animalResult = await _animaisModuleApi.ObterResumoAnimalAsync(request.AnimalId, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<AcessoVeterinarioDto>(animalResult.Error);
        }

        if (animalResult.Value.ProprietarioId != proprietarioId)
        {
            return Result.Failure<AcessoVeterinarioDto>(
                Error.Forbidden("Acesso.AcessoNegado", "Somente o proprietário dono do animal pode conceder acesso."));
        }

        var vetResult = await _identidadeModuleApi.ObterResumoUsuarioAsync(request.VeterinarioId, cancellationToken);
        if (vetResult.IsFailure)
        {
            return Result.Failure<AcessoVeterinarioDto>(
                Error.NotFound("Acesso.VeterinarioNaoEncontrado", "Médico veterinário não encontrado."));
        }

        if (vetResult.Value.TipoPerfil != TipoPerfilUsuario.Veterinario)
        {
            return Result.Failure<AcessoVeterinarioDto>(
                Error.Validation("Acesso.UsuarioNaoEhVeterinario", "O usuário selecionado não possui perfil de médico veterinário."));
        }

        var jaPossuiAcessoAtivo = await _dbContext.AcessosVeterinarios
            .AnyAsync(a => a.AnimalId == request.AnimalId && a.VeterinarioId == request.VeterinarioId && a.Ativo, cancellationToken);

        if (jaPossuiAcessoAtivo)
        {
            return Result.Failure<AcessoVeterinarioDto>(
                Error.Conflict("Acesso.JaAutorizado", "Este médico veterinário já possui acesso ativo ao animal."));
        }

        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var novoAcesso = new AcessoVeterinario
        {
            Id = Guid.NewGuid(),
            AnimalId = request.AnimalId,
            ProprietarioId = proprietarioId,
            VeterinarioId = request.VeterinarioId,
            NivelPermissao = request.NivelPermissao,
            DataConcessaoUtc = agoraUtc,
            Ativo = true
        };

        _dbContext.AcessosVeterinarios.Add(novoAcesso);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(MapearAcessoDto(novoAcesso, vetResult.Value));
    }

    /// <inheritdoc />
    public async Task<Result<SolicitacaoAcessoDto>> CriarSolicitacaoAsync(
        Guid veterinarioId,
        CriarSolicitacaoAcessoRequest request,
        CancellationToken cancellationToken = default)
    {
        var validacaoNivel = AcessoValidacoes.ValidarNivelPermissao(request.NivelSolicitado);
        if (validacaoNivel.IsFailure)
        {
            return Result.Failure<SolicitacaoAcessoDto>(validacaoNivel.Error);
        }

        Guid proprietarioId;
        string? nomeAnimal = null;

        if (!string.IsNullOrWhiteSpace(request.IdentificadorProprietario))
        {
            var proprietarioResult = await _identidadeModuleApi.ObterProprietarioPorEmailOuTelefoneAsync(
                request.IdentificadorProprietario,
                cancellationToken);

            if (proprietarioResult.IsFailure)
            {
                return Result.Failure<SolicitacaoAcessoDto>(proprietarioResult.Error);
            }

            proprietarioId = proprietarioResult.Value.Id;

            if (request.AnimalId.HasValue)
            {
                var animalResult = await _animaisModuleApi.ObterResumoAnimalAsync(request.AnimalId.Value, cancellationToken);
                if (animalResult.IsFailure)
                {
                    return Result.Failure<SolicitacaoAcessoDto>(animalResult.Error);
                }

                if (animalResult.Value.ProprietarioId != proprietarioId)
                {
                    return Result.Failure<SolicitacaoAcessoDto>(
                        Error.Validation("Acesso.AnimalNaoPertenceAoProprietario", "O animal informado não pertence ao proprietário localizado."));
                }

                nomeAnimal = animalResult.Value.Nome;
            }
        }
        else if (request.AnimalId.HasValue)
        {
            // Fluxo de solicitação rápida via QR Code individual (/a/{animalId}): resolve o proprietário pelo animal.
            var animalResult = await _animaisModuleApi.ObterResumoAnimalAsync(request.AnimalId.Value, cancellationToken);
            if (animalResult.IsFailure)
            {
                return Result.Failure<SolicitacaoAcessoDto>(animalResult.Error);
            }

            proprietarioId = animalResult.Value.ProprietarioId;
            nomeAnimal = animalResult.Value.Nome;
        }
        else
        {
            return Result.Failure<SolicitacaoAcessoDto>(
                Error.Validation("Acesso.IdentificadorOuAnimalObrigatorio", "Informe o e-mail/telefone do proprietário ou o identificador do animal."));
        }

        if (request.AnimalId.HasValue)
        {
            var jaPossuiAcesso = await _dbContext.AcessosVeterinarios
                .AnyAsync(a => a.AnimalId == request.AnimalId.Value && a.VeterinarioId == veterinarioId && a.Ativo, cancellationToken);

            if (jaPossuiAcesso)
            {
                return Result.Failure<SolicitacaoAcessoDto>(
                    Error.Conflict("Acesso.JaAutorizado", "Você já possui acesso ativo a este animal."));
            }
        }

        var jaExistePendente = await _dbContext.SolicitacoesAcesso
            .AnyAsync(
                s => s.VeterinarioId == veterinarioId
                     && s.ProprietarioId == proprietarioId
                     && s.AnimalId == request.AnimalId
                     && s.Status == StatusSolicitacaoAcesso.Pendente,
                cancellationToken);

        if (jaExistePendente)
        {
            return Result.Failure<SolicitacaoAcessoDto>(
                Error.Conflict("Acesso.SolicitacaoJaPendente", "Já existe uma solicitação pendente aguardando aprovação deste proprietário."));
        }

        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var solicitacao = new SolicitacaoAcesso
        {
            Id = Guid.NewGuid(),
            AnimalId = request.AnimalId,
            ProprietarioId = proprietarioId,
            VeterinarioId = veterinarioId,
            NivelSolicitado = request.NivelSolicitado,
            Status = StatusSolicitacaoAcesso.Pendente,
            DataSolicitacaoUtc = agoraUtc
        };

        _dbContext.SolicitacoesAcesso.Add(solicitacao);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var vetResult = await _identidadeModuleApi.ObterResumoUsuarioAsync(veterinarioId, cancellationToken);
        var vet = vetResult.IsSuccess ? vetResult.Value : null;

        return Result.Success(MapearSolicitacaoDto(solicitacao, vet, nomeAnimal));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<SolicitacaoAcessoDto>>> ListarSolicitacoesPendentesAsync(
        Guid proprietarioId,
        CancellationToken cancellationToken = default)
    {
        var solicitacoes = await _dbContext.SolicitacoesAcesso
            .AsNoTracking()
            .Where(s => s.ProprietarioId == proprietarioId && s.Status == StatusSolicitacaoAcesso.Pendente)
            .OrderByDescending(s => s.DataSolicitacaoUtc)
            .ToListAsync(cancellationToken);

        if (solicitacoes.Count == 0)
        {
            return Result.Success<IReadOnlyList<SolicitacaoAcessoDto>>([]);
        }

        var vetIds = solicitacoes.Select(s => s.VeterinarioId).Distinct().ToArray();
        var vetsResult = await _identidadeModuleApi.ObterResumosUsuariosAsync(vetIds, cancellationToken);
        if (vetsResult.IsFailure)
        {
            return Result.Failure<IReadOnlyList<SolicitacaoAcessoDto>>(vetsResult.Error);
        }

        var animalIds = solicitacoes
            .Where(s => s.AnimalId.HasValue)
            .Select(s => s.AnimalId!.Value)
            .Distinct()
            .ToArray();

        Dictionary<Guid, string> nomesAnimais = [];
        if (animalIds.Length > 0)
        {
            var animaisResult = await _animaisModuleApi.ListarResumosAnimaisAsync(animalIds, cancellationToken);
            if (animaisResult.IsSuccess)
            {
                nomesAnimais = animaisResult.Value.ToDictionary(a => a.Id, a => a.Nome);
            }
        }

        var vets = vetsResult.Value;
        IReadOnlyList<SolicitacaoAcessoDto> dtos = solicitacoes
            .Select(s => MapearSolicitacaoDto(
                s,
                vets.GetValueOrDefault(s.VeterinarioId),
                s.AnimalId.HasValue ? nomesAnimais.GetValueOrDefault(s.AnimalId.Value) : null))
            .ToList();

        return Result.Success(dtos);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<AcessoVeterinarioDto>>> AprovarSolicitacaoAsync(
        Guid solicitacaoId,
        Guid proprietarioId,
        AprovarSolicitacaoAcessoRequest request,
        CancellationToken cancellationToken = default)
    {
        var solicitacao = await _dbContext.SolicitacoesAcesso
            .FirstOrDefaultAsync(s => s.Id == solicitacaoId, cancellationToken);

        if (solicitacao is null)
        {
            return Result.Failure<IReadOnlyList<AcessoVeterinarioDto>>(
                Error.NotFound("Acesso.SolicitacaoNaoEncontrada", "Solicitação de acesso não encontrada."));
        }

        if (solicitacao.ProprietarioId != proprietarioId)
        {
            return Result.Failure<IReadOnlyList<AcessoVeterinarioDto>>(
                Error.Forbidden("Acesso.AcessoNegado", "Somente o proprietário destinatário pode aprovar esta solicitação."));
        }

        if (solicitacao.Status != StatusSolicitacaoAcesso.Pendente)
        {
            return Result.Failure<IReadOnlyList<AcessoVeterinarioDto>>(
                Error.Conflict("Acesso.SolicitacaoJaDecidida", "Esta solicitação de acesso já foi processada anteriormente."));
        }

        var nivelFinal = request.NivelPermissaoAprovado ?? solicitacao.NivelSolicitado;
        var validacaoNivel = AcessoValidacoes.ValidarNivelPermissao(nivelFinal);
        if (validacaoNivel.IsFailure)
        {
            return Result.Failure<IReadOnlyList<AcessoVeterinarioDto>>(validacaoNivel.Error);
        }

        var animaisAlvo = new List<Guid>();
        if (solicitacao.AnimalId.HasValue)
        {
            var animalResult = await _animaisModuleApi.ObterResumoAnimalAsync(solicitacao.AnimalId.Value, cancellationToken);
            if (animalResult.IsFailure)
            {
                return Result.Failure<IReadOnlyList<AcessoVeterinarioDto>>(animalResult.Error);
            }

            if (animalResult.Value.ProprietarioId != proprietarioId)
            {
                return Result.Failure<IReadOnlyList<AcessoVeterinarioDto>>(
                    Error.Forbidden("Acesso.AcessoNegado", "O animal solicitado não pertence a este proprietário."));
            }

            animaisAlvo.Add(animalResult.Value.Id);
        }
        else if (request.LiberarTodosAnimais)
        {
            var todosResult = await _animaisModuleApi.ListarResumosAnimaisPorProprietarioAsync(proprietarioId, cancellationToken);
            if (todosResult.IsFailure)
            {
                return Result.Failure<IReadOnlyList<AcessoVeterinarioDto>>(todosResult.Error);
            }

            if (todosResult.Value.Count == 0)
            {
                return Result.Failure<IReadOnlyList<AcessoVeterinarioDto>>(
                    Error.Validation("Acesso.SemAnimaisAtivos", "Você não possui animais ativos cadastrados para liberar nesta solicitação."));
            }

            animaisAlvo.AddRange(todosResult.Value.Select(a => a.Id));
        }
        else if (request.AnimalIds is { Count: > 0 })
        {
            var idsDistintos = request.AnimalIds.Where(id => id != Guid.Empty).Distinct().ToArray();
            if (idsDistintos.Length == 0)
            {
                return Result.Failure<IReadOnlyList<AcessoVeterinarioDto>>(
                    Error.Validation("Acesso.AnimaisObrigatorios", "Selecione ao menos um animal para aprovar a solicitação."));
            }

            var animaisResult = await _animaisModuleApi.ListarResumosAnimaisAsync(idsDistintos, cancellationToken);
            if (animaisResult.IsFailure)
            {
                return Result.Failure<IReadOnlyList<AcessoVeterinarioDto>>(animaisResult.Error);
            }

            var animaisValidos = animaisResult.Value.Where(a => a.ProprietarioId == proprietarioId).ToList();
            if (animaisValidos.Count != idsDistintos.Length)
            {
                return Result.Failure<IReadOnlyList<AcessoVeterinarioDto>>(
                    Error.Forbidden("Acesso.AnimalInvalidoOuAlheio", "Um ou mais animais selecionados são inválidos ou não pertencem a você."));
            }

            animaisAlvo.AddRange(animaisValidos.Select(a => a.Id));
        }
        else
        {
            return Result.Failure<IReadOnlyList<AcessoVeterinarioDto>>(
                Error.Validation("Acesso.AnimaisObrigatorios", "Selecione ao menos um animal ou marque para liberar todos os animais ativos."));
        }

        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var acessosExistentes = await _dbContext.AcessosVeterinarios
            .Where(a => a.VeterinarioId == solicitacao.VeterinarioId && a.Ativo && animaisAlvo.Contains(a.AnimalId))
            .ToListAsync(cancellationToken);

        var existentesPorAnimal = acessosExistentes.ToDictionary(a => a.AnimalId);
        var acessosResultantes = new List<AcessoVeterinario>(animaisAlvo.Count);

        foreach (var animalId in animaisAlvo)
        {
            if (existentesPorAnimal.TryGetValue(animalId, out var existente))
            {
                existente.NivelPermissao = nivelFinal;
                acessosResultantes.Add(existente);
            }
            else
            {
                var novo = new AcessoVeterinario
                {
                    Id = Guid.NewGuid(),
                    AnimalId = animalId,
                    ProprietarioId = proprietarioId,
                    VeterinarioId = solicitacao.VeterinarioId,
                    NivelPermissao = nivelFinal,
                    DataConcessaoUtc = agoraUtc,
                    Ativo = true
                };

                _dbContext.AcessosVeterinarios.Add(novo);
                acessosResultantes.Add(novo);
            }
        }

        solicitacao.Status = StatusSolicitacaoAcesso.Aprovada;
        solicitacao.DataDecisaoUtc = agoraUtc;

        await _dbContext.SaveChangesAsync(cancellationToken);

        var vetResult = await _identidadeModuleApi.ObterResumoUsuarioAsync(solicitacao.VeterinarioId, cancellationToken);
        var vet = vetResult.IsSuccess ? vetResult.Value : null;

        IReadOnlyList<AcessoVeterinarioDto> dtos = acessosResultantes
            .Select(a => MapearAcessoDto(a, vet))
            .ToList();

        return Result.Success(dtos);
    }

    /// <inheritdoc />
    public async Task<Result> RecusarSolicitacaoAsync(
        Guid solicitacaoId,
        Guid proprietarioId,
        CancellationToken cancellationToken = default)
    {
        var solicitacao = await _dbContext.SolicitacoesAcesso
            .FirstOrDefaultAsync(s => s.Id == solicitacaoId, cancellationToken);

        if (solicitacao is null)
        {
            return Result.Failure(
                Error.NotFound("Acesso.SolicitacaoNaoEncontrada", "Solicitação de acesso não encontrada."));
        }

        if (solicitacao.ProprietarioId != proprietarioId)
        {
            return Result.Failure(
                Error.Forbidden("Acesso.AcessoNegado", "Somente o proprietário destinatário pode recusar esta solicitação."));
        }

        if (solicitacao.Status != StatusSolicitacaoAcesso.Pendente)
        {
            return Result.Failure(
                Error.Conflict("Acesso.SolicitacaoJaDecidida", "Esta solicitação de acesso já foi processada anteriormente."));
        }

        solicitacao.Status = StatusSolicitacaoAcesso.Recusada;
        solicitacao.DataDecisaoUtc = _timeProvider.GetUtcNow().UtcDateTime;

        await _dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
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
            Ativo: acesso.Ativo,
            NivelPermissao: acesso.NivelPermissao);

    private static SolicitacaoAcessoDto MapearSolicitacaoDto(
        SolicitacaoAcesso solicitacao,
        UsuarioResumoDto? vet,
        string? nomeAnimal) =>
        new(
            Id: solicitacao.Id,
            AnimalId: solicitacao.AnimalId,
            NomeAnimal: nomeAnimal,
            ProprietarioId: solicitacao.ProprietarioId,
            VeterinarioId: solicitacao.VeterinarioId,
            NomeVeterinario: vet?.NomeCompleto ?? "Médico Veterinário",
            EmailVeterinario: vet?.Email ?? string.Empty,
            Crmv: vet?.Crmv,
            UfCrmv: vet?.UfCrmv,
            NivelSolicitado: solicitacao.NivelSolicitado,
            Status: solicitacao.Status,
            DataSolicitacaoUtc: solicitacao.DataSolicitacaoUtc,
            DataDecisaoUtc: solicitacao.DataDecisaoUtc);
}

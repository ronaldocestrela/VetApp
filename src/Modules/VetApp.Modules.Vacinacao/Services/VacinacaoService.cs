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
/// comunicando-se exclusivamente por contratos públicos (<see cref="IAnimaisModuleApi"/>, <see cref="IAcessoModuleApi"/> e <see cref="IIdentidadeModuleApi"/>).
/// </summary>
public sealed class VacinacaoService : IVacinacaoService
{
    private readonly VacinacaoDbContext _dbContext;
    private readonly IAnimaisModuleApi _animaisModuleApi;
    private readonly IAcessoModuleApi _acessoModuleApi;
    private readonly IIdentidadeModuleApi _identidadeModuleApi;
    private readonly ISugestorRodizioAntiparasitario _sugestorRodizio;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="VacinacaoService"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo de Vacinação.</param>
    /// <param name="animaisModuleApi">Contrato público do módulo de Animais.</param>
    /// <param name="acessoModuleApi">Contrato público do módulo de Acesso.</param>
    /// <param name="identidadeModuleApi">Contrato público do módulo de Identidade.</param>
    /// <param name="sugestorRodizio">Serviço de domínio para análise de rodízio de antiparasitários.</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    public VacinacaoService(
        VacinacaoDbContext dbContext,
        IAnimaisModuleApi animaisModuleApi,
        IAcessoModuleApi acessoModuleApi,
        IIdentidadeModuleApi identidadeModuleApi,
        ISugestorRodizioAntiparasitario sugestorRodizio,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _animaisModuleApi = animaisModuleApi;
        _acessoModuleApi = acessoModuleApi;
        _identidadeModuleApi = identidadeModuleApi;
        _sugestorRodizio = sugestorRodizio;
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
            hoje,
            request.PrincipioAtivo,
            request.GrupoQuimico,
            request.CarenciaCarneDias,
            request.CarenciaLeiteDias);

        if (validacao.IsFailure)
        {
            return Result.Failure<RegistroVacinaDto>(validacao.Error);
        }

        var principioAtivoNormalizado = string.IsNullOrWhiteSpace(request.PrincipioAtivo) ? null : request.PrincipioAtivo.Trim();
        var grupoQuimicoResolvido = request.Tipo is TipoAplicacaoSanitaria.Vermifugo or TipoAplicacaoSanitaria.Carrapaticida
            ? await ResolverGrupoQuimicoInternoAsync(_dbContext, principioAtivoNormalizado, request.GrupoQuimico, cancellationToken)
            : request.GrupoQuimico;

        var registro = new RegistroVacinaVermifugo
        {
            Id = Guid.NewGuid(),
            AnimalId = animalId,
            Tipo = request.Tipo,
            NomeProduto = request.NomeProduto.Trim(),
            PrincipioAtivo = principioAtivoNormalizado,
            GrupoQuimico = grupoQuimicoResolvido,
            DataAplicacao = request.DataAplicacao,
            ProximaDose = request.ProximaDose,
            CarenciaCarneDias = request.CarenciaCarneDias,
            CarenciaLeiteDias = request.CarenciaLeiteDias,
            DataLiberacaoCarne = VacinacaoValidacoes.CalcularDataLiberacao(request.DataAplicacao, request.CarenciaCarneDias),
            DataLiberacaoLeite = VacinacaoValidacoes.CalcularDataLiberacao(request.DataAplicacao, request.CarenciaLeiteDias),
            CampanhaProfilaticaId = request.CampanhaProfilaticaId is { } campId && campId != Guid.Empty ? campId : null,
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
            hoje,
            request.PrincipioAtivo,
            request.GrupoQuimico,
            request.CarenciaCarneDias,
            request.CarenciaLeiteDias);

        if (validacao.IsFailure)
        {
            return Result.Failure<RegistroVacinaDto>(validacao.Error);
        }

        var principioAtivoNormalizado = string.IsNullOrWhiteSpace(request.PrincipioAtivo) ? null : request.PrincipioAtivo.Trim();
        var grupoQuimicoResolvido = request.Tipo is TipoAplicacaoSanitaria.Vermifugo or TipoAplicacaoSanitaria.Carrapaticida
            ? await ResolverGrupoQuimicoInternoAsync(_dbContext, principioAtivoNormalizado, request.GrupoQuimico, cancellationToken)
            : request.GrupoQuimico;

        registro.Tipo = request.Tipo;
        registro.NomeProduto = request.NomeProduto.Trim();
        registro.PrincipioAtivo = principioAtivoNormalizado;
        registro.GrupoQuimico = grupoQuimicoResolvido;
        registro.DataAplicacao = request.DataAplicacao;
        registro.ProximaDose = request.ProximaDose;
        registro.CarenciaCarneDias = request.CarenciaCarneDias;
        registro.CarenciaLeiteDias = request.CarenciaLeiteDias;
        registro.DataLiberacaoCarne = VacinacaoValidacoes.CalcularDataLiberacao(request.DataAplicacao, request.CarenciaCarneDias);
        registro.DataLiberacaoLeite = VacinacaoValidacoes.CalcularDataLiberacao(request.DataAplicacao, request.CarenciaLeiteDias);
        registro.CampanhaProfilaticaId = request.CampanhaProfilaticaId is { } campId && campId != Guid.Empty ? campId : null;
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

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<CarenciaAtivaDto>>> ObterCarenciasAtivasAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var autorizacao = await ValidarAcessoAoAnimalAsync(animalId, usuarioId, role, exigirEdicao: false, cancellationToken);
        if (autorizacao.IsFailure)
        {
            return Result.Failure<IReadOnlyList<CarenciaAtivaDto>>(autorizacao.Error);
        }

        var hoje = ObterDataHojeUtc();
        var carencias = await BuscarCarenciasAtivasInternoAsync(_dbContext, animalId, hoje, cancellationToken);
        return Result.Success(carencias);
    }

    /// <inheritdoc />
    public async Task<Result<RegistroAplicacaoMedicamentoDto>> RegistrarMedicamentoAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CriarAplicacaoMedicamentoRequest request,
        CancellationToken cancellationToken = default)
    {
        var autorizacao = await ValidarAcessoAoAnimalAsync(animalId, usuarioId, role, exigirEdicao: true, cancellationToken);
        if (autorizacao.IsFailure)
        {
            return Result.Failure<RegistroAplicacaoMedicamentoDto>(autorizacao.Error);
        }

        var hoje = ObterDataHojeUtc();
        var validacao = VacinacaoValidacoes.ValidarMedicamento(request, hoje);
        if (validacao.IsFailure)
        {
            return Result.Failure<RegistroAplicacaoMedicamentoDto>(validacao.Error);
        }

        var principioAtivoNormalizado = string.IsNullOrWhiteSpace(request.PrincipioAtivo) ? null : request.PrincipioAtivo.Trim();
        var grupoQuimicoResolvido = await ResolverGrupoQuimicoInternoAsync(
            _dbContext,
            principioAtivoNormalizado,
            request.GrupoQuimico,
            cancellationToken);

        var medicamento = new RegistroAplicacaoMedicamento
        {
            Id = Guid.NewGuid(),
            AnimalId = animalId,
            NomeProduto = request.NomeProduto.Trim(),
            PrincipioAtivo = principioAtivoNormalizado,
            GrupoQuimico = grupoQuimicoResolvido,
            DataAplicacao = request.DataAplicacao,
            DosagemAplicada = string.IsNullOrWhiteSpace(request.DosagemAplicada) ? null : request.DosagemAplicada.Trim(),
            CarenciaCarneDias = request.CarenciaCarneDias,
            CarenciaLeiteDias = request.CarenciaLeiteDias,
            DataLiberacaoCarne = VacinacaoValidacoes.CalcularDataLiberacao(request.DataAplicacao, request.CarenciaCarneDias),
            DataLiberacaoLeite = VacinacaoValidacoes.CalcularDataLiberacao(request.DataAplicacao, request.CarenciaLeiteDias),
            Observacoes = string.IsNullOrWhiteSpace(request.Observacoes) ? null : request.Observacoes.Trim(),
            RegistradoPorUserId = usuarioId,
            DataCadastroUtc = _timeProvider.GetUtcNow().UtcDateTime
        };

        _dbContext.RegistrosAplicacoesMedicamentos.Add(medicamento);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(MapearMedicamentoDto(medicamento, hoje));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<RegistroAplicacaoMedicamentoDto>>> ListarMedicamentosPorAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var autorizacao = await ValidarAcessoAoAnimalAsync(animalId, usuarioId, role, exigirEdicao: false, cancellationToken);
        if (autorizacao.IsFailure)
        {
            return Result.Failure<IReadOnlyList<RegistroAplicacaoMedicamentoDto>>(autorizacao.Error);
        }

        var hoje = ObterDataHojeUtc();
        var medicamentos = await _dbContext.RegistrosAplicacoesMedicamentos
            .AsNoTracking()
            .Where(m => m.AnimalId == animalId)
            .OrderByDescending(m => m.DataAplicacao)
            .ThenByDescending(m => m.DataCadastroUtc)
            .ToListAsync(cancellationToken);

        IReadOnlyList<RegistroAplicacaoMedicamentoDto> dtos = medicamentos
            .Select(m => MapearMedicamentoDto(m, hoje))
            .ToList();

        return Result.Success(dtos);
    }

    /// <inheritdoc />
    public async Task<Result> ExcluirMedicamentoAsync(
        Guid animalId,
        Guid medicamentoId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var autorizacao = await ValidarAcessoAoAnimalAsync(animalId, usuarioId, role, exigirEdicao: true, cancellationToken);
        if (autorizacao.IsFailure)
        {
            return Result.Failure(autorizacao.Error);
        }

        var medicamento = await _dbContext.RegistrosAplicacoesMedicamentos
            .FirstOrDefaultAsync(m => m.Id == medicamentoId && m.AnimalId == animalId, cancellationToken);

        if (medicamento is null)
        {
            return Result.Failure(
                Error.NotFound("Vacinacao.MedicamentoNaoEncontrado", "Registro de aplicação de medicamento não encontrado."));
        }

        if (autorizacao.Value.ProprietarioId != usuarioId && medicamento.RegistradoPorUserId != usuarioId)
        {
            return Result.Failure(
                Error.Forbidden("Vacinacao.AcessoNegado", "Você não tem permissão para excluir este registro de medicamento."));
        }

        _dbContext.RegistrosAplicacoesMedicamentos.Remove(medicamento);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<RodizioAntiparasitarioDto>> ObterRodizioAntiparasitariosAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var autorizacao = await ValidarAcessoAoAnimalAsync(animalId, usuarioId, role, exigirEdicao: false, cancellationToken);
        if (autorizacao.IsFailure)
        {
            return Result.Failure<RodizioAntiparasitarioDto>(autorizacao.Error);
        }

        var vacinasAntiparasitarias = await _dbContext.RegistrosVacinasVermifugos
            .AsNoTracking()
            .Where(r => r.AnimalId == animalId
                        && (r.Tipo == TipoAplicacaoSanitaria.Vermifugo || r.Tipo == TipoAplicacaoSanitaria.Carrapaticida)
                        && r.GrupoQuimico != null)
            .Select(r => new HistoricoAntiparasitarioItemDto(
                "VacinaVermifugo",
                r.Id,
                r.NomeProduto,
                r.PrincipioAtivo,
                r.GrupoQuimico!.Value,
                r.DataAplicacao))
            .ToListAsync(cancellationToken);

        var medicamentosAntiparasitarios = await _dbContext.RegistrosAplicacoesMedicamentos
            .AsNoTracking()
            .Where(m => m.AnimalId == animalId && m.GrupoQuimico != null)
            .Select(m => new HistoricoAntiparasitarioItemDto(
                "Medicamento",
                m.Id,
                m.NomeProduto,
                m.PrincipioAtivo,
                m.GrupoQuimico!.Value,
                m.DataAplicacao))
            .ToListAsync(cancellationToken);

        var historicoCombinado = vacinasAntiparasitarias
            .Concat(medicamentosAntiparasitarios)
            .OrderByDescending(h => h.DataAplicacao)
            .ToList();

        var resultado = _sugestorRodizio.Analisar(animalId, historicoCombinado);
        return Result.Success(resultado);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PrincipioAtivoCatalogoDto>>> ListarPrincipiosAtivosAsync(
        string? termo = null,
        GrupoQuimicoAntiparasitario? grupoQuimico = null,
        CancellationToken cancellationToken = default)
    {
        if (grupoQuimico.HasValue && !Enum.IsDefined(grupoQuimico.Value))
        {
            return Result.Failure<IReadOnlyList<PrincipioAtivoCatalogoDto>>(
                Error.Validation("Vacinacao.GrupoQuimicoInvalido", "O grupo químico antiparasitário informado é inválido."));
        }

        var query = _dbContext.PrincipiosAtivosAntiparasitarios
            .AsNoTracking()
            .Where(p => p.Ativo);

        if (grupoQuimico.HasValue)
        {
            query = query.Where(p => p.GrupoQuimico == grupoQuimico.Value);
        }

        var itens = await query
            .OrderBy(p => p.Nome)
            .ToListAsync(cancellationToken);

        var dtos = itens
            .Select(p => new PrincipioAtivoCatalogoDto(
                p.Id,
                p.Nome,
                p.GrupoQuimico,
                CatalogoAntiparasitariosPadrao.ObterRotuloGrupo(p.GrupoQuimico),
                p.TipoPrincipal,
                p.Descricao))
            .ToList();

        var termoNorm = CatalogoAntiparasitariosPadrao.NormalizarNome(termo);
        if (!string.IsNullOrEmpty(termoNorm))
        {
            dtos = dtos
                .Where(p =>
                    CatalogoAntiparasitariosPadrao.NormalizarNome(p.Nome).Contains(termoNorm, StringComparison.Ordinal)
                    || CatalogoAntiparasitariosPadrao.NormalizarNome(p.GrupoQuimicoRotulo).Contains(termoNorm, StringComparison.Ordinal)
                    || CatalogoAntiparasitariosPadrao.NormalizarNome(p.Descricao).Contains(termoNorm, StringComparison.Ordinal))
                .ToList();
        }

        return Result.Success<IReadOnlyList<PrincipioAtivoCatalogoDto>>(dtos);
    }

    /// <summary>
    /// Resolve o <see cref="GrupoQuimicoAntiparasitario"/> preservando a seleção explícita do usuário ou inferindo
    /// automaticamente pelo catálogo de princípios ativos no banco (com fallback em <see cref="CatalogoAntiparasitariosPadrao"/>).
    /// </summary>
    internal static async Task<GrupoQuimicoAntiparasitario?> ResolverGrupoQuimicoInternoAsync(
        VacinacaoDbContext dbContext,
        string? principioAtivo,
        GrupoQuimicoAntiparasitario? grupoInformado,
        CancellationToken cancellationToken)
    {
        if (grupoInformado.HasValue)
        {
            return grupoInformado;
        }

        var normalizado = CatalogoAntiparasitariosPadrao.NormalizarNome(principioAtivo);
        if (string.IsNullOrEmpty(normalizado))
        {
            return null;
        }

        var exato = await dbContext.PrincipiosAtivosAntiparasitarios
            .AsNoTracking()
            .Where(p => p.Ativo && p.NomeNormalizado == normalizado)
            .Select(p => (GrupoQuimicoAntiparasitario?)p.GrupoQuimico)
            .FirstOrDefaultAsync(cancellationToken);

        if (exato.HasValue)
        {
            return exato;
        }

        var ativosDb = await dbContext.PrincipiosAtivosAntiparasitarios
            .AsNoTracking()
            .Where(p => p.Ativo)
            .Select(p => new PrincipioAtivoCatalogoDto(
                p.Id,
                p.Nome,
                p.GrupoQuimico,
                CatalogoAntiparasitariosPadrao.ObterRotuloGrupo(p.GrupoQuimico),
                p.TipoPrincipal,
                p.Descricao))
            .ToListAsync(cancellationToken);

        return CatalogoAntiparasitariosPadrao.InferirGrupoQuimico(
            principioAtivo,
            ativosDb.Count > 0 ? ativosDb : null);
    }

    /// <inheritdoc />
    public async Task<Result<CalendarioRegionalResponseDto>> ObterCalendarioRegionalAsync(
        Guid usuarioId,
        string role,
        string? ufFiltro = null,
        int? anoReferencia = null,
        Guid? proprietarioId = null,
        CancellationToken cancellationToken = default)
    {
        var hoje = ObterDataHojeUtc();
        var ano = anoReferencia ?? hoje.Year;
        if (ano is < 2000 or > 2100)
        {
            return Result.Failure<CalendarioRegionalResponseDto>(
                Error.Validation("Vacinacao.AnoReferenciaInvalido", "O ano de referência informado é inválido."));
        }

        string? ufNormalizada = null;
        if (!string.IsNullOrWhiteSpace(ufFiltro))
        {
            ufNormalizada = ufFiltro.Trim().ToUpperInvariant();
            if (ufNormalizada.Length != 2)
            {
                return Result.Failure<CalendarioRegionalResponseDto>(
                    Error.Validation("Vacinacao.UfInvalida", "A sigla da UF deve conter exatamente 2 letras."));
            }
        }

        IReadOnlyList<AnimalResumoDto> animais;
        Guid? proprietarioAlvoId;

        if (string.Equals(role, VetAppRoles.Proprietario, StringComparison.Ordinal))
        {
            proprietarioAlvoId = usuarioId;
            var animaisResult = await _animaisModuleApi.ListarResumosAnimaisPorProprietarioAsync(usuarioId, cancellationToken);
            if (animaisResult.IsFailure)
            {
                return Result.Failure<CalendarioRegionalResponseDto>(animaisResult.Error);
            }

            animais = animaisResult.Value;
        }
        else if (string.Equals(role, VetAppRoles.Veterinario, StringComparison.Ordinal))
        {
            var idsResult = await _acessoModuleApi.ListarAnimaisAutorizadosAsync(usuarioId, cancellationToken);
            if (idsResult.IsFailure)
            {
                return Result.Failure<CalendarioRegionalResponseDto>(idsResult.Error);
            }

            var animaisResult = await _animaisModuleApi.ListarResumosAnimaisAsync(idsResult.Value, cancellationToken);
            if (animaisResult.IsFailure)
            {
                return Result.Failure<CalendarioRegionalResponseDto>(animaisResult.Error);
            }

            animais = proprietarioId.HasValue
                ? animaisResult.Value.Where(a => a.ProprietarioId == proprietarioId.Value).ToList()
                : animaisResult.Value;

            proprietarioAlvoId = proprietarioId
                ?? (animais.Select(a => a.ProprietarioId).Distinct().Count() == 1
                    ? animais[0].ProprietarioId
                    : null);
        }
        else
        {
            return Result.Failure<CalendarioRegionalResponseDto>(
                Error.Forbidden("Vacinacao.AcessoNegado", "Perfil sem permissão para consultar o calendário profilático."));
        }

        // Resolve a UF de referência: filtro explícito > UF cadastrada do proprietário > BR (nacional).
        var ufReferencia = ufNormalizada;
        if (string.IsNullOrWhiteSpace(ufReferencia) && proprietarioAlvoId.HasValue)
        {
            var usuarioResult = await _identidadeModuleApi.ObterResumoUsuarioAsync(proprietarioAlvoId.Value, cancellationToken);
            if (usuarioResult.IsSuccess && !string.IsNullOrWhiteSpace(usuarioResult.Value.Estado))
            {
                ufReferencia = usuarioResult.Value.Estado.Trim().ToUpperInvariant();
            }
        }

        ufReferencia ??= "BR";

        var especiesPresentes = animais.Select(a => a.Especie).Distinct().ToHashSet();

        var campanhasQuery = _dbContext.CampanhasProfilaticasRegionais
            .AsNoTracking()
            .Where(c => c.Ativa && (c.Uf == "BR" || c.Uf == ufReferencia));

        var campanhas = await campanhasQuery
            .OrderBy(c => c.MesInicio)
            .ThenByDescending(c => c.Obrigatoria)
            .ThenBy(c => c.NomeCampanha)
            .ToListAsync(cancellationToken);

        // Quando o rebanho já possui animais cadastrados, prioriza campanhas das espécies existentes no rebanho.
        if (especiesPresentes.Count > 0)
        {
            campanhas = campanhas
                .Where(c => especiesPresentes.Contains(c.EspecieAlvo))
                .ToList();
        }

        var animalIds = animais.Select(a => a.Id).ToArray();
        var vacinasNoAno = animalIds.Length == 0
            ? []
            : await _dbContext.RegistrosVacinasVermifugos
                .AsNoTracking()
                .Where(r => animalIds.Contains(r.AnimalId)
                            && r.Tipo == TipoAplicacaoSanitaria.Vacina
                            && r.DataAplicacao.Year == ano)
                .ToListAsync(cancellationToken);

        var itens = new List<ItemCalendarioRegionalDto>(campanhas.Count);

        foreach (var campanha in campanhas)
        {
            var elegiveis = animais
                .Where(a => AnimalElegivelParaCampanha(a, campanha))
                .ToList();

            var doencaNormalizada = VacinacaoValidacoes.NormalizarTextoBusca(campanha.DoencaAlvo);
            var vacinadosIds = new HashSet<Guid>();

            foreach (var animal in elegiveis)
            {
                var cumpriu = vacinasNoAno.Any(v =>
                    v.AnimalId == animal.Id
                    && DataDentroDaJanelaCampanha(v.DataAplicacao, campanha.MesInicio, campanha.MesFim)
                    && (v.CampanhaProfilaticaId == campanha.Id
                        || (!string.IsNullOrEmpty(doencaNormalizada)
                            && (VacinacaoValidacoes.NormalizarTextoBusca(v.NomeProduto).Contains(doencaNormalizada, StringComparison.Ordinal)
                                || VacinacaoValidacoes.NormalizarTextoBusca(v.PrincipioAtivo).Contains(doencaNormalizada, StringComparison.Ordinal)))));

                if (cumpriu)
                {
                    vacinadosIds.Add(animal.Id);
                }
            }

            var pendentes = elegiveis
                .Where(a => !vacinadosIds.Contains(a.Id))
                .Select(a => new AnimalPendenteCampanhaDto(a.Id, a.Nome, a.Especie, a.IdadeMeses))
                .ToList();

            var status = elegiveis.Count == 0
                ? StatusCampanhaProfilatica.Pendente
                : vacinadosIds.Count == elegiveis.Count
                    ? StatusCampanhaProfilatica.Cumprida
                    : vacinadosIds.Count > 0
                        ? StatusCampanhaProfilatica.EmAndamento
                        : StatusCampanhaProfilatica.Pendente;

            itens.Add(new ItemCalendarioRegionalDto(
                Campanha: new CampanhaProfilaticaDto(
                    campanha.Id,
                    campanha.NomeCampanha,
                    campanha.DoencaAlvo,
                    campanha.Uf,
                    campanha.EspecieAlvo,
                    campanha.MesInicio,
                    campanha.MesFim,
                    campanha.FaixaEtariaMinMeses,
                    campanha.FaixaEtariaMaxMeses,
                    campanha.Obrigatoria,
                    campanha.Observacoes),
                Status: status,
                TotalAnimaisElegiveis: elegiveis.Count,
                TotalAnimaisVacinados: vacinadosIds.Count,
                TotalAnimaisPendentes: pendentes.Count,
                AnimaisPendentes: pendentes));
        }

        return Result.Success(new CalendarioRegionalResponseDto(
            UfReferencia: ufReferencia,
            AnoReferencia: ano,
            Campanhas: itens));
    }

    internal static async Task<IReadOnlyList<CarenciaAtivaDto>> BuscarCarenciasAtivasInternoAsync(
        VacinacaoDbContext dbContext,
        Guid animalId,
        DateOnly hoje,
        CancellationToken cancellationToken)
    {
        var vacinas = await dbContext.RegistrosVacinasVermifugos
            .AsNoTracking()
            .Where(r => r.AnimalId == animalId
                        && ((r.DataLiberacaoCarne != null && r.DataLiberacaoCarne > hoje)
                            || (r.DataLiberacaoLeite != null && r.DataLiberacaoLeite > hoje)))
            .ToListAsync(cancellationToken);

        var medicamentos = await dbContext.RegistrosAplicacoesMedicamentos
            .AsNoTracking()
            .Where(m => m.AnimalId == animalId
                        && ((m.DataLiberacaoCarne != null && m.DataLiberacaoCarne > hoje)
                            || (m.DataLiberacaoLeite != null && m.DataLiberacaoLeite > hoje)))
            .ToListAsync(cancellationToken);

        var lista = new List<CarenciaAtivaDto>(vacinas.Count + medicamentos.Count);

        foreach (var v in vacinas)
        {
            lista.Add(new CarenciaAtivaDto(
                Origem: "VacinaVermifugo",
                RegistroId: v.Id,
                AnimalId: v.AnimalId,
                NomeProduto: v.NomeProduto,
                PrincipioAtivo: v.PrincipioAtivo,
                DataAplicacao: v.DataAplicacao,
                CarenciaCarneDias: v.CarenciaCarneDias,
                DataLiberacaoCarne: v.DataLiberacaoCarne,
                DiasRestantesCarne: VacinacaoValidacoes.CalcularDiasRestantesCarencia(v.DataLiberacaoCarne, hoje),
                CarenciaLeiteDias: v.CarenciaLeiteDias,
                DataLiberacaoLeite: v.DataLiberacaoLeite,
                DiasRestantesLeite: VacinacaoValidacoes.CalcularDiasRestantesCarencia(v.DataLiberacaoLeite, hoje)));
        }

        foreach (var m in medicamentos)
        {
            lista.Add(new CarenciaAtivaDto(
                Origem: "Medicamento",
                RegistroId: m.Id,
                AnimalId: m.AnimalId,
                NomeProduto: m.NomeProduto,
                PrincipioAtivo: m.PrincipioAtivo,
                DataAplicacao: m.DataAplicacao,
                CarenciaCarneDias: m.CarenciaCarneDias,
                DataLiberacaoCarne: m.DataLiberacaoCarne,
                DiasRestantesCarne: VacinacaoValidacoes.CalcularDiasRestantesCarencia(m.DataLiberacaoCarne, hoje),
                CarenciaLeiteDias: m.CarenciaLeiteDias,
                DataLiberacaoLeite: m.DataLiberacaoLeite,
                DiasRestantesLeite: VacinacaoValidacoes.CalcularDiasRestantesCarencia(m.DataLiberacaoLeite, hoje)));
        }

        return lista
            .OrderByDescending(c => Math.Max(c.DiasRestantesCarne, c.DiasRestantesLeite))
            .ThenByDescending(c => c.DataAplicacao)
            .ToList();
    }

    private static bool AnimalElegivelParaCampanha(AnimalResumoDto animal, CampanhaProfilaticaRegional campanha)
    {
        if (animal.Especie != campanha.EspecieAlvo)
        {
            return false;
        }

        var possuiRestricaoEtaria = campanha.FaixaEtariaMinMeses.HasValue || campanha.FaixaEtariaMaxMeses.HasValue;
        if (!possuiRestricaoEtaria)
        {
            return true;
        }

        if (!animal.IdadeMeses.HasValue)
        {
            return false;
        }

        if (campanha.FaixaEtariaMinMeses.HasValue && animal.IdadeMeses.Value < campanha.FaixaEtariaMinMeses.Value)
        {
            return false;
        }

        if (campanha.FaixaEtariaMaxMeses.HasValue && animal.IdadeMeses.Value > campanha.FaixaEtariaMaxMeses.Value)
        {
            return false;
        }

        return true;
    }

    private static bool DataDentroDaJanelaCampanha(DateOnly dataAplicacao, int mesInicio, int mesFim)
    {
        var mes = dataAplicacao.Month;
        return mesInicio <= mesFim
            ? mes >= mesInicio && mes <= mesFim
            : mes >= mesInicio || mes <= mesFim;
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
        var diasCarne = VacinacaoValidacoes.CalcularDiasRestantesCarencia(registro.DataLiberacaoCarne, hoje);
        var diasLeite = VacinacaoValidacoes.CalcularDiasRestantesCarencia(registro.DataLiberacaoLeite, hoje);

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
            Status: status,
            PrincipioAtivo: registro.PrincipioAtivo,
            GrupoQuimico: registro.GrupoQuimico,
            CarenciaCarneDias: registro.CarenciaCarneDias,
            CarenciaLeiteDias: registro.CarenciaLeiteDias,
            DataLiberacaoCarne: registro.DataLiberacaoCarne,
            DataLiberacaoLeite: registro.DataLiberacaoLeite,
            CarenciaCarneAtiva: diasCarne > 0,
            CarenciaLeiteAtiva: diasLeite > 0,
            CampanhaProfilaticaId: registro.CampanhaProfilaticaId);
    }

    private static RegistroAplicacaoMedicamentoDto MapearMedicamentoDto(RegistroAplicacaoMedicamento med, DateOnly hoje)
    {
        var diasCarne = VacinacaoValidacoes.CalcularDiasRestantesCarencia(med.DataLiberacaoCarne, hoje);
        var diasLeite = VacinacaoValidacoes.CalcularDiasRestantesCarencia(med.DataLiberacaoLeite, hoje);

        return new RegistroAplicacaoMedicamentoDto(
            Id: med.Id,
            AnimalId: med.AnimalId,
            NomeProduto: med.NomeProduto,
            PrincipioAtivo: med.PrincipioAtivo,
            GrupoQuimico: med.GrupoQuimico,
            DataAplicacao: med.DataAplicacao,
            DosagemAplicada: med.DosagemAplicada,
            CarenciaCarneDias: med.CarenciaCarneDias,
            CarenciaLeiteDias: med.CarenciaLeiteDias,
            DataLiberacaoCarne: med.DataLiberacaoCarne,
            DataLiberacaoLeite: med.DataLiberacaoLeite,
            CarenciaCarneAtiva: diasCarne > 0,
            CarenciaLeiteAtiva: diasLeite > 0,
            Observacoes: med.Observacoes,
            RegistradoPorUserId: med.RegistradoPorUserId);
    }
}

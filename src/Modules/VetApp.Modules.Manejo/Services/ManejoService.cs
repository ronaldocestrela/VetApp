using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Manejo.Data;
using VetApp.Modules.Manejo.Data.Entities;
using VetApp.Modules.Manejo.Validation;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Manejo;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Shared.Results;

namespace VetApp.Modules.Manejo.Services;

/// <summary>
/// Serviço principal do módulo <c>Manejo</c> responsável por lotes/piquetes, ações coletivas e histórico de pesagens/GMD.
/// Comunica-se com outros módulos exclusivamente via contratos públicos de DI.
/// </summary>
public sealed class ManejoService : IManejoService
{
    private readonly ManejoDbContext _dbContext;
    private readonly IAnimaisModuleApi _animaisModuleApi;
    private readonly IAcessoModuleApi _acessoModuleApi;
    private readonly IVacinacaoModuleApi _vacinacaoModuleApi;
    private readonly ICalculadoraGmdService _calculadoraGmd;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="ManejoService"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo Manejo.</param>
    /// <param name="animaisModuleApi">Contrato público do módulo Animais.</param>
    /// <param name="acessoModuleApi">Contrato público do módulo Acesso.</param>
    /// <param name="vacinacaoModuleApi">Contrato público do módulo Vacinação.</param>
    /// <param name="calculadoraGmd">Serviço de cálculo de GMD e detecção de perda de peso.</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    public ManejoService(
        ManejoDbContext dbContext,
        IAnimaisModuleApi animaisModuleApi,
        IAcessoModuleApi acessoModuleApi,
        IVacinacaoModuleApi vacinacaoModuleApi,
        ICalculadoraGmdService calculadoraGmd,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _animaisModuleApi = animaisModuleApi;
        _acessoModuleApi = acessoModuleApi;
        _vacinacaoModuleApi = vacinacaoModuleApi;
        _calculadoraGmd = calculadoraGmd;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public async Task<Result<LoteDto>> CriarLoteAsync(
        Guid proprietarioId,
        CriarLoteRequest request,
        CancellationToken cancellationToken = default)
    {
        var validacao = ManejoValidacoes.ValidarLote(
            request.Nome,
            request.PiqueteLocalizacao,
            request.EspeciePredominante,
            request.Observacoes);

        if (validacao.IsFailure)
        {
            return Result.Failure<LoteDto>(validacao.Error);
        }

        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var lote = new Lote
        {
            Id = Guid.NewGuid(),
            ProprietarioId = proprietarioId,
            Nome = request.Nome.Trim(),
            PiqueteLocalizacao = NormalizarOpcional(request.PiqueteLocalizacao),
            EspeciePredominante = request.EspeciePredominante,
            Observacoes = NormalizarOpcional(request.Observacoes),
            Ativo = true,
            DataCriacaoUtc = agoraUtc,
            DataAtualizacaoUtc = agoraUtc
        };

        _dbContext.Lotes.Add(lote);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(MapearLoteDto(lote, 0));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<LoteDto>>> ListarLotesAsync(
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        if (string.Equals(role, VetAppRoles.Proprietario, StringComparison.Ordinal))
        {
            var lotes = await _dbContext.Lotes
                .AsNoTracking()
                .Where(l => l.ProprietarioId == usuarioId && l.Ativo)
                .OrderBy(l => l.Nome)
                .Select(l => new LoteDto(
                    l.Id,
                    l.ProprietarioId,
                    l.Nome,
                    l.PiqueteLocalizacao,
                    l.EspeciePredominante,
                    l.Observacoes,
                    l.Ativo,
                    l.DataCriacaoUtc,
                    l.Animais.Count(a => a.DataSaidaUtc == null)))
                .ToListAsync(cancellationToken);

            return Result.Success<IReadOnlyList<LoteDto>>(lotes);
        }

        if (string.Equals(role, VetAppRoles.Veterinario, StringComparison.Ordinal))
        {
            var autorizadosResult = await _acessoModuleApi.ListarAnimaisAutorizadosAsync(usuarioId, cancellationToken);
            if (autorizadosResult.IsFailure)
            {
                return Result.Failure<IReadOnlyList<LoteDto>>(autorizadosResult.Error);
            }

            if (autorizadosResult.Value.Count == 0)
            {
                return Result.Success<IReadOnlyList<LoteDto>>([]);
            }

            var idsAutorizados = autorizadosResult.Value.ToArray();

            var lotesVet = await _dbContext.Lotes
                .AsNoTracking()
                .Where(l => l.Ativo && l.Animais.Any(a => a.DataSaidaUtc == null && idsAutorizados.Contains(a.AnimalId)))
                .OrderBy(l => l.Nome)
                .Select(l => new LoteDto(
                    l.Id,
                    l.ProprietarioId,
                    l.Nome,
                    l.PiqueteLocalizacao,
                    l.EspeciePredominante,
                    l.Observacoes,
                    l.Ativo,
                    l.DataCriacaoUtc,
                    l.Animais.Count(a => a.DataSaidaUtc == null && idsAutorizados.Contains(a.AnimalId))))
                .ToListAsync(cancellationToken);

            return Result.Success<IReadOnlyList<LoteDto>>(lotesVet);
        }

        return Result.Failure<IReadOnlyList<LoteDto>>(Error.Forbidden(
            "Manejo.PerfilNaoAutorizado",
            "Perfil sem permissão para consultar lotes."));
    }

    /// <inheritdoc />
    public async Task<Result<LoteDetalheDto>> ObterDetalheLoteAsync(
        Guid loteId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var lote = await _dbContext.Lotes
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == loteId && l.Ativo, cancellationToken);

        if (lote is null)
        {
            return Result.Failure<LoteDetalheDto>(Error.NotFound("Manejo.LoteNaoEncontrado", "Lote não encontrado."));
        }

        var vinculosAtivos = await _dbContext.LotesAnimais
            .AsNoTracking()
            .Where(la => la.LoteId == loteId && la.DataSaidaUtc == null)
            .OrderBy(la => la.DataEntradaUtc)
            .ToListAsync(cancellationToken);

        if (string.Equals(role, VetAppRoles.Proprietario, StringComparison.Ordinal))
        {
            if (lote.ProprietarioId != usuarioId)
            {
                return Result.Failure<LoteDetalheDto>(Error.Forbidden(
                    "Manejo.AcessoNegadoLote",
                    "Você não possui permissão para acessar este lote."));
            }
        }
        else if (string.Equals(role, VetAppRoles.Veterinario, StringComparison.Ordinal))
        {
            var autorizadosResult = await _acessoModuleApi.ListarAnimaisAutorizadosAsync(usuarioId, cancellationToken);
            if (autorizadosResult.IsFailure)
            {
                return Result.Failure<LoteDetalheDto>(autorizadosResult.Error);
            }

            var setAutorizados = autorizadosResult.Value.ToHashSet();
            vinculosAtivos = vinculosAtivos.Where(v => setAutorizados.Contains(v.AnimalId)).ToList();

            if (vinculosAtivos.Count == 0)
            {
                return Result.Failure<LoteDetalheDto>(Error.Forbidden(
                    "Manejo.AcessoNegadoLote",
                    "Você não possui animais autorizados ativos neste lote."));
            }
        }
        else
        {
            return Result.Failure<LoteDetalheDto>(Error.Forbidden(
                "Manejo.PerfilNaoAutorizado",
                "Perfil sem permissão para acessar lotes."));
        }

        var animalIds = vinculosAtivos.Select(v => v.AnimalId).ToArray();
        var resumosResult = await _animaisModuleApi.ListarResumosAnimaisAsync(animalIds, cancellationToken);
        if (resumosResult.IsFailure)
        {
            return Result.Failure<LoteDetalheDto>(resumosResult.Error);
        }

        var resumosPorId = resumosResult.Value.ToDictionary(r => r.Id);
        var animaisDto = vinculosAtivos
            .Where(v => resumosPorId.ContainsKey(v.AnimalId))
            .Select(v =>
            {
                var resumo = resumosPorId[v.AnimalId];
                return new LoteAnimalItemDto(
                    AnimalId: resumo.Id,
                    NomeAnimal: resumo.Nome,
                    Especie: resumo.Especie,
                    Raca: resumo.Raca,
                    PesoAtualKg: resumo.PesoKg,
                    DataEntradaUtc: v.DataEntradaUtc);
            })
            .OrderBy(a => a.NomeAnimal)
            .ToList();

        var ultimasOperacoes = await _dbContext.OperacoesManejoLote
            .AsNoTracking()
            .Where(o => o.LoteId == loteId)
            .OrderByDescending(o => o.DataOperacao)
            .ThenByDescending(o => o.RegistradoEmUtc)
            .Take(20)
            .Select(o => new OperacaoManejoLoteDto(
                o.Id,
                o.LoteId,
                o.TipoOperacao,
                o.ExecutadoPorUserId,
                o.DataOperacao,
                o.TotalAnimaisAfetados,
                o.ResumoObservacoes,
                o.RegistradoEmUtc))
            .ToListAsync(cancellationToken);

        return Result.Success(new LoteDetalheDto(
            Lote: MapearLoteDto(lote, animaisDto.Count),
            Animais: animaisDto,
            UltimasOperacoes: ultimasOperacoes));
    }

    /// <inheritdoc />
    public async Task<Result<LoteDto>> AtualizarLoteAsync(
        Guid loteId,
        Guid proprietarioId,
        AtualizarLoteRequest request,
        CancellationToken cancellationToken = default)
    {
        var validacao = ManejoValidacoes.ValidarLote(
            request.Nome,
            request.PiqueteLocalizacao,
            request.EspeciePredominante,
            request.Observacoes);

        if (validacao.IsFailure)
        {
            return Result.Failure<LoteDto>(validacao.Error);
        }

        var lote = await _dbContext.Lotes
            .FirstOrDefaultAsync(l => l.Id == loteId && l.Ativo, cancellationToken);

        if (lote is null)
        {
            return Result.Failure<LoteDto>(Error.NotFound("Manejo.LoteNaoEncontrado", "Lote não encontrado."));
        }

        if (lote.ProprietarioId != proprietarioId)
        {
            return Result.Failure<LoteDto>(Error.Forbidden(
                "Manejo.AcessoNegadoLote",
                "Apenas o proprietário dono do lote pode atualizá-lo."));
        }

        lote.Nome = request.Nome.Trim();
        lote.PiqueteLocalizacao = NormalizarOpcional(request.PiqueteLocalizacao);
        lote.EspeciePredominante = request.EspeciePredominante;
        lote.Observacoes = NormalizarOpcional(request.Observacoes);
        lote.DataAtualizacaoUtc = _timeProvider.GetUtcNow().UtcDateTime;

        await _dbContext.SaveChangesAsync(cancellationToken);

        var totalAtivos = await _dbContext.LotesAnimais
            .CountAsync(la => la.LoteId == loteId && la.DataSaidaUtc == null, cancellationToken);

        return Result.Success(MapearLoteDto(lote, totalAtivos));
    }

    /// <inheritdoc />
    public async Task<Result> InativarLoteAsync(
        Guid loteId,
        Guid proprietarioId,
        CancellationToken cancellationToken = default)
    {
        var lote = await _dbContext.Lotes
            .FirstOrDefaultAsync(l => l.Id == loteId && l.Ativo, cancellationToken);

        if (lote is null)
        {
            return Result.Failure(Error.NotFound("Manejo.LoteNaoEncontrado", "Lote não encontrado."));
        }

        if (lote.ProprietarioId != proprietarioId)
        {
            return Result.Failure(Error.Forbidden(
                "Manejo.AcessoNegadoLote",
                "Apenas o proprietário dono do lote pode inativá-lo."));
        }

        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        lote.Ativo = false;
        lote.DataAtualizacaoUtc = agoraUtc;

        // Encerra vínculos ativos para não deixar animais presos em um lote inativado.
        var vinculosAtivos = await _dbContext.LotesAnimais
            .Where(la => la.LoteId == loteId && la.DataSaidaUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var vinculo in vinculosAtivos)
        {
            vinculo.DataSaidaUtc = agoraUtc;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<ResultadoMovimentacaoLoteDto>> AdicionarAnimaisAsync(
        Guid loteId,
        Guid proprietarioId,
        GerenciarAnimaisLoteRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.AnimalIds is null || request.AnimalIds.Count == 0)
        {
            return Result.Failure<ResultadoMovimentacaoLoteDto>(Error.Validation(
                "Manejo.AnimaisObrigatorios",
                "Informe ao menos um animal para vincular ao lote."));
        }

        var lote = await _dbContext.Lotes
            .FirstOrDefaultAsync(l => l.Id == loteId && l.Ativo, cancellationToken);

        if (lote is null)
        {
            return Result.Failure<ResultadoMovimentacaoLoteDto>(Error.NotFound("Manejo.LoteNaoEncontrado", "Lote não encontrado."));
        }

        if (lote.ProprietarioId != proprietarioId)
        {
            return Result.Failure<ResultadoMovimentacaoLoteDto>(Error.Forbidden(
                "Manejo.AcessoNegadoLote",
                "Apenas o proprietário dono do lote pode vincular animais."));
        }

        var idsDistintos = request.AnimalIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (idsDistintos.Length == 0)
        {
            return Result.Failure<ResultadoMovimentacaoLoteDto>(Error.Validation(
                "Manejo.AnimaisObrigatorios",
                "Informe ao menos um identificador de animal válido."));
        }

        var resumosResult = await _animaisModuleApi.ListarResumosAnimaisAsync(idsDistintos, cancellationToken);
        if (resumosResult.IsFailure)
        {
            return Result.Failure<ResultadoMovimentacaoLoteDto>(resumosResult.Error);
        }

        var resumosPorId = resumosResult.Value.ToDictionary(r => r.Id);
        foreach (var animalId in idsDistintos)
        {
            if (!resumosPorId.TryGetValue(animalId, out var resumo))
            {
                return Result.Failure<ResultadoMovimentacaoLoteDto>(Error.NotFound(
                    "Animais.NaoEncontrado",
                    $"Animal '{animalId}' não encontrado ou inativo."));
            }

            if (resumo.ProprietarioId != proprietarioId)
            {
                return Result.Failure<ResultadoMovimentacaoLoteDto>(Error.Forbidden(
                    "Manejo.AnimalOutroProprietario",
                    "Todos os animais vinculados ao lote devem pertencer ao proprietário dono do lote."));
            }
        }

        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var vinculosAtivosExistentes = await _dbContext.LotesAnimais
            .Where(la => idsDistintos.Contains(la.AnimalId) && la.DataSaidaUtc == null)
            .ToListAsync(cancellationToken);

        var encerrados = 0;
        var movimentados = 0;

        foreach (var animalId in idsDistintos)
        {
            var vinculoAtual = vinculosAtivosExistentes.FirstOrDefault(v => v.AnimalId == animalId);
            if (vinculoAtual is not null)
            {
                if (vinculoAtual.LoteId == loteId)
                {
                    // Animal já está ativo neste mesmo lote; operação idempotente.
                    continue;
                }

                // Regra de negócio: 1 lote ativo por vez — encerra o vínculo anterior preservando o histórico.
                vinculoAtual.DataSaidaUtc = agoraUtc;
                encerrados++;
            }

            _dbContext.LotesAnimais.Add(new LoteAnimal
            {
                Id = Guid.NewGuid(),
                LoteId = loteId,
                AnimalId = animalId,
                DataEntradaUtc = agoraUtc
            });
            movimentados++;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(new ResultadoMovimentacaoLoteDto(
            LoteId: loteId,
            TotalMovimentados: movimentados,
            TotalEncerradosEmOutrosLotes: encerrados));
    }

    /// <inheritdoc />
    public async Task<Result> RemoverAnimalAsync(
        Guid loteId,
        Guid animalId,
        Guid proprietarioId,
        CancellationToken cancellationToken = default)
    {
        var lote = await _dbContext.Lotes
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == loteId && l.Ativo, cancellationToken);

        if (lote is null)
        {
            return Result.Failure(Error.NotFound("Manejo.LoteNaoEncontrado", "Lote não encontrado."));
        }

        if (lote.ProprietarioId != proprietarioId)
        {
            return Result.Failure(Error.Forbidden(
                "Manejo.AcessoNegadoLote",
                "Apenas o proprietário dono do lote pode remover animais."));
        }

        var vinculo = await _dbContext.LotesAnimais
            .FirstOrDefaultAsync(la => la.LoteId == loteId && la.AnimalId == animalId && la.DataSaidaUtc == null, cancellationToken);

        if (vinculo is null)
        {
            return Result.Failure(Error.NotFound(
                "Manejo.AnimalNaoVinculadoAoLote",
                "O animal informado não está ativo neste lote."));
        }

        vinculo.DataSaidaUtc = _timeProvider.GetUtcNow().UtcDateTime;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<ResultadoMovimentacaoLoteDto>> TransferirAnimaisAsync(
        Guid loteOrigemId,
        Guid proprietarioId,
        TransferirAnimaisLoteRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request.LoteDestinoId == Guid.Empty)
        {
            return Result.Failure<ResultadoMovimentacaoLoteDto>(Error.Validation(
                "Manejo.LoteDestinoObrigatorio",
                "O lote de destino é obrigatório."));
        }

        if (request.LoteDestinoId == loteOrigemId)
        {
            return Result.Failure<ResultadoMovimentacaoLoteDto>(Error.Validation(
                "Manejo.LoteDestinoIgualOrigem",
                "O lote de destino deve ser diferente do lote de origem."));
        }

        if (request.AnimalIds is null || request.AnimalIds.Count == 0)
        {
            return Result.Failure<ResultadoMovimentacaoLoteDto>(Error.Validation(
                "Manejo.AnimaisObrigatorios",
                "Informe ao menos um animal para transferir."));
        }

        var loteOrigem = await _dbContext.Lotes
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == loteOrigemId && l.Ativo, cancellationToken);

        if (loteOrigem is null)
        {
            return Result.Failure<ResultadoMovimentacaoLoteDto>(Error.NotFound("Manejo.LoteNaoEncontrado", "Lote de origem não encontrado."));
        }

        var loteDestino = await _dbContext.Lotes
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == request.LoteDestinoId && l.Ativo, cancellationToken);

        if (loteDestino is null)
        {
            return Result.Failure<ResultadoMovimentacaoLoteDto>(Error.NotFound("Manejo.LoteDestinoNaoEncontrado", "Lote de destino não encontrado."));
        }

        if (loteOrigem.ProprietarioId != proprietarioId || loteDestino.ProprietarioId != proprietarioId)
        {
            return Result.Failure<ResultadoMovimentacaoLoteDto>(Error.Forbidden(
                "Manejo.AcessoNegadoLote",
                "Apenas o proprietário dono dos lotes de origem e destino pode transferir animais."));
        }

        var idsDistintos = request.AnimalIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        var vinculosOrigem = await _dbContext.LotesAnimais
            .Where(la => la.LoteId == loteOrigemId && idsDistintos.Contains(la.AnimalId) && la.DataSaidaUtc == null)
            .ToListAsync(cancellationToken);

        if (vinculosOrigem.Count != idsDistintos.Length)
        {
            return Result.Failure<ResultadoMovimentacaoLoteDto>(Error.Validation(
                "Manejo.AnimaisForaDoLoteOrigem",
                "Um ou mais animais informados não estão ativos no lote de origem."));
        }

        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        foreach (var vinculo in vinculosOrigem)
        {
            vinculo.DataSaidaUtc = agoraUtc;
            _dbContext.LotesAnimais.Add(new LoteAnimal
            {
                Id = Guid.NewGuid(),
                LoteId = request.LoteDestinoId,
                AnimalId = vinculo.AnimalId,
                DataEntradaUtc = agoraUtc
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(new ResultadoMovimentacaoLoteDto(
            LoteId: request.LoteDestinoId,
            TotalMovimentados: vinculosOrigem.Count,
            TotalEncerradosEmOutrosLotes: vinculosOrigem.Count));
    }

    /// <inheritdoc />
    public async Task<Result<OperacaoManejoLoteDto>> AplicarSanitarioLoteAsync(
        Guid loteId,
        Guid usuarioId,
        string role,
        AplicarSanitarioLoteRequest request,
        CancellationToken cancellationToken = default)
    {
        var lote = await _dbContext.Lotes
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == loteId && l.Ativo, cancellationToken);

        if (lote is null)
        {
            return Result.Failure<OperacaoManejoLoteDto>(Error.NotFound("Manejo.LoteNaoEncontrado", "Lote não encontrado."));
        }

        var animaisAlvoResult = await ResolverEAutorizarAnimaisParaEdicaoNoLoteAsync(
            lote,
            usuarioId,
            role,
            request.AnimalIds,
            cancellationToken);

        if (animaisAlvoResult.IsFailure)
        {
            return Result.Failure<OperacaoManejoLoteDto>(animaisAlvoResult.Error);
        }

        var animaisAlvo = animaisAlvoResult.Value;

        var vacinaRequest = new CriarRegistroVacinaRequest(
            Tipo: request.Tipo,
            NomeProduto: request.NomeProduto,
            DataAplicacao: request.DataAplicacao,
            ProximaDose: request.ProximaDose,
            Observacoes: request.Observacoes,
            PrincipioAtivo: request.PrincipioAtivo,
            GrupoQuimico: request.GrupoQuimico,
            CarenciaCarneDias: request.CarenciaCarneDias,
            CarenciaLeiteDias: request.CarenciaLeiteDias,
            CampanhaProfilaticaId: request.CampanhaProfilaticaId);

        var registroLoteResult = await _vacinacaoModuleApi.RegistrarEmLoteAsync(
            animaisAlvo,
            usuarioId,
            vacinaRequest,
            cancellationToken);

        if (registroLoteResult.IsFailure)
        {
            return Result.Failure<OperacaoManejoLoteDto>(registroLoteResult.Error);
        }

        var tipoOperacao = request.Tipo == TipoAplicacaoSanitaria.Vacina
            ? TipoOperacaoManejo.Vacinacao
            : TipoOperacaoManejo.Vermifugacao;

        var resumo = string.IsNullOrWhiteSpace(request.Observacoes)
            ? $"{request.NomeProduto.Trim()} ({animaisAlvo.Count} animal(is))"
            : $"{request.NomeProduto.Trim()} — {request.Observacoes.Trim()}";

        if (resumo.Length > 500)
        {
            resumo = resumo[..500];
        }

        var operacao = new OperacaoManejoLote
        {
            Id = Guid.NewGuid(),
            LoteId = loteId,
            TipoOperacao = tipoOperacao,
            ExecutadoPorUserId = usuarioId,
            DataOperacao = request.DataAplicacao,
            TotalAnimaisAfetados = animaisAlvo.Count,
            ResumoObservacoes = resumo,
            RegistradoEmUtc = _timeProvider.GetUtcNow().UtcDateTime
        };

        _dbContext.OperacoesManejoLote.Add(operacao);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(MapearOperacaoDto(operacao));
    }

    /// <inheritdoc />
    public async Task<Result<OperacaoManejoLoteDto>> RegistrarPesagensLoteAsync(
        Guid loteId,
        Guid usuarioId,
        string role,
        RegistrarPesagensLoteRequest request,
        CancellationToken cancellationToken = default)
    {
        var hoje = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var validacao = ManejoValidacoes.ValidarPesagensLote(request, hoje);
        if (validacao.IsFailure)
        {
            return Result.Failure<OperacaoManejoLoteDto>(validacao.Error);
        }

        var lote = await _dbContext.Lotes
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == loteId && l.Ativo, cancellationToken);

        if (lote is null)
        {
            return Result.Failure<OperacaoManejoLoteDto>(Error.NotFound("Manejo.LoteNaoEncontrado", "Lote não encontrado."));
        }

        List<PesagemAnimalLoteItemRequest> itensPesagem;

        if (request.PesagensIndividuais is { Count: > 0 })
        {
            var idsUnicos = request.PesagensIndividuais.Select(i => i.AnimalId).Distinct().ToList();
            if (idsUnicos.Count != request.PesagensIndividuais.Count)
            {
                return Result.Failure<OperacaoManejoLoteDto>(Error.Validation(
                    "Manejo.AnimalDuplicadoNaPesagemLote",
                    "Um mesmo animal não pode aparecer mais de uma vez na mesma operação de pesagem em lote."));
            }

            var autorizacaoResult = await ResolverEAutorizarAnimaisParaEdicaoNoLoteAsync(
                lote,
                usuarioId,
                role,
                idsUnicos,
                cancellationToken);

            if (autorizacaoResult.IsFailure)
            {
                return Result.Failure<OperacaoManejoLoteDto>(autorizacaoResult.Error);
            }

            itensPesagem = request.PesagensIndividuais.ToList();
        }
        else
        {
            var autorizacaoResult = await ResolverEAutorizarAnimaisParaEdicaoNoLoteAsync(
                lote,
                usuarioId,
                role,
                null,
                cancellationToken);

            if (autorizacaoResult.IsFailure)
            {
                return Result.Failure<OperacaoManejoLoteDto>(autorizacaoResult.Error);
            }

            itensPesagem = autorizacaoResult.Value
                .Select(animalId => new PesagemAnimalLoteItemRequest(animalId, request.PesoMedioEstimadoKg!.Value, request.Observacoes))
                .ToList();
        }

        var animalIds = itensPesagem.Select(i => i.AnimalId).ToArray();

        // Regra de negócio: rejeita se qualquer animal do lote já possuir pesagem registrada na mesma data.
        var jaPesadosNaData = await _dbContext.RegistrosPesagens
            .AsNoTracking()
            .Where(p => animalIds.Contains(p.AnimalId) && p.DataPesagem == request.DataPesagem)
            .Select(p => p.AnimalId)
            .ToListAsync(cancellationToken);

        if (jaPesadosNaData.Count > 0)
        {
            return Result.Failure<OperacaoManejoLoteDto>(Error.Validation(
                "Manejo.PesagemDuplicadaNaData",
                $"Já existe pesagem registrada na data {request.DataPesagem:dd/MM/yyyy} para {jaPesadosNaData.Count} animal(is) selecionado(s)."));
        }

        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        foreach (var item in itensPesagem)
        {
            _dbContext.RegistrosPesagens.Add(new RegistroPesagem
            {
                Id = Guid.NewGuid(),
                AnimalId = item.AnimalId,
                LoteId = loteId,
                PesoKg = item.PesoKg,
                DataPesagem = request.DataPesagem,
                Observacoes = NormalizarOpcional(item.Observacoes ?? request.Observacoes),
                RegistradoPorUserId = usuarioId,
                RegistradoEmUtc = agoraUtc
            });
        }

        var resumo = string.IsNullOrWhiteSpace(request.Observacoes)
            ? $"Pesagem coletiva de {itensPesagem.Count} animal(is)"
            : request.Observacoes.Trim();

        var operacao = new OperacaoManejoLote
        {
            Id = Guid.NewGuid(),
            LoteId = loteId,
            TipoOperacao = TipoOperacaoManejo.Pesagem,
            ExecutadoPorUserId = usuarioId,
            DataOperacao = request.DataPesagem,
            TotalAnimaisAfetados = itensPesagem.Count,
            ResumoObservacoes = resumo.Length > 500 ? resumo[..500] : resumo,
            RegistradoEmUtc = agoraUtc
        };

        _dbContext.OperacoesManejoLote.Add(operacao);
        await _dbContext.SaveChangesAsync(cancellationToken);

        // Atualiza o peso atual no módulo Animais apenas para os animais em que esta pesagem é a mais recente.
        await SincronizarPesoAtualSeMaisRecenteAsync(
            itensPesagem.ToDictionary(i => i.AnimalId, i => (i.PesoKg, request.DataPesagem)),
            cancellationToken);

        return Result.Success(MapearOperacaoDto(operacao));
    }

    /// <inheritdoc />
    public async Task<Result<RegistroPesagemDto>> RegistrarPesagemIndividualAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        RegistrarPesagemRequest request,
        CancellationToken cancellationToken = default)
    {
        var hoje = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var validacao = ManejoValidacoes.ValidarPesagem(request.PesoKg, request.DataPesagem, request.Observacoes, hoje);
        if (validacao.IsFailure)
        {
            return Result.Failure<RegistroPesagemDto>(validacao.Error);
        }

        var acessoResult = await ValidarAcessoAnimalAsync(animalId, usuarioId, role, requerEdicao: true, cancellationToken);
        if (acessoResult.IsFailure)
        {
            return Result.Failure<RegistroPesagemDto>(acessoResult.Error);
        }

        // Idempotência para retentativas da fila offline SQLite WASM via ClientRequestId.
        if (request.ClientRequestId.HasValue)
        {
            var existentePorClientId = await _dbContext.RegistrosPesagens
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    p => p.ClientRequestId == request.ClientRequestId.Value && p.AnimalId == animalId,
                    cancellationToken);

            if (existentePorClientId is not null)
            {
                return Result.Success(MapearPesagemDto(existentePorClientId));
            }
        }

        // Regra de negócio: apenas 1 pesagem oficial por animal por data para preservar o cálculo de GMD.
        var existeNaData = await _dbContext.RegistrosPesagens
            .AsNoTracking()
            .AnyAsync(p => p.AnimalId == animalId && p.DataPesagem == request.DataPesagem, cancellationToken);

        if (existeNaData)
        {
            return Result.Failure<RegistroPesagemDto>(Error.Validation(
                "Manejo.PesagemDuplicadaNaData",
                $"Já existe uma pesagem registrada para este animal na data {request.DataPesagem:dd/MM/yyyy}."));
        }

        // Resolve ou valida o LoteId associado à pesagem para rastreabilidade zootécnica.
        var loteIdResolvido = request.LoteId;
        if (loteIdResolvido.HasValue)
        {
            var loteValido = await _dbContext.Lotes
                .AsNoTracking()
                .AnyAsync(
                    l => l.Id == loteIdResolvido.Value && l.Ativo && l.ProprietarioId == acessoResult.Value.ProprietarioId,
                    cancellationToken);

            if (!loteValido)
            {
                return Result.Failure<RegistroPesagemDto>(Error.NotFound(
                    "Manejo.LoteNaoEncontrado",
                    "Lote informado na pesagem não encontrado ou inativo."));
            }
        }
        else
        {
            loteIdResolvido = await _dbContext.LotesAnimais
                .AsNoTracking()
                .Where(la => la.AnimalId == animalId && la.DataSaidaUtc == null)
                .Select(la => (Guid?)la.LoteId)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var pesagem = new RegistroPesagem
        {
            Id = Guid.NewGuid(),
            AnimalId = animalId,
            LoteId = loteIdResolvido,
            PesoKg = request.PesoKg,
            DataPesagem = request.DataPesagem,
            Observacoes = NormalizarOpcional(request.Observacoes),
            RegistradoPorUserId = usuarioId,
            ClientRequestId = request.ClientRequestId,
            RegistradoEmUtc = _timeProvider.GetUtcNow().UtcDateTime
        };

        _dbContext.RegistrosPesagens.Add(pesagem);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await SincronizarPesoAtualSeMaisRecenteAsync(
            new Dictionary<Guid, (decimal PesoKg, DateOnly DataPesagem)>
            {
                [animalId] = (pesagem.PesoKg, pesagem.DataPesagem)
            },
            cancellationToken);

        return Result.Success(MapearPesagemDto(pesagem));
    }

    /// <inheritdoc />
    public async Task<Result<RegistroPesagemDto>> AtualizarPesagemAsync(
        Guid animalId,
        Guid pesagemId,
        Guid usuarioId,
        string role,
        AtualizarPesagemRequest request,
        CancellationToken cancellationToken = default)
    {
        var hoje = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var validacao = ManejoValidacoes.ValidarPesagem(request.PesoKg, request.DataPesagem, request.Observacoes, hoje);
        if (validacao.IsFailure)
        {
            return Result.Failure<RegistroPesagemDto>(validacao.Error);
        }

        var acessoResult = await ValidarAcessoAnimalAsync(animalId, usuarioId, role, requerEdicao: true, cancellationToken);
        if (acessoResult.IsFailure)
        {
            return Result.Failure<RegistroPesagemDto>(acessoResult.Error);
        }

        var pesagem = await _dbContext.RegistrosPesagens
            .FirstOrDefaultAsync(p => p.Id == pesagemId && p.AnimalId == animalId, cancellationToken);

        if (pesagem is null)
        {
            return Result.Failure<RegistroPesagemDto>(Error.NotFound("Manejo.PesagemNaoEncontrada", "Registro de pesagem não encontrado."));
        }

        var ehProprietarioDono = string.Equals(role, VetAppRoles.Proprietario, StringComparison.Ordinal)
                                 && acessoResult.Value.ProprietarioId == usuarioId;

        if (!ehProprietarioDono && pesagem.RegistradoPorUserId != usuarioId)
        {
            return Result.Failure<RegistroPesagemDto>(Error.Forbidden(
                "Manejo.EdicaoPesagemNegada",
                "Apenas o proprietário do animal ou o autor do registro pode editar esta pesagem."));
        }

        if (request.DataPesagem != pesagem.DataPesagem)
        {
            var conflitoData = await _dbContext.RegistrosPesagens
                .AsNoTracking()
                .AnyAsync(
                    p => p.AnimalId == animalId && p.DataPesagem == request.DataPesagem && p.Id != pesagemId,
                    cancellationToken);

            if (conflitoData)
            {
                return Result.Failure<RegistroPesagemDto>(Error.Validation(
                    "Manejo.PesagemDuplicadaNaData",
                    $"Já existe uma pesagem registrada para este animal na data {request.DataPesagem:dd/MM/yyyy}."));
            }
        }

        pesagem.PesoKg = request.PesoKg;
        pesagem.DataPesagem = request.DataPesagem;
        pesagem.Observacoes = NormalizarOpcional(request.Observacoes);

        await _dbContext.SaveChangesAsync(cancellationToken);
        await RessincronizarPesoAtualComUltimaPesagemAsync(animalId, cancellationToken);

        return Result.Success(MapearPesagemDto(pesagem));
    }

    /// <inheritdoc />
    public async Task<Result> ExcluirPesagemAsync(
        Guid animalId,
        Guid pesagemId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var acessoResult = await ValidarAcessoAnimalAsync(animalId, usuarioId, role, requerEdicao: true, cancellationToken);
        if (acessoResult.IsFailure)
        {
            return Result.Failure(acessoResult.Error);
        }

        var pesagem = await _dbContext.RegistrosPesagens
            .FirstOrDefaultAsync(p => p.Id == pesagemId && p.AnimalId == animalId, cancellationToken);

        if (pesagem is null)
        {
            return Result.Failure(Error.NotFound("Manejo.PesagemNaoEncontrada", "Registro de pesagem não encontrado."));
        }

        var ehProprietarioDono = string.Equals(role, VetAppRoles.Proprietario, StringComparison.Ordinal)
                                 && acessoResult.Value.ProprietarioId == usuarioId;

        if (!ehProprietarioDono && pesagem.RegistradoPorUserId != usuarioId)
        {
            return Result.Failure(Error.Forbidden(
                "Manejo.ExclusaoPesagemNegada",
                "Apenas o proprietário do animal ou o autor do registro pode excluir esta pesagem."));
        }

        _dbContext.RegistrosPesagens.Remove(pesagem);
        await _dbContext.SaveChangesAsync(cancellationToken);

        // Ressincroniza o peso atual no módulo Animais com a nova pesagem mais recente (se existir).
        await RessincronizarPesoAtualComUltimaPesagemAsync(animalId, cancellationToken);

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<CurvaGmdResponseDto>> ObterCurvaGmdAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        DateOnly? inicio = null,
        DateOnly? fim = null,
        decimal? limiarPerdaPercentual = null,
        CancellationToken cancellationToken = default)
    {
        if (inicio.HasValue && fim.HasValue && inicio.Value > fim.Value)
        {
            return Result.Failure<CurvaGmdResponseDto>(Error.Validation(
                "Manejo.PeriodoInvalido",
                "A data inicial não pode ser maior que a data final."));
        }

        if (limiarPerdaPercentual.HasValue && limiarPerdaPercentual.Value <= 0m)
        {
            return Result.Failure<CurvaGmdResponseDto>(Error.Validation(
                "Manejo.LimiarPerdaInvalido",
                "O limiar percentual de perda de peso deve ser maior que zero."));
        }

        var acessoResult = await ValidarAcessoAnimalAsync(animalId, usuarioId, role, requerEdicao: false, cancellationToken);
        if (acessoResult.IsFailure)
        {
            return Result.Failure<CurvaGmdResponseDto>(acessoResult.Error);
        }

        var query = _dbContext.RegistrosPesagens
            .AsNoTracking()
            .Where(p => p.AnimalId == animalId);

        if (inicio.HasValue)
        {
            query = query.Where(p => p.DataPesagem >= inicio.Value);
        }

        if (fim.HasValue)
        {
            query = query.Where(p => p.DataPesagem <= fim.Value);
        }

        var pesagens = await query
            .OrderBy(p => p.DataPesagem)
            .ToListAsync(cancellationToken);

        var curva = _calculadoraGmd.Calcular(
            animalId,
            acessoResult.Value.Nome,
            pesagens,
            limiarPerdaPercentual ?? ManejoValidacoes.LimiarPerdaPercentualPadrao);

        return Result.Success(curva);
    }

    private async Task<Result<IReadOnlyList<Guid>>> ResolverEAutorizarAnimaisParaEdicaoNoLoteAsync(
        Lote lote,
        Guid usuarioId,
        string role,
        IReadOnlyList<Guid>? animalIdsSolicitados,
        CancellationToken cancellationToken)
    {
        var animaisAtivosNoLote = await _dbContext.LotesAnimais
            .AsNoTracking()
            .Where(la => la.LoteId == lote.Id && la.DataSaidaUtc == null)
            .Select(la => la.AnimalId)
            .ToListAsync(cancellationToken);

        if (animaisAtivosNoLote.Count == 0)
        {
            return Result.Failure<IReadOnlyList<Guid>>(Error.Validation(
                "Manejo.LoteSemAnimais",
                "O lote não possui animais ativos para executar esta operação."));
        }

        var setAtivos = animaisAtivosNoLote.ToHashSet();

        if (string.Equals(role, VetAppRoles.Proprietario, StringComparison.Ordinal))
        {
            if (lote.ProprietarioId != usuarioId)
            {
                return Result.Failure<IReadOnlyList<Guid>>(Error.Forbidden(
                    "Manejo.AcessoNegadoLote",
                    "Você não possui permissão para operar neste lote."));
            }

            if (animalIdsSolicitados is { Count: > 0 })
            {
                var distintos = animalIdsSolicitados.Distinct().ToList();
                if (distintos.Any(id => !setAtivos.Contains(id)))
                {
                    return Result.Failure<IReadOnlyList<Guid>>(Error.Validation(
                        "Manejo.AnimaisForaDoLote",
                        "Um ou mais animais informados não estão ativos neste lote."));
                }

                return Result.Success<IReadOnlyList<Guid>>(distintos);
            }

            return Result.Success<IReadOnlyList<Guid>>(animaisAtivosNoLote);
        }

        if (string.Equals(role, VetAppRoles.Veterinario, StringComparison.Ordinal))
        {
            var autorizadosResult = await _acessoModuleApi.ListarAnimaisAutorizadosAsync(usuarioId, cancellationToken);
            if (autorizadosResult.IsFailure)
            {
                return Result.Failure<IReadOnlyList<Guid>>(autorizadosResult.Error);
            }

            var setAutorizados = autorizadosResult.Value.ToHashSet();
            List<Guid> candidatos;

            if (animalIdsSolicitados is { Count: > 0 })
            {
                candidatos = animalIdsSolicitados.Distinct().ToList();
                if (candidatos.Any(id => !setAtivos.Contains(id)))
                {
                    return Result.Failure<IReadOnlyList<Guid>>(Error.Validation(
                        "Manejo.AnimaisForaDoLote",
                        "Um ou mais animais informados não estão ativos neste lote."));
                }

                if (candidatos.Any(id => !setAutorizados.Contains(id)))
                {
                    return Result.Failure<IReadOnlyList<Guid>>(Error.Forbidden(
                        "Manejo.AcessoNegadoAnimaisLote",
                        "Você não possui permissão de acesso para todos os animais selecionados neste lote."));
                }
            }
            else
            {
                candidatos = animaisAtivosNoLote.Where(id => setAutorizados.Contains(id)).ToList();
                if (candidatos.Count == 0)
                {
                    return Result.Failure<IReadOnlyList<Guid>>(Error.Forbidden(
                        "Manejo.AcessoNegadoLote",
                        "Você não possui animais autorizados ativos neste lote."));
                }
            }

            // Valida permissão de EdicaoTotal para cada animal alvo da operação coletiva.
            foreach (var animalId in candidatos)
            {
                var edicaoResult = await _acessoModuleApi.VeterinarioPossuiPermissaoEdicaoAsync(
                    usuarioId,
                    animalId,
                    cancellationToken);

                if (edicaoResult.IsFailure)
                {
                    return Result.Failure<IReadOnlyList<Guid>>(edicaoResult.Error);
                }

                if (!edicaoResult.Value)
                {
                    return Result.Failure<IReadOnlyList<Guid>>(Error.Forbidden(
                        "Manejo.PermissaoEdicaoNecessaria",
                        "Esta operação requer permissão de Edição Total sobre todos os animais selecionados."));
                }
            }

            return Result.Success<IReadOnlyList<Guid>>(candidatos);
        }

        return Result.Failure<IReadOnlyList<Guid>>(Error.Forbidden(
            "Manejo.PerfilNaoAutorizado",
            "Perfil sem permissão para executar manejo coletivo."));
    }

    private async Task<Result<Shared.Contracts.Animais.AnimalResumoDto>> ValidarAcessoAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        bool requerEdicao,
        CancellationToken cancellationToken)
    {
        var resumoResult = await _animaisModuleApi.ObterResumoAnimalAsync(animalId, cancellationToken);
        if (resumoResult.IsFailure)
        {
            return resumoResult;
        }

        var animal = resumoResult.Value;

        if (string.Equals(role, VetAppRoles.Proprietario, StringComparison.Ordinal))
        {
            return animal.ProprietarioId == usuarioId
                ? Result.Success(animal)
                : Result.Failure<Shared.Contracts.Animais.AnimalResumoDto>(Error.Forbidden(
                    "Manejo.AcessoNegadoAnimal",
                    "Você não possui permissão para acessar este animal."));
        }

        if (string.Equals(role, VetAppRoles.Veterinario, StringComparison.Ordinal))
        {
            var permissaoResult = requerEdicao
                ? await _acessoModuleApi.VeterinarioPossuiPermissaoEdicaoAsync(usuarioId, animalId, cancellationToken)
                : await _acessoModuleApi.VeterinarioPossuiAcessoAsync(usuarioId, animalId, cancellationToken);

            if (permissaoResult.IsFailure)
            {
                return Result.Failure<Shared.Contracts.Animais.AnimalResumoDto>(permissaoResult.Error);
            }

            return permissaoResult.Value
                ? Result.Success(animal)
                : Result.Failure<Shared.Contracts.Animais.AnimalResumoDto>(Error.Forbidden(
                    requerEdicao ? "Manejo.PermissaoEdicaoNecessaria" : "Manejo.AcessoNegadoAnimal",
                    requerEdicao
                        ? "Você possui acesso somente leitura ou não está autorizado a registrar pesagens para este animal."
                        : "Você não possui acesso ativo para consultar as pesagens deste animal."));
        }

        return Result.Failure<Shared.Contracts.Animais.AnimalResumoDto>(Error.Forbidden(
            "Manejo.PerfilNaoAutorizado",
            "Perfil sem permissão para acessar dados de manejo."));
    }

    private async Task SincronizarPesoAtualSeMaisRecenteAsync(
        IReadOnlyDictionary<Guid, (decimal PesoKg, DateOnly DataPesagem)> novasPesagens,
        CancellationToken cancellationToken)
    {
        if (novasPesagens.Count == 0)
        {
            return;
        }

        var animalIds = novasPesagens.Keys.ToArray();
        var maioresDatas = await _dbContext.RegistrosPesagens
            .AsNoTracking()
            .Where(p => animalIds.Contains(p.AnimalId))
            .GroupBy(p => p.AnimalId)
            .Select(g => new { AnimalId = g.Key, MaiorData = g.Max(x => x.DataPesagem) })
            .ToDictionaryAsync(x => x.AnimalId, x => x.MaiorData, cancellationToken);

        var pesosParaAtualizar = new Dictionary<Guid, decimal>();
        foreach (var (animalId, (pesoKg, dataPesagem)) in novasPesagens)
        {
            if (!maioresDatas.TryGetValue(animalId, out var maiorData) || dataPesagem >= maiorData)
            {
                pesosParaAtualizar[animalId] = pesoKg;
            }
        }

        if (pesosParaAtualizar.Count > 0)
        {
            await _animaisModuleApi.AtualizarPesosEmLoteAsync(pesosParaAtualizar, cancellationToken);
        }
    }

    private async Task RessincronizarPesoAtualComUltimaPesagemAsync(
        Guid animalId,
        CancellationToken cancellationToken)
    {
        var maisRecente = await _dbContext.RegistrosPesagens
            .AsNoTracking()
            .Where(p => p.AnimalId == animalId)
            .OrderByDescending(p => p.DataPesagem)
            .ThenByDescending(p => p.RegistradoEmUtc)
            .Select(p => (decimal?)p.PesoKg)
            .FirstOrDefaultAsync(cancellationToken);

        // Regra aprovada: quando não resta nenhuma pesagem no histórico, preserva o peso cadastral atual do animal.
        if (maisRecente.HasValue)
        {
            await _animaisModuleApi.AtualizarPesosEmLoteAsync(
                new Dictionary<Guid, decimal> { [animalId] = maisRecente.Value },
                cancellationToken);
        }
    }

    private static string? NormalizarOpcional(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    private static LoteDto MapearLoteDto(Lote lote, int totalAnimaisAtivos) => new(
        lote.Id,
        lote.ProprietarioId,
        lote.Nome,
        lote.PiqueteLocalizacao,
        lote.EspeciePredominante,
        lote.Observacoes,
        lote.Ativo,
        lote.DataCriacaoUtc,
        totalAnimaisAtivos);

    private static OperacaoManejoLoteDto MapearOperacaoDto(OperacaoManejoLote operacao) => new(
        operacao.Id,
        operacao.LoteId,
        operacao.TipoOperacao,
        operacao.ExecutadoPorUserId,
        operacao.DataOperacao,
        operacao.TotalAnimaisAfetados,
        operacao.ResumoObservacoes,
        operacao.RegistradoEmUtc);

    private static RegistroPesagemDto MapearPesagemDto(RegistroPesagem pesagem) => new(
        pesagem.Id,
        pesagem.AnimalId,
        pesagem.LoteId,
        pesagem.PesoKg,
        pesagem.DataPesagem,
        pesagem.Observacoes,
        pesagem.RegistradoPorUserId);
}

using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Financeiro.Data;
using VetApp.Modules.Financeiro.Data.Entities;
using VetApp.Modules.Financeiro.Validation;
using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Modules.Financeiro.Services;

/// <summary>
/// Implementação dos casos de uso do módulo <c>Financeiro</c>, comunicando-se com outros módulos apenas via contratos públicos em DI.
/// </summary>
public sealed class FinanceiroService : IFinanceiroService
{
    private readonly FinanceiroDbContext _dbContext;
    private readonly IAnimaisModuleApi _animaisModuleApi;
    private readonly IManejoModuleApi _manejoModuleApi;
    private readonly IAcessoModuleApi _acessoModuleApi;
    private readonly IIdentidadeModuleApi _identidadeModuleApi;
    private readonly IAtendimentoClinicoModuleApi _atendimentoClinicoModuleApi;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="FinanceiroService"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo Financeiro.</param>
    /// <param name="animaisModuleApi">Contrato público do módulo Animais.</param>
    /// <param name="manejoModuleApi">Contrato público do módulo Manejo para consulta de lotes e cabeças ativas.</param>
    /// <param name="acessoModuleApi">Contrato público do módulo Acesso para validação de permissão veterinária.</param>
    /// <param name="identidadeModuleApi">Contrato público do módulo Identidade para consulta de dados Pix.</param>
    /// <param name="atendimentoClinicoModuleApi">Contrato público do módulo Atendimento Clínico para validação de posse e existência de atendimentos.</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    public FinanceiroService(
        FinanceiroDbContext dbContext,
        IAnimaisModuleApi animaisModuleApi,
        IManejoModuleApi manejoModuleApi,
        IAcessoModuleApi acessoModuleApi,
        IIdentidadeModuleApi identidadeModuleApi,
        IAtendimentoClinicoModuleApi atendimentoClinicoModuleApi,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _animaisModuleApi = animaisModuleApi;
        _manejoModuleApi = manejoModuleApi;
        _acessoModuleApi = acessoModuleApi;
        _identidadeModuleApi = identidadeModuleApi;
        _atendimentoClinicoModuleApi = atendimentoClinicoModuleApi;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public async Task<Result<LancamentoCustoDto>> CriarLancamentoAsync(
        Guid proprietarioId,
        CriarLancamentoCustoRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            return Result.Failure<LancamentoCustoDto>(Error.Validation(
                "Financeiro.DadosObrigatorios",
                "Os dados do lançamento de custo são obrigatórios."));
        }

        var validacao = FinanceiroValidacoes.ValidarLancamento(
            request.Categoria,
            request.Descricao,
            request.Valor,
            request.LoteId,
            request.RatearPorLote);

        if (validacao.IsFailure)
        {
            return Result.Failure<LancamentoCustoDto>(validacao.Error);
        }

        var validacaoReferencias = await ValidarReferenciasProprietarioAsync(
            proprietarioId,
            request.AnimalId,
            request.LoteId,
            cancellationToken);

        if (validacaoReferencias.IsFailure)
        {
            return Result.Failure<LancamentoCustoDto>(validacaoReferencias.Error);
        }

        var entidade = new LancamentoCusto
        {
            Id = Guid.NewGuid(),
            ProprietarioId = proprietarioId,
            AnimalId = request.AnimalId,
            LoteId = request.LoteId,
            AtendimentoId = request.AtendimentoId,
            Categoria = request.Categoria,
            Descricao = request.Descricao.Trim(),
            Valor = decimal.Round(request.Valor, 2, MidpointRounding.AwayFromZero),
            DataLancamento = request.DataLancamento,
            RatearPorLote = request.RatearPorLote,
            RegistradoPorUserId = proprietarioId,
            DataCriacaoUtc = _timeProvider.GetUtcNow()
        };

        _dbContext.LancamentosCustos.Add(entidade);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var dto = await MapearLancamentoComRateioAsync(entidade, cancellationToken);
        return Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<LancamentoCustoDto>>> ListarLancamentosAsync(
        Guid proprietarioId,
        DateOnly? inicio = null,
        DateOnly? fim = null,
        Guid? animalId = null,
        Guid? loteId = null,
        CategoriaCusto? categoria = null,
        CancellationToken cancellationToken = default)
    {
        if (inicio.HasValue && fim.HasValue && fim.Value < inicio.Value)
        {
            return Result.Failure<IReadOnlyList<LancamentoCustoDto>>(Error.Validation(
                "Financeiro.IntervaloInvalido",
                "A data final não pode ser anterior à data inicial."));
        }

        var query = _dbContext.LancamentosCustos
            .AsNoTracking()
            .Where(l => l.ProprietarioId == proprietarioId);

        if (inicio.HasValue)
        {
            query = query.Where(l => l.DataLancamento >= inicio.Value);
        }

        if (fim.HasValue)
        {
            query = query.Where(l => l.DataLancamento <= fim.Value);
        }

        if (animalId.HasValue)
        {
            query = query.Where(l => l.AnimalId == animalId.Value);
        }

        if (loteId.HasValue)
        {
            query = query.Where(l => l.LoteId == loteId.Value);
        }

        if (categoria.HasValue)
        {
            query = query.Where(l => l.Categoria == categoria.Value);
        }

        var lista = (await query
            .OrderByDescending(l => l.DataLancamento)
            .ToListAsync(cancellationToken))
            .OrderByDescending(l => l.DataLancamento)
            .ThenByDescending(l => l.DataCriacaoUtc)
            .ToList();

        var dtos = await MapearLancamentosComRateioAsync(lista, cancellationToken);
        return Result.Success<IReadOnlyList<LancamentoCustoDto>>(dtos);
    }

    /// <inheritdoc />
    public async Task<Result<LancamentoCustoDto>> AtualizarLancamentoAsync(
        Guid proprietarioId,
        Guid lancamentoId,
        AtualizarLancamentoCustoRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            return Result.Failure<LancamentoCustoDto>(Error.Validation(
                "Financeiro.DadosObrigatorios",
                "Os dados do lançamento de custo são obrigatórios."));
        }

        var entidade = await _dbContext.LancamentosCustos
            .FirstOrDefaultAsync(l => l.Id == lancamentoId, cancellationToken);

        if (entidade is null)
        {
            return Result.Failure<LancamentoCustoDto>(Error.NotFound(
                "Financeiro.LancamentoNaoEncontrado",
                "Lançamento de custo não encontrado."));
        }

        if (entidade.ProprietarioId != proprietarioId)
        {
            return Result.Failure<LancamentoCustoDto>(Error.Forbidden(
                "Financeiro.AcessoNegado",
                "Você não tem permissão para alterar este lançamento de custo."));
        }

        var validacao = FinanceiroValidacoes.ValidarLancamento(
            request.Categoria,
            request.Descricao,
            request.Valor,
            request.LoteId,
            request.RatearPorLote);

        if (validacao.IsFailure)
        {
            return Result.Failure<LancamentoCustoDto>(validacao.Error);
        }

        var validacaoReferencias = await ValidarReferenciasProprietarioAsync(
            proprietarioId,
            request.AnimalId,
            request.LoteId,
            cancellationToken);

        if (validacaoReferencias.IsFailure)
        {
            return Result.Failure<LancamentoCustoDto>(validacaoReferencias.Error);
        }

        entidade.AnimalId = request.AnimalId;
        entidade.LoteId = request.LoteId;
        entidade.AtendimentoId = request.AtendimentoId;
        entidade.Categoria = request.Categoria;
        entidade.Descricao = request.Descricao.Trim();
        entidade.Valor = decimal.Round(request.Valor, 2, MidpointRounding.AwayFromZero);
        entidade.DataLancamento = request.DataLancamento;
        entidade.RatearPorLote = request.RatearPorLote;

        await _dbContext.SaveChangesAsync(cancellationToken);

        var dto = await MapearLancamentoComRateioAsync(entidade, cancellationToken);
        return Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result> ExcluirLancamentoAsync(
        Guid proprietarioId,
        Guid lancamentoId,
        CancellationToken cancellationToken = default)
    {
        var entidade = await _dbContext.LancamentosCustos
            .FirstOrDefaultAsync(l => l.Id == lancamentoId, cancellationToken);

        if (entidade is null)
        {
            return Result.Failure(Error.NotFound(
                "Financeiro.LancamentoNaoEncontrado",
                "Lançamento de custo não encontrado."));
        }

        if (entidade.ProprietarioId != proprietarioId)
        {
            return Result.Failure(Error.Forbidden(
                "Financeiro.AcessoNegado",
                "Você não tem permissão para excluir este lançamento de custo."));
        }

        _dbContext.LancamentosCustos.Remove(entidade);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<CustoAnimalResumoDto>> ObterCustoAnimalAsync(
        Guid userId,
        bool isVeterinario,
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var animalResult = await _animaisModuleApi.ObterResumoAnimalAsync(animalId, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<CustoAnimalResumoDto>(animalResult.Error);
        }

        var animal = animalResult.Value;

        if (isVeterinario)
        {
            var acessoResult = await _acessoModuleApi.VeterinarioPossuiAcessoAsync(userId, animalId, cancellationToken);
            if (acessoResult.IsFailure || !acessoResult.Value)
            {
                return Result.Failure<CustoAnimalResumoDto>(Error.Forbidden(
                    "Financeiro.AcessoAnimalNegado",
                    "Você não possui autorização para consultar os custos deste animal."));
            }
        }
        else if (animal.ProprietarioId != userId)
        {
            return Result.Failure<CustoAnimalResumoDto>(Error.Forbidden(
                "Financeiro.AcessoAnimalNegado",
                "Você não possui permissão para consultar os custos deste animal."));
        }

        var diretos = (await _dbContext.LancamentosCustos
            .AsNoTracking()
            .Where(l => l.ProprietarioId == animal.ProprietarioId && l.AnimalId == animalId)
            .OrderByDescending(l => l.DataLancamento)
            .ToListAsync(cancellationToken))
            .OrderByDescending(l => l.DataLancamento)
            .ThenByDescending(l => l.DataCriacaoUtc)
            .ToList();

        var lotesAtivosResult = await _manejoModuleApi.ListarLotesAtivosDoAnimalAsync(animalId, cancellationToken);
        var lotesAtivos = lotesAtivosResult.IsSuccess ? lotesAtivosResult.Value : [];

        var totaisPorCategoria = new Dictionary<CategoriaCusto, (decimal Valor, int Quantidade)>();
        decimal totalDiretos = 0m;

        foreach (var l in diretos)
        {
            totalDiretos += l.Valor;
            AdicionarCategoria(totaisPorCategoria, l.Categoria, l.Valor);
        }

        decimal totalRateado = 0m;

        if (lotesAtivos.Count > 0)
        {
            var lancamentosLotes = await _dbContext.LancamentosCustos
                .AsNoTracking()
                .Where(l => l.ProprietarioId == animal.ProprietarioId
                            && l.RatearPorLote
                            && l.LoteId.HasValue
                            && lotesAtivos.Contains(l.LoteId.Value))
                .ToListAsync(cancellationToken);

            var contagemPorLote = new Dictionary<Guid, int>();
            foreach (var loteId in lancamentosLotes.Select(l => l.LoteId!.Value).Distinct())
            {
                var contagemResult = await _manejoModuleApi.ContarAnimaisAtivosDoLoteAsync(loteId, cancellationToken);
                contagemPorLote[loteId] = contagemResult.IsSuccess ? contagemResult.Value : 0;
            }

            foreach (var l in lancamentosLotes)
            {
                var totalCabecas = contagemPorLote.GetValueOrDefault(l.LoteId!.Value, 0);
                if (totalCabecas <= 0)
                {
                    continue;
                }

                var parcela = decimal.Round(l.Valor / totalCabecas, 2, MidpointRounding.AwayFromZero);
                totalRateado += parcela;
                AdicionarCategoria(totaisPorCategoria, l.Categoria, parcela);
            }
        }

        var diretosDto = await MapearLancamentosComRateioAsync(diretos, cancellationToken);
        var porCategoria = totaisPorCategoria
            .OrderByDescending(kv => kv.Value.Valor)
            .Select(kv => new CustoPorCategoriaDto(
                kv.Key,
                decimal.Round(kv.Value.Valor, 2, MidpointRounding.AwayFromZero),
                kv.Value.Quantidade))
            .ToList();

        return Result.Success(new CustoAnimalResumoDto(
            AnimalId: animal.Id,
            NomeAnimal: animal.Nome,
            TotalCustosDiretos: decimal.Round(totalDiretos, 2, MidpointRounding.AwayFromZero),
            TotalCustosRateadosLote: decimal.Round(totalRateado, 2, MidpointRounding.AwayFromZero),
            CustoTotal: decimal.Round(totalDiretos + totalRateado, 2, MidpointRounding.AwayFromZero),
            PorCategoria: porCategoria,
            LancamentosDiretos: diretosDto));
    }

    /// <inheritdoc />
    public async Task<Result<ResumoPropriedadeFinanceiroDto>> ObterResumoPropriedadeAsync(
        Guid proprietarioId,
        DateOnly? inicio = null,
        DateOnly? fim = null,
        CancellationToken cancellationToken = default)
    {
        var lancamentosResult = await ListarLancamentosAsync(
            proprietarioId,
            inicio,
            fim,
            cancellationToken: cancellationToken);

        if (lancamentosResult.IsFailure)
        {
            return Result.Failure<ResumoPropriedadeFinanceiroDto>(lancamentosResult.Error);
        }

        var lancamentos = lancamentosResult.Value;
        var totalGeral = decimal.Round(lancamentos.Sum(l => l.Valor), 2, MidpointRounding.AwayFromZero);

        var porCategoria = lancamentos
            .GroupBy(l => l.Categoria)
            .Select(g => new CustoPorCategoriaDto(
                g.Key,
                decimal.Round(g.Sum(x => x.Valor), 2, MidpointRounding.AwayFromZero),
                g.Count()))
            .OrderByDescending(c => c.ValorTotal)
            .ToList();

        // Consolida custos vinculados a lotes no período, enriquecendo com nome e total de cabeças ativas.
        var gruposLote = lancamentos
            .Where(l => l.LoteId.HasValue)
            .GroupBy(l => l.LoteId!.Value)
            .ToList();

        var porLote = new List<CustoPorLoteDto>(gruposLote.Count);
        foreach (var grupo in gruposLote)
        {
            var resumoLoteRes = await _manejoModuleApi.ObterResumoLoteAsync(grupo.Key, cancellationToken);
            var nomeLote = resumoLoteRes.IsSuccess ? resumoLoteRes.Value.Nome : null;
            int? totalCabecas = resumoLoteRes.IsSuccess ? resumoLoteRes.Value.TotalAnimaisAtivos : null;

            var valorTotalLote = decimal.Round(grupo.Sum(x => x.Valor), 2, MidpointRounding.AwayFromZero);
            var somaRateavel = grupo.Where(x => x.RatearPorLote).Sum(x => x.Valor);
            decimal? custoRateadoPorCabeca = totalCabecas is > 0 && somaRateavel > 0m
                ? decimal.Round(somaRateavel / totalCabecas.Value, 2, MidpointRounding.AwayFromZero)
                : null;

            porLote.Add(new CustoPorLoteDto(
                LoteId: grupo.Key,
                NomeLote: nomeLote,
                ValorTotal: valorTotalLote,
                QuantidadeLancamentos: grupo.Count(),
                TotalAnimaisAtivos: totalCabecas,
                CustoRateadoPorCabeca: custoRateadoPorCabeca));
        }

        porLote = porLote.OrderByDescending(l => l.ValorTotal).ToList();

        return Result.Success(new ResumoPropriedadeFinanceiroDto(
            DataInicio: inicio,
            DataFim: fim,
            TotalGeral: totalGeral,
            QuantidadeLancamentos: lancamentos.Count,
            PorCategoria: porCategoria,
            Lancamentos: lancamentos,
            PorLote: porLote));
    }

    /// <inheritdoc />
    public async Task<Result<ResumoFinanceiroVisitaDto>> SalvarResumoVisitaAsync(
        Guid veterinarioId,
        Guid atendimentoId,
        SalvarResumoFinanceiroVisitaRequest request,
        CancellationToken cancellationToken = default)
    {
        if (atendimentoId == Guid.Empty)
        {
            return Result.Failure<ResumoFinanceiroVisitaDto>(Error.Validation(
                "Financeiro.AtendimentoObrigatorio",
                "Informe um atendimento clínico válido."));
        }

        var validacao = FinanceiroValidacoes.ValidarECalcularResumoVisita(request);
        if (validacao.IsFailure)
        {
            return Result.Failure<ResumoFinanceiroVisitaDto>(validacao.Error);
        }

        // Garante que o atendimento clínico existe e pertence ao veterinário autenticado (isolamento modular via DI).
        var atendimentoResult = await _atendimentoClinicoModuleApi.ObterResumoAtendimentoAsync(atendimentoId, cancellationToken);
        if (atendimentoResult.IsFailure)
        {
            return Result.Failure<ResumoFinanceiroVisitaDto>(atendimentoResult.Error);
        }

        if (atendimentoResult.Value.VeterinarioId != veterinarioId)
        {
            return Result.Failure<ResumoFinanceiroVisitaDto>(Error.Forbidden(
                "Financeiro.AcessoNegado",
                "Apenas o médico veterinário autor pode editar o resumo financeiro desta visita."));
        }

        var existente = await _dbContext.ResumosFinanceirosVisitas
            .FirstOrDefaultAsync(r => r.AtendimentoId == atendimentoId, cancellationToken);

        if (existente is not null && existente.VeterinarioId != veterinarioId)
        {
            return Result.Failure<ResumoFinanceiroVisitaDto>(Error.Forbidden(
                "Financeiro.AcessoNegado",
                "Apenas o médico veterinário autor pode editar o resumo financeiro desta visita."));
        }

        var agora = _timeProvider.GetUtcNow();

        if (existente is null)
        {
            existente = new ResumoFinanceiroVisita
            {
                Id = Guid.NewGuid(),
                AtendimentoId = atendimentoId,
                VeterinarioId = veterinarioId,
                ValorConsulta = decimal.Round(request.ValorConsulta, 2, MidpointRounding.AwayFromZero),
                ValorMedicacoes = decimal.Round(request.ValorMedicacoes, 2, MidpointRounding.AwayFromZero),
                ValorDeslocamento = decimal.Round(request.ValorDeslocamento, 2, MidpointRounding.AwayFromZero),
                Desconto = decimal.Round(request.Desconto, 2, MidpointRounding.AwayFromZero),
                ValorTotal = validacao.Value,
                ObservacoesPagamento = string.IsNullOrWhiteSpace(request.ObservacoesPagamento)
                    ? null
                    : request.ObservacoesPagamento.Trim(),
                IncluirNoPdf = request.IncluirNoPdf,
                DataAtualizacaoUtc = agora
            };
            _dbContext.ResumosFinanceirosVisitas.Add(existente);
        }
        else
        {
            existente.ValorConsulta = decimal.Round(request.ValorConsulta, 2, MidpointRounding.AwayFromZero);
            existente.ValorMedicacoes = decimal.Round(request.ValorMedicacoes, 2, MidpointRounding.AwayFromZero);
            existente.ValorDeslocamento = decimal.Round(request.ValorDeslocamento, 2, MidpointRounding.AwayFromZero);
            existente.Desconto = decimal.Round(request.Desconto, 2, MidpointRounding.AwayFromZero);
            existente.ValorTotal = validacao.Value;
            existente.ObservacoesPagamento = string.IsNullOrWhiteSpace(request.ObservacoesPagamento)
                ? null
                : request.ObservacoesPagamento.Trim();
            existente.IncluirNoPdf = request.IncluirNoPdf;
            existente.DataAtualizacaoUtc = agora;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        var dto = await MapearResumoVisitaComPixAsync(existente, cancellationToken);
        return Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<ResumoFinanceiroVisitaDto>> ObterResumoVisitaAsync(
        Guid userId,
        bool isVeterinario,
        Guid atendimentoId,
        CancellationToken cancellationToken = default)
    {
        var existente = await _dbContext.ResumosFinanceirosVisitas
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.AtendimentoId == atendimentoId, cancellationToken);

        if (existente is null)
        {
            return Result.Failure<ResumoFinanceiroVisitaDto>(Error.NotFound(
                "Financeiro.ResumoVisitaNaoEncontrado",
                "Resumo financeiro da visita não encontrado para este atendimento."));
        }

        if (isVeterinario)
        {
            if (existente.VeterinarioId != userId)
            {
                return Result.Failure<ResumoFinanceiroVisitaDto>(Error.Forbidden(
                    "Financeiro.AcessoNegado",
                    "Você não tem permissão para consultar o resumo financeiro desta visita."));
            }
        }
        else
        {
            // Proprietário só pode consultar o resumo financeiro de visitas realizadas em animais da sua propriedade.
            var atendimentoResult = await _atendimentoClinicoModuleApi.ObterResumoAtendimentoAsync(atendimentoId, cancellationToken);
            if (atendimentoResult.IsFailure)
            {
                return Result.Failure<ResumoFinanceiroVisitaDto>(atendimentoResult.Error);
            }

            var animalResult = await _animaisModuleApi.ObterResumoAnimalAsync(atendimentoResult.Value.AnimalId, cancellationToken);
            if (animalResult.IsFailure)
            {
                return Result.Failure<ResumoFinanceiroVisitaDto>(animalResult.Error);
            }

            if (animalResult.Value.ProprietarioId != userId)
            {
                return Result.Failure<ResumoFinanceiroVisitaDto>(Error.Forbidden(
                    "Financeiro.AcessoNegado",
                    "Você não tem permissão para consultar o resumo financeiro desta visita."));
            }
        }

        var dto = await MapearResumoVisitaComPixAsync(existente, cancellationToken);
        return Result.Success(dto);
    }

    internal Task<ResumoFinanceiroVisitaDto> MapearResumoVisitaComPixAsync(
        ResumoFinanceiroVisita entidade,
        CancellationToken cancellationToken) =>
        ResumoVisitaPixMapper.MapearAsync(entidade, _identidadeModuleApi, cancellationToken);

    private async Task<Result> ValidarReferenciasProprietarioAsync(
        Guid proprietarioId,
        Guid? animalId,
        Guid? loteId,
        CancellationToken cancellationToken)
    {
        if (animalId.HasValue)
        {
            var animalResult = await _animaisModuleApi.ObterResumoAnimalAsync(animalId.Value, cancellationToken);
            if (animalResult.IsFailure)
            {
                return Result.Failure(animalResult.Error);
            }

            if (animalResult.Value.ProprietarioId != proprietarioId)
            {
                return Result.Failure(Error.Forbidden(
                    "Financeiro.AnimalDeOutroProprietario",
                    "O animal selecionado não pertence à sua propriedade."));
            }
        }

        if (loteId.HasValue)
        {
            var loteResult = await _manejoModuleApi.ObterResumoLoteAsync(loteId.Value, cancellationToken);
            if (loteResult.IsFailure)
            {
                return Result.Failure(loteResult.Error);
            }

            if (loteResult.Value.ProprietarioId != proprietarioId)
            {
                return Result.Failure(Error.Forbidden(
                    "Financeiro.LoteDeOutroProprietario",
                    "O lote selecionado não pertence à sua propriedade."));
            }
        }

        return Result.Success();
    }

    private async Task<LancamentoCustoDto> MapearLancamentoComRateioAsync(
        LancamentoCusto entidade,
        CancellationToken cancellationToken)
    {
        var lista = await MapearLancamentosComRateioAsync([entidade], cancellationToken);
        return lista[0];
    }

    private async Task<List<LancamentoCustoDto>> MapearLancamentosComRateioAsync(
        IReadOnlyList<LancamentoCusto> lancamentos,
        CancellationToken cancellationToken)
    {
        var lotesParaContar = lancamentos
            .Where(l => l.RatearPorLote && l.LoteId.HasValue)
            .Select(l => l.LoteId!.Value)
            .Distinct()
            .ToArray();

        var contagens = new Dictionary<Guid, int>();
        foreach (var loteId in lotesParaContar)
        {
            var res = await _manejoModuleApi.ContarAnimaisAtivosDoLoteAsync(loteId, cancellationToken);
            if (res.IsSuccess)
            {
                contagens[loteId] = res.Value;
            }
        }

        var resultado = new List<LancamentoCustoDto>(lancamentos.Count);
        foreach (var l in lancamentos)
        {
            int? totalCabecas = null;
            decimal? valorRateado = null;

            if (l.RatearPorLote && l.LoteId.HasValue && contagens.TryGetValue(l.LoteId.Value, out var count))
            {
                totalCabecas = count;
                if (count > 0)
                {
                    valorRateado = decimal.Round(l.Valor / count, 2, MidpointRounding.AwayFromZero);
                }
            }

            resultado.Add(new LancamentoCustoDto(
                Id: l.Id,
                ProprietarioId: l.ProprietarioId,
                AnimalId: l.AnimalId,
                LoteId: l.LoteId,
                AtendimentoId: l.AtendimentoId,
                Categoria: l.Categoria,
                Descricao: l.Descricao,
                Valor: l.Valor,
                DataLancamento: l.DataLancamento,
                RatearPorLote: l.RatearPorLote,
                ValorRateadoPorCabeca: valorRateado,
                TotalAnimaisNoLote: totalCabecas,
                RegistradoPorUserId: l.RegistradoPorUserId,
                DataCriacaoUtc: l.DataCriacaoUtc));
        }

        return resultado;
    }

    private static void AdicionarCategoria(
        Dictionary<CategoriaCusto, (decimal Valor, int Quantidade)> mapa,
        CategoriaCusto categoria,
        decimal valor)
    {
        if (mapa.TryGetValue(categoria, out var atual))
        {
            mapa[categoria] = (atual.Valor + valor, atual.Quantidade + 1);
        }
        else
        {
            mapa[categoria] = (valor, 1);
        }
    }
}

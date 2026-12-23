using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Vacinacao.Data;
using VetApp.Modules.Vacinacao.Services;
using VetApp.Modules.Vacinacao.Validation;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Shared.Results;

namespace VetApp.Modules.Vacinacao.Contracts;

/// <summary>
/// Implementação do contrato público <see cref="IVacinacaoModuleApi"/> consumido por outros módulos via DI,
/// sem expor o <see cref="VacinacaoDbContext"/> ou entidades internas do módulo.
/// </summary>
public sealed class VacinacaoModuleApi : IVacinacaoModuleApi
{
    private readonly VacinacaoDbContext _dbContext;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="VacinacaoModuleApi"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo de Vacinação.</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    public VacinacaoModuleApi(VacinacaoDbContext dbContext, TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyDictionary<Guid, ResumoSanitarioAnimalDto>>> ObterResumosSanitariosAnimaisAsync(
        IReadOnlyCollection<Guid> animalIds,
        CancellationToken cancellationToken = default)
    {
        if (animalIds.Count == 0)
        {
            return Result.Success<IReadOnlyDictionary<Guid, ResumoSanitarioAnimalDto>>(
                new Dictionary<Guid, ResumoSanitarioAnimalDto>());
        }

        var idsDistintos = animalIds.Distinct().ToArray();
        var hoje = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);

        var registrosComProximaDose = await _dbContext.RegistrosVacinasVermifugos
            .AsNoTracking()
            .Where(r => idsDistintos.Contains(r.AnimalId) && r.ProximaDose != null)
            .Select(r => new { r.AnimalId, r.ProximaDose })
            .ToListAsync(cancellationToken);

        var resultado = new Dictionary<Guid, ResumoSanitarioAnimalDto>();

        foreach (var grupo in registrosComProximaDose.GroupBy(r => r.AnimalId))
        {
            var vencidas = 0;
            var proximas = 0;

            foreach (var item in grupo)
            {
                var (_, _, status) = VacinacaoValidacoes.CalcularStatus(item.ProximaDose, hoje);
                if (status == StatusSanitario.Vencida)
                {
                    vencidas++;
                }
                else if (status == StatusSanitario.ProximaDoVencimento)
                {
                    proximas++;
                }
            }

            if (vencidas > 0 || proximas > 0)
            {
                resultado[grupo.Key] = new ResumoSanitarioAnimalDto(
                    AnimalId: grupo.Key,
                    TotalVencidas: vencidas,
                    TotalProximasDoVencimento: proximas);
            }
        }

        return Result.Success<IReadOnlyDictionary<Guid, ResumoSanitarioAnimalDto>>(resultado);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<CarenciaAtivaDto>>> ObterCarenciasAtivasAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var hoje = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        var carencias = await VacinacaoService.BuscarCarenciasAtivasInternoAsync(
            _dbContext,
            animalId,
            hoje,
            cancellationToken);

        return Result.Success(carencias);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyDictionary<Guid, ResumoCarenciasAnimalDto>>> ObterResumosCarenciasAnimaisAsync(
        IReadOnlyCollection<Guid> animalIds,
        CancellationToken cancellationToken = default)
    {
        if (animalIds.Count == 0)
        {
            return Result.Success<IReadOnlyDictionary<Guid, ResumoCarenciasAnimalDto>>(
                new Dictionary<Guid, ResumoCarenciasAnimalDto>());
        }

        var idsDistintos = animalIds.Distinct().ToArray();
        var hoje = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);

        var vacinasAtivas = await _dbContext.RegistrosVacinasVermifugos
            .AsNoTracking()
            .Where(r => idsDistintos.Contains(r.AnimalId)
                        && ((r.DataLiberacaoCarne != null && r.DataLiberacaoCarne > hoje)
                            || (r.DataLiberacaoLeite != null && r.DataLiberacaoLeite > hoje)))
            .Select(r => new { r.AnimalId, r.DataLiberacaoCarne, r.DataLiberacaoLeite })
            .ToListAsync(cancellationToken);

        var medicamentosAtivos = await _dbContext.RegistrosAplicacoesMedicamentos
            .AsNoTracking()
            .Where(m => idsDistintos.Contains(m.AnimalId)
                        && ((m.DataLiberacaoCarne != null && m.DataLiberacaoCarne > hoje)
                            || (m.DataLiberacaoLeite != null && m.DataLiberacaoLeite > hoje)))
            .Select(m => new { m.AnimalId, m.DataLiberacaoCarne, m.DataLiberacaoLeite })
            .ToListAsync(cancellationToken);

        var combinados = vacinasAtivas.Concat(medicamentosAtivos);
        var resultado = new Dictionary<Guid, ResumoCarenciasAnimalDto>();

        foreach (var grupo in combinados.GroupBy(x => x.AnimalId))
        {
            DateOnly? maiorCarne = grupo
                .Where(x => x.DataLiberacaoCarne.HasValue && x.DataLiberacaoCarne.Value > hoje)
                .Select(x => x.DataLiberacaoCarne)
                .Max();

            DateOnly? maiorLeite = grupo
                .Where(x => x.DataLiberacaoLeite.HasValue && x.DataLiberacaoLeite.Value > hoje)
                .Select(x => x.DataLiberacaoLeite)
                .Max();

            resultado[grupo.Key] = new ResumoCarenciasAnimalDto(
                AnimalId: grupo.Key,
                TotalCarenciasAtivas: grupo.Count(),
                MaiorDataLiberacaoCarne: maiorCarne,
                MaiorDataLiberacaoLeite: maiorLeite);
        }

        return Result.Success<IReadOnlyDictionary<Guid, ResumoCarenciasAnimalDto>>(resultado);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<RegistroVacinaDto>>> RegistrarEmLoteAsync(
        IReadOnlyCollection<Guid> animalIds,
        Guid registradoPorUserId,
        CriarRegistroVacinaRequest request,
        CancellationToken cancellationToken = default)
    {
        if (animalIds.Count == 0)
        {
            return Result.Failure<IReadOnlyList<RegistroVacinaDto>>(Error.Validation(
                "Vacinacao.LoteAnimaisVazio",
                "Informe ao menos um animal para aplicação sanitária em lote."));
        }

        var hoje = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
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
            return Result.Failure<IReadOnlyList<RegistroVacinaDto>>(validacao.Error);
        }

        var idsDistintos = animalIds.Distinct().ToArray();
        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var dataLiberacaoCarne = VacinacaoValidacoes.CalcularDataLiberacao(request.DataAplicacao, request.CarenciaCarneDias);
        var dataLiberacaoLeite = VacinacaoValidacoes.CalcularDataLiberacao(request.DataAplicacao, request.CarenciaLeiteDias);
        var (vencida, proximaDoVencimento, status) = VacinacaoValidacoes.CalcularStatus(request.ProximaDose, hoje);
        var carenciaCarneAtiva = VacinacaoValidacoes.CalcularDiasRestantesCarencia(dataLiberacaoCarne, hoje) > 0;
        var carenciaLeiteAtiva = VacinacaoValidacoes.CalcularDiasRestantesCarencia(dataLiberacaoLeite, hoje) > 0;

        var principioAtivoNormalizado = string.IsNullOrWhiteSpace(request.PrincipioAtivo) ? null : request.PrincipioAtivo.Trim();
        var grupoQuimicoResolvido = request.Tipo is TipoAplicacaoSanitaria.Vermifugo or TipoAplicacaoSanitaria.Carrapaticida
            ? await VacinacaoService.ResolverGrupoQuimicoInternoAsync(_dbContext, principioAtivoNormalizado, request.GrupoQuimico, cancellationToken)
            : request.GrupoQuimico;

        var entidades = new List<Data.Entities.RegistroVacinaVermifugo>(idsDistintos.Length);
        foreach (var animalId in idsDistintos)
        {
            entidades.Add(new Data.Entities.RegistroVacinaVermifugo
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
                DataLiberacaoCarne = dataLiberacaoCarne,
                DataLiberacaoLeite = dataLiberacaoLeite,
                CampanhaProfilaticaId = request.CampanhaProfilaticaId,
                Observacoes = string.IsNullOrWhiteSpace(request.Observacoes) ? null : request.Observacoes.Trim(),
                RegistradoPorUserId = registradoPorUserId,
                DataCadastroUtc = agoraUtc
            });
        }

        _dbContext.RegistrosVacinasVermifugos.AddRange(entidades);
        await _dbContext.SaveChangesAsync(cancellationToken);

        IReadOnlyList<RegistroVacinaDto> dtos = entidades
            .Select(e => new RegistroVacinaDto(
                e.Id,
                e.AnimalId,
                e.Tipo,
                e.NomeProduto,
                e.DataAplicacao,
                e.ProximaDose,
                e.Observacoes,
                e.RegistradoPorUserId,
                vencida,
                proximaDoVencimento,
                status,
                e.PrincipioAtivo,
                e.GrupoQuimico,
                e.CarenciaCarneDias,
                e.CarenciaLeiteDias,
                e.DataLiberacaoCarne,
                e.DataLiberacaoLeite,
                carenciaCarneAtiva,
                carenciaLeiteAtiva,
                e.CampanhaProfilaticaId))
            .ToList();

        return Result.Success(dtos);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<RegistroVacinaDto>>> ListarVacinasVigentesAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var hoje = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);

        var registros = await _dbContext.RegistrosVacinasVermifugos
            .AsNoTracking()
            .Where(r => r.AnimalId == animalId
                        && r.Tipo == TipoAplicacaoSanitaria.Vacina
                        && (r.ProximaDose == null || r.ProximaDose >= hoje))
            .OrderByDescending(r => r.DataAplicacao)
            .ToListAsync(cancellationToken);

        IReadOnlyList<RegistroVacinaDto> dtos = registros
            .Select(e =>
            {
                var (vencida, proximaDoVencimento, status) = VacinacaoValidacoes.CalcularStatus(e.ProximaDose, hoje);
                var carenciaCarneAtiva = VacinacaoValidacoes.CalcularDiasRestantesCarencia(e.DataLiberacaoCarne, hoje) > 0;
                var carenciaLeiteAtiva = VacinacaoValidacoes.CalcularDiasRestantesCarencia(e.DataLiberacaoLeite, hoje) > 0;

                return new RegistroVacinaDto(
                    e.Id,
                    e.AnimalId,
                    e.Tipo,
                    e.NomeProduto,
                    e.DataAplicacao,
                    e.ProximaDose,
                    e.Observacoes,
                    e.RegistradoPorUserId,
                    vencida,
                    proximaDoVencimento,
                    status,
                    e.PrincipioAtivo,
                    e.GrupoQuimico,
                    e.CarenciaCarneDias,
                    e.CarenciaLeiteDias,
                    e.DataLiberacaoCarne,
                    e.DataLiberacaoLeite,
                    carenciaCarneAtiva,
                    carenciaLeiteAtiva,
                    e.CampanhaProfilaticaId);
            })
            .ToList();

        return Result.Success(dtos);
    }
}

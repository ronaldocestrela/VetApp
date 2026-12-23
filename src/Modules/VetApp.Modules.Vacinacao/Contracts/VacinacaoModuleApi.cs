using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Vacinacao.Data;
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
}

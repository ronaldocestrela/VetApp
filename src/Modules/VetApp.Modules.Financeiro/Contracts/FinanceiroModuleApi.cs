using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Financeiro.Data;
using VetApp.Modules.Financeiro.Services;
using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Modules.Financeiro.Contracts;

/// <summary>
/// Implementação do contrato público <see cref="IFinanceiroModuleApi"/> para consumo por outros módulos via DI,
/// sem expor o <see cref="FinanceiroDbContext"/> ou entidades internas do módulo.
/// </summary>
public sealed class FinanceiroModuleApi : IFinanceiroModuleApi
{
    private readonly FinanceiroDbContext _dbContext;
    private readonly IIdentidadeModuleApi _identidadeModuleApi;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="FinanceiroModuleApi"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo Financeiro.</param>
    /// <param name="identidadeModuleApi">Contrato público do módulo Identidade para consulta dos dados Pix.</param>
    public FinanceiroModuleApi(
        FinanceiroDbContext dbContext,
        IIdentidadeModuleApi identidadeModuleApi)
    {
        _dbContext = dbContext;
        _identidadeModuleApi = identidadeModuleApi;
    }

    /// <inheritdoc />
    public async Task<Result<ResumoFinanceiroVisitaDto?>> ObterResumoFinanceiroVisitaAsync(
        Guid atendimentoId,
        CancellationToken cancellationToken = default)
    {
        var entidade = await _dbContext.ResumosFinanceirosVisitas
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.AtendimentoId == atendimentoId, cancellationToken);

        if (entidade is null)
        {
            return Result.Success<ResumoFinanceiroVisitaDto?>(null);
        }

        var dto = await ResumoVisitaPixMapper.MapearAsync(entidade, _identidadeModuleApi, cancellationToken);
        return Result.Success<ResumoFinanceiroVisitaDto?>(dto);
    }
}

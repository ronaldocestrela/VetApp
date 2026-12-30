using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.Results;

namespace VetApp.Shared.Contracts.Modules;

/// <summary>
/// Contrato público do módulo <c>Financeiro</c> exposto via DI padrão do .NET para consulta por outros módulos
/// (como <c>AtendimentoClinico</c> na geração do PDF da ficha clínica) sem expor o <c>FinanceiroDbContext</c>.
/// </summary>
public interface IFinanceiroModuleApi
{
    /// <summary>
    /// Obtém o resumo financeiro associado a um atendimento clínico, quando existir.
    /// </summary>
    /// <param name="atendimentoId">Identificador único do atendimento clínico.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns>
    /// <see cref="Result{T}"/> com <see cref="ResumoFinanceiroVisitaDto"/> ou <see langword="null"/> caso não haja resumo cadastrado.
    /// </returns>
    Task<Result<ResumoFinanceiroVisitaDto?>> ObterResumoFinanceiroVisitaAsync(
        Guid atendimentoId,
        CancellationToken cancellationToken = default);
}

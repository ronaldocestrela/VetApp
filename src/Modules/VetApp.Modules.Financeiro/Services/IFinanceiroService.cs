using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.Results;

namespace VetApp.Modules.Financeiro.Services;

/// <summary>
/// Contrato de serviços de aplicação do módulo <c>Financeiro</c> (custos por propriedade/animal/lote e resumo financeiro de visita).
/// </summary>
public interface IFinanceiroService
{
    /// <summary>
    /// Registra um novo lançamento de custo para a propriedade do proprietário autenticado.
    /// </summary>
    /// <param name="proprietarioId">Identificador do proprietário titular.</param>
    /// <param name="request">Dados do lançamento de custo.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o lançamento criado ou erro de validação/autorização.</returns>
    Task<Result<LancamentoCustoDto>> CriarLancamentoAsync(
        Guid proprietarioId,
        CriarLancamentoCustoRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os lançamentos de custo de um proprietário, com filtros opcionais por período, animal, lote e categoria.
    /// </summary>
    /// <param name="proprietarioId">Identificador do proprietário titular.</param>
    /// <param name="inicio">Data inicial opcional (inclusive).</param>
    /// <param name="fim">Data final opcional (inclusive).</param>
    /// <param name="animalId">Filtro opcional por animal.</param>
    /// <param name="loteId">Filtro opcional por lote.</param>
    /// <param name="categoria">Filtro opcional por categoria.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com a lista ordenada de lançamentos.</returns>
    Task<Result<IReadOnlyList<LancamentoCustoDto>>> ListarLancamentosAsync(
        Guid proprietarioId,
        DateOnly? inicio = null,
        DateOnly? fim = null,
        Guid? animalId = null,
        Guid? loteId = null,
        CategoriaCusto? categoria = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atualiza um lançamento de custo existente pertencente ao proprietário autenticado.
    /// </summary>
    /// <param name="proprietarioId">Identificador do proprietário titular.</param>
    /// <param name="lancamentoId">Identificador do lançamento a atualizar.</param>
    /// <param name="request">Novos dados do lançamento.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o lançamento atualizado ou erro.</returns>
    Task<Result<LancamentoCustoDto>> AtualizarLancamentoAsync(
        Guid proprietarioId,
        Guid lancamentoId,
        AtualizarLancamentoCustoRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove permanentemente um lançamento de custo pertencente ao proprietário autenticado.
    /// </summary>
    /// <param name="proprietarioId">Identificador do proprietário titular.</param>
    /// <param name="lancamentoId">Identificador do lançamento a excluir.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou erro.</returns>
    Task<Result> ExcluirLancamentoAsync(
        Guid proprietarioId,
        Guid lancamentoId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calcula o custo consolidado de um animal (lançamentos diretos + parcela rateada dos lotes ativos do animal).
    /// </summary>
    /// <param name="userId">Identificador do usuário solicitante (proprietário ou veterinário autorizado).</param>
    /// <param name="isVeterinario">Indica se o solicitante atua com perfil veterinário.</param>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="CustoAnimalResumoDto"/> ou erro.</returns>
    Task<Result<CustoAnimalResumoDto>> ObterCustoAnimalAsync(
        Guid userId,
        bool isVeterinario,
        Guid animalId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Consolida o resumo financeiro da propriedade no intervalo informado (totais, distribuição por categoria e lançamentos).
    /// </summary>
    /// <param name="proprietarioId">Identificador do proprietário titular.</param>
    /// <param name="inicio">Data inicial opcional (inclusive).</param>
    /// <param name="fim">Data final opcional (inclusive).</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="ResumoPropriedadeFinanceiroDto"/>.</returns>
    Task<Result<ResumoPropriedadeFinanceiroDto>> ObterResumoPropriedadeAsync(
        Guid proprietarioId,
        DateOnly? inicio = null,
        DateOnly? fim = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Cria ou atualiza o resumo financeiro de uma visita clínica (honorários, medicações, deslocamento, desconto e Pix no PDF).
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário autenticado.</param>
    /// <param name="atendimentoId">Identificador do atendimento clínico associado.</param>
    /// <param name="request">Valores e opções do resumo financeiro da visita.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o resumo financeiro salvo e payload Pix opcional.</returns>
    Task<Result<ResumoFinanceiroVisitaDto>> SalvarResumoVisitaAsync(
        Guid veterinarioId,
        Guid atendimentoId,
        SalvarResumoFinanceiroVisitaRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém o resumo financeiro vinculado a um atendimento clínico, respeitando as regras de visibilidade.
    /// </summary>
    /// <param name="userId">Identificador do usuário autenticado.</param>
    /// <param name="isVeterinario">Indica se o solicitante é médico veterinário.</param>
    /// <param name="atendimentoId">Identificador do atendimento clínico.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="ResumoFinanceiroVisitaDto"/> ou <see cref="ErrorType.NotFound"/>.</returns>
    Task<Result<ResumoFinanceiroVisitaDto>> ObterResumoVisitaAsync(
        Guid userId,
        bool isVeterinario,
        Guid atendimentoId,
        CancellationToken cancellationToken = default);
}

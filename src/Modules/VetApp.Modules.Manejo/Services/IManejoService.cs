using VetApp.Shared.Contracts.Manejo;
using VetApp.Shared.Results;

namespace VetApp.Modules.Manejo.Services;

/// <summary>
/// Contrato de aplicação do módulo <c>Manejo</c> para gestão de lotes/piquetes, ações coletivas e histórico de pesagens/GMD.
/// </summary>
public interface IManejoService
{
    /// <summary>
    /// Cria um novo lote ou piquete para o proprietário autenticado.
    /// </summary>
    Task<Result<LoteDto>> CriarLoteAsync(
        Guid proprietarioId,
        CriarLoteRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os lotes ativos acessíveis pelo usuário autenticado (proprietário ou veterinário).
    /// </summary>
    Task<Result<IReadOnlyList<LoteDto>>> ListarLotesAsync(
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém os detalhes de um lote ativo, seus animais vinculados e as últimas operações coletivas.
    /// </summary>
    Task<Result<LoteDetalheDto>> ObterDetalheLoteAsync(
        Guid loteId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atualiza os metadados de um lote pertencente ao proprietário autenticado.
    /// </summary>
    Task<Result<LoteDto>> AtualizarLoteAsync(
        Guid loteId,
        Guid proprietarioId,
        AtualizarLoteRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Inativa um lote pertencente ao proprietário e encerra vínculos ativos nele.
    /// </summary>
    Task<Result> InativarLoteAsync(
        Guid loteId,
        Guid proprietarioId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Vincula um ou mais animais ao lote informado, encerrando automaticamente qualquer vínculo ativo anterior.
    /// </summary>
    Task<Result<ResultadoMovimentacaoLoteDto>> AdicionarAnimaisAsync(
        Guid loteId,
        Guid proprietarioId,
        GerenciarAnimaisLoteRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove um animal específico de um lote encerrando seu vínculo ativo (<c>DataSaidaUtc</c>).
    /// </summary>
    Task<Result> RemoverAnimalAsync(
        Guid loteId,
        Guid animalId,
        Guid proprietarioId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Transfere animais em massa do lote de origem para o lote de destino preservando o histórico de movimentação.
    /// </summary>
    Task<Result<ResultadoMovimentacaoLoteDto>> TransferirAnimaisAsync(
        Guid loteOrigemId,
        Guid proprietarioId,
        TransferirAnimaisLoteRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Aplica vacinação, vermifugação ou carrapaticida coletiva nos animais ativos do lote via <c>IVacinacaoModuleApi</c>.
    /// </summary>
    Task<Result<OperacaoManejoLoteDto>> AplicarSanitarioLoteAsync(
        Guid loteId,
        Guid usuarioId,
        string role,
        AplicarSanitarioLoteRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Registra pesagens em lote (individuais ou por peso médio estimado) e atualiza o peso atual dos animais via <c>IAnimaisModuleApi</c>.
    /// </summary>
    Task<Result<OperacaoManejoLoteDto>> RegistrarPesagensLoteAsync(
        Guid loteId,
        Guid usuarioId,
        string role,
        RegistrarPesagensLoteRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Registra uma pesagem individual para um animal com suporte a idempotência via <c>ClientRequestId</c>.
    /// </summary>
    Task<Result<RegistroPesagemDto>> RegistrarPesagemIndividualAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        RegistrarPesagemRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atualiza um registro de pesagem existente de um animal e ressincroniza o peso atual no módulo <c>Animais</c>.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="pesagemId">Identificador único da pesagem a atualizar.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Papel do usuário autenticado.</param>
    /// <param name="request">Novos dados da pesagem (peso, data e observações).</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="RegistroPesagemDto"/> atualizado ou erro de validação/autorização/não encontrado.</returns>
    Task<Result<RegistroPesagemDto>> AtualizarPesagemAsync(
        Guid animalId,
        Guid pesagemId,
        Guid usuarioId,
        string role,
        AtualizarPesagemRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove um registro de pesagem de um animal (permitido ao proprietário dono ou ao autor com permissão de edição).
    /// </summary>
    Task<Result> ExcluirPesagemAsync(
        Guid animalId,
        Guid pesagemId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retorna a série histórica de pesagens, a curva de GMD e os alertas de perda de peso atípica do animal.
    /// </summary>
    Task<Result<CurvaGmdResponseDto>> ObterCurvaGmdAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        DateOnly? inicio = null,
        DateOnly? fim = null,
        decimal? limiarPerdaPercentual = null,
        CancellationToken cancellationToken = default);
}

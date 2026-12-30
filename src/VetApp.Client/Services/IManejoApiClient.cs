using VetApp.Shared.Contracts.Manejo;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Contrato do cliente HTTP para o módulo <c>Manejo</c> (lotes/piquetes, ações coletivas e curva de GMD).
/// </summary>
public interface IManejoApiClient
{
    /// <summary>
    /// Lista os lotes ativos acessíveis pelo usuário autenticado.
    /// </summary>
    Task<Result<IReadOnlyList<LoteDto>>> ListarLotesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém os detalhes de um lote com seus animais ativos e últimas operações coletivas.
    /// </summary>
    Task<Result<LoteDetalheDto>> ObterDetalheLoteAsync(Guid loteId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cria um novo lote ou piquete.
    /// </summary>
    Task<Result<LoteDto>> CriarLoteAsync(CriarLoteRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Atualiza os metadados de um lote existente.
    /// </summary>
    Task<Result<LoteDto>> AtualizarLoteAsync(Guid loteId, AtualizarLoteRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Inativa um lote existente.
    /// </summary>
    Task<Result> InativarLoteAsync(Guid loteId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Vincula animais em massa ao lote informado.
    /// </summary>
    Task<Result<ResultadoMovimentacaoLoteDto>> AdicionarAnimaisAsync(
        Guid loteId,
        GerenciarAnimaisLoteRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove um animal específico do lote.
    /// </summary>
    Task<Result> RemoverAnimalAsync(Guid loteId, Guid animalId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Transfere animais em massa para outro lote ativo.
    /// </summary>
    Task<Result<ResultadoMovimentacaoLoteDto>> TransferirAnimaisAsync(
        Guid loteOrigemId,
        TransferirAnimaisLoteRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Aplica vacina, vermífugo ou carrapaticida coletivamente no lote.
    /// </summary>
    Task<Result<OperacaoManejoLoteDto>> AplicarSanitarioLoteAsync(
        Guid loteId,
        AplicarSanitarioLoteRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Registra pesagens coletivas no lote (individuais ou por peso médio estimado).
    /// </summary>
    Task<Result<OperacaoManejoLoteDto>> RegistrarPesagensLoteAsync(
        Guid loteId,
        RegistrarPesagensLoteRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Registra uma pesagem individual para o animal.
    /// </summary>
    Task<Result<RegistroPesagemDto>> RegistrarPesagemAsync(
        Guid animalId,
        RegistrarPesagemRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atualiza um registro de pesagem existente de um animal.
    /// </summary>
    Task<Result<RegistroPesagemDto>> AtualizarPesagemAsync(
        Guid animalId,
        Guid pesagemId,
        AtualizarPesagemRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove um registro de pesagem de um animal.
    /// </summary>
    Task<Result> ExcluirPesagemAsync(
        Guid animalId,
        Guid pesagemId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém a série histórica de pesagens, GMD por intervalo e alertas de perda de peso do animal.
    /// </summary>
    Task<Result<CurvaGmdResponseDto>> ObterCurvaGmdAsync(
        Guid animalId,
        DateOnly? inicio = null,
        DateOnly? fim = null,
        decimal? limiarPerdaPercentual = null,
        CancellationToken cancellationToken = default);
}

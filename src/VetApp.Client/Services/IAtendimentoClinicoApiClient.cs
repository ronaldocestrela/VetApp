using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Contrato do cliente HTTP do módulo <c>AtendimentoClinico</c> para facilitar testes unitários e sincronização offline.
/// </summary>
public interface IAtendimentoClinicoApiClient
{
    /// <summary>
    /// Envia uma nova Ficha de Atendimento Clínico de Grandes Animais para a API.
    /// </summary>
    /// <param name="request">Dados completos da ficha clínica.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="AtendimentoClinicoDetalheDto"/> criado.</returns>
    Task<Result<AtendimentoClinicoDetalheDto>> CriarAsync(
        CriarAtendimentoClinicoRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista o histórico cronológico de atendimentos clínicos de um animal (mais recente primeiro).
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="AtendimentoClinicoResumoDto"/>.</returns>
    Task<Result<IReadOnlyList<AtendimentoClinicoResumoDto>>> ListarPorAnimalAsync(
        Guid animalId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém os detalhes completos de uma ficha de atendimento clínico pelo seu identificador.
    /// </summary>
    /// <param name="id">Identificador único do atendimento clínico.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="AtendimentoClinicoDetalheDto"/>.</returns>
    Task<Result<AtendimentoClinicoDetalheDto>> ObterPorIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Baixa o documento PDF de uma ficha de atendimento clínico a partir da API.
    /// </summary>
    /// <param name="id">Identificador único do atendimento clínico.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> contendo os bytes do PDF e o nome sugerido do arquivo.</returns>
    Task<Result<(byte[] Conteudo, string NomeArquivo)>> BaixarPdfAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}

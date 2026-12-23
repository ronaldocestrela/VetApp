using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Results;

namespace VetApp.Modules.AtendimentoClinico.Services;

/// <summary>
/// Serviço de aplicação responsável pela emissão, consulta, geração de PDF e verificação pública de documentos clínicos.
/// </summary>
public interface IDocumentoClinicoService
{
    /// <summary>
    /// Emite um novo documento clínico (Receita, Laudo ou Atestado) para um animal autorizado com permissão de edição total.
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário autenticado.</param>
    /// <param name="request">Dados estruturados do documento a emitir.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com os detalhes do documento emitido.</returns>
    Task<Result<DocumentoClinicoDetalheDto>> EmitirAsync(
        Guid veterinarioId,
        EmitirDocumentoClinicoRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista todos os documentos clínicos emitidos para o animal informado, ordenados do mais recente ao mais antigo.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o resumo dos documentos clínicos do animal.</returns>
    Task<Result<IReadOnlyList<DocumentoClinicoResumoDto>>> ListarPorAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém os detalhes completos de um documento clínico específico.
    /// </summary>
    /// <param name="id">Identificador único do documento clínico.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com os detalhes completos do documento.</returns>
    Task<Result<DocumentoClinicoDetalheDto>> ObterPorIdAsync(
        Guid id,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gera o arquivo PDF oficial de um documento clínico contendo rubrica do veterinário e QR Code de verificação.
    /// </summary>
    /// <param name="id">Identificador único do documento clínico.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com os bytes do PDF e o nome sugerido do arquivo.</returns>
    Task<Result<DocumentoPdfResult>> GerarPdfAsync(
        Guid id,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifica publicamente a autenticidade de um documento clínico a partir de seu <c>CodigoVerificacao</c>,
    /// retornando apenas metadados não sensíveis.
    /// </summary>
    /// <param name="codigoVerificacao">Código curto impresso no documento/QR Code.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="VerificacaoDocumentoPublicoDto"/> ou <see cref="ErrorType.NotFound"/>.</returns>
    Task<Result<VerificacaoDocumentoPublicoDto>> VerificarPorCodigoAsync(
        string codigoVerificacao,
        CancellationToken cancellationToken = default);
}

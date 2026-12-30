using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Results;
using VetApp.Shared.Storage;

namespace VetApp.Modules.Identidade.Services;

/// <summary>
/// Serviço responsável pelo gerenciamento da assinatura visual (rubrica PNG) do médico veterinário.
/// </summary>
public interface IVeterinarioAssinaturaService
{
    /// <summary>
    /// Valida e armazena (ou substitui) a assinatura visual PNG do médico veterinário no storage S3/MinIO.
    /// </summary>
    /// <param name="veterinarioId">Identificador único do médico veterinário autenticado.</param>
    /// <param name="conteudo">Bytes da imagem PNG enviada.</param>
    /// <param name="contentType">Tipo MIME informado no upload.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o estado atualizado da assinatura ou erro de validação/infraestrutura.</returns>
    Task<Result<VeterinarioAssinaturaStatusDto>> SalvarAssinaturaAsync(
        Guid veterinarioId,
        byte[] conteudo,
        string contentType,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Recupera a imagem PNG da assinatura visual do médico veterinário para pré-visualização autenticada.
    /// </summary>
    /// <param name="veterinarioId">Identificador único do médico veterinário.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com os bytes da imagem PNG ou <see cref="ErrorType.NotFound"/> se não cadastrada.</returns>
    Task<Result<DownloadedFileResult>> ObterAssinaturaAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove a assinatura visual cadastrada do médico veterinário (no storage e no banco).
    /// </summary>
    /// <param name="veterinarioId">Identificador único do médico veterinário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou erro.</returns>
    Task<Result> RemoverAssinaturaAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default);
}

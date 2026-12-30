using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Results;
using VetApp.Shared.Storage;

namespace VetApp.Modules.Animais.Services;

/// <summary>
/// Serviço responsável pelo gerenciamento de documentos sanitários oficiais (Mormo, AIE, certificados e GTA)
/// armazenados no MinIO e pela consolidação do resumo para emissão de GTA.
/// </summary>
public interface IDocumentoSanitarioOficialService
{
    /// <summary>
    /// Valida, envia ao storage (MinIO) e registra um documento sanitário oficial para o animal informado.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado (<c>Proprietario</c> ou <c>Veterinario</c>).</param>
    /// <param name="request">Metadados do documento sanitário oficial.</param>
    /// <param name="conteudoArquivo">Bytes do arquivo enviado (PDF ou imagem).</param>
    /// <param name="nomeArquivoOriginal">Nome original do arquivo.</param>
    /// <param name="contentType">Tipo MIME do arquivo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="DocumentoSanitarioOficialDto"/> criado.</returns>
    Task<Result<DocumentoSanitarioOficialDto>> AnexarDocumentoAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CriarDocumentoSanitarioOficialRequest request,
        byte[] conteudoArquivo,
        string nomeArquivoOriginal,
        string contentType,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os documentos sanitários oficiais de um animal com status de validade calculado.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de documentos ordenados por emissão decrescente.</returns>
    Task<Result<IReadOnlyList<DocumentoSanitarioOficialDto>>> ListarDocumentosAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Baixa o arquivo binário de um documento sanitário oficial após validar permissão de acesso ao animal.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="documentoId">Identificador único do documento oficial.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> contendo o arquivo baixado e seu nome original.</returns>
    Task<Result<(DownloadedFileResult Arquivo, string NomeArquivoOriginal)>> BaixarDocumentoAsync(
        Guid animalId,
        Guid documentoId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Exclui um documento sanitário oficial do banco de dados e remove o arquivo correspondente no MinIO.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="documentoId">Identificador único do documento oficial.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha tipada.</returns>
    Task<Result> ExcluirDocumentoAsync(
        Guid animalId,
        Guid documentoId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Consolida dados do proprietário, identificadores físicos, exames oficiais válidos, vacinas vigentes e carências
    /// em um checklist pronto para conferência e preenchimento da Guia de Trânsito Animal (GTA).
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="ResumoGtaAnimalDto"/>.</returns>
    Task<Result<ResumoGtaAnimalDto>> ObterResumoGtaAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gera um documento PDF (QuestPDF) consolidado com os dados do proprietário, identificadores, exames oficiais,
    /// vacinas vigentes, carências e checklist de pendências para preenchimento da GTA.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="ResumoGtaPdfDto"/> gerado.</returns>
    Task<Result<ResumoGtaPdfDto>> GerarResumoGtaPdfAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);
}

using VetApp.Shared.Results;

namespace VetApp.Shared.Storage;

/// <summary>
/// Dados de entrada para envio de um arquivo ao serviço de armazenamento de objetos (MinIO / S3).
/// </summary>
/// <param name="StorageKey">Chave lógica de armazenamento no bucket (ex.: <c>assinaturas/veterinarios/{id}/{guid}.png</c>).</param>
/// <param name="Conteudo">Bytes do arquivo a ser persistido.</param>
/// <param name="ContentType">Tipo MIME do arquivo (ex.: <c>image/png</c>, <c>application/pdf</c>).</param>
/// <param name="TiposMimePermitidos">Lista opcional de tipos MIME permitidos para validação defensiva.</param>
/// <param name="TamanhoMaximoBytes">Tamanho máximo permitido em bytes (padrão: 5 MB).</param>
public sealed record FileUploadRequest(
    string StorageKey,
    byte[] Conteudo,
    string ContentType,
    IReadOnlyCollection<string>? TiposMimePermitidos = null,
    long TamanhoMaximoBytes = FileStorageValidation.DefaultMaxFileSizeBytes);

/// <summary>
/// Metadados retornados após o armazenamento bem-sucedido de um arquivo.
/// </summary>
/// <param name="StorageKey">Chave lógica efetivamente gravada no bucket.</param>
/// <param name="ContentType">Tipo MIME normalizado do arquivo gravado.</param>
/// <param name="TamanhoBytes">Tamanho do arquivo em bytes.</param>
public sealed record StoredFileResult(
    string StorageKey,
    string ContentType,
    long TamanhoBytes);

/// <summary>
/// Conteúdo binário e metadados retornados ao baixar um arquivo armazenado.
/// </summary>
/// <param name="StorageKey">Chave lógica do arquivo no bucket.</param>
/// <param name="Conteudo">Bytes completos do arquivo.</param>
/// <param name="ContentType">Tipo MIME associado ao objeto armazenado.</param>
public sealed record DownloadedFileResult(
    string StorageKey,
    byte[] Conteudo,
    string ContentType);

/// <summary>
/// Abstração de armazenamento de arquivos compatível com S3/MinIO compartilhada entre módulos via DI padrão do .NET.
/// </summary>
public interface IFileStorageService
{
    /// <summary>
    /// Valida e envia um arquivo binário para o armazenamento de objetos.
    /// </summary>
    /// <param name="request">Requisição contendo chave, conteúdo, tipo MIME e limites de validação.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com os metadados do arquivo gravado ou erro de validação/infraestrutura.</returns>
    Task<Result<StoredFileResult>> UploadAsync(
        FileUploadRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Baixa o conteúdo binário de um arquivo armazenado pela sua chave lógica.
    /// </summary>
    /// <param name="storageKey">Chave lógica do objeto no bucket.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> com o arquivo baixado ou <see cref="ErrorType.NotFound"/> se inexistente.</returns>
    Task<Result<DownloadedFileResult>> DownloadAsync(
        string storageKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove um arquivo do armazenamento de objetos de forma idempotente.
    /// </summary>
    /// <param name="storageKey">Chave lógica do objeto a remover.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha na remoção.</returns>
    Task<Result> DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gera uma URL temporária pré-assinada para acesso controlado a um objeto armazenado.
    /// </summary>
    /// <param name="storageKey">Chave lógica do objeto no bucket.</param>
    /// <param name="expiracao">Tempo de validade da URL pré-assinada (entre 1 minuto e 7 dias).</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns><see cref="Result{T}"/> contendo a URL pré-assinada ou erro de validação/infraestrutura.</returns>
    Task<Result<string>> GetPresignedUrlAsync(
        string storageKey,
        TimeSpan expiracao,
        CancellationToken cancellationToken = default);
}

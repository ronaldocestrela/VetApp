using System.Net;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Util;
using VetApp.Api.Configuration;
using VetApp.Shared.Results;
using VetApp.Shared.Storage;

namespace VetApp.Api.Infrastructure.Storage;

/// <summary>
/// Implementação de <see cref="IFileStorageService"/> respaldada por MinIO (compatível com S3) via <c>AWSSDK.S3</c>.
/// </summary>
public sealed class MinioFileStorageService : IFileStorageService
{
    private readonly IAmazonS3 _s3Client;
    private readonly string _bucketName;
    private readonly SemaphoreSlim _bucketLock = new(1, 1);
    private volatile bool _bucketGarantido;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="MinioFileStorageService"/>.
    /// </summary>
    /// <param name="s3Client">Cliente S3 configurado com <c>ServiceURL</c> e <c>ForcePathStyle = true</c>.</param>
    /// <param name="settings">Configurações de ambiente contendo o bucket padrão.</param>
    public MinioFileStorageService(IAmazonS3 s3Client, EnvironmentSettings settings)
    {
        _s3Client = s3Client;
        _bucketName = settings.MinioBucketName;
    }

    /// <inheritdoc />
    public async Task<Result<StoredFileResult>> UploadAsync(
        FileUploadRequest request,
        CancellationToken cancellationToken = default)
    {
        var validacao = FileStorageValidation.ValidarUpload(request);
        if (validacao.IsFailure)
        {
            return Result.Failure<StoredFileResult>(validacao.Error);
        }

        var chaveNormalizada = FileStorageValidation.ValidarENormalizarStorageKey(request.StorageKey).Value;
        var contentTypeNormalizado = request.ContentType.Trim().ToLowerInvariant();

        try
        {
            await GarantirBucketAsync(cancellationToken);

            await using var stream = new MemoryStream(request.Conteudo, writable: false);
            var putRequest = new PutObjectRequest
            {
                BucketName = _bucketName,
                Key = chaveNormalizada,
                InputStream = stream,
                ContentType = contentTypeNormalizado,
                AutoCloseStream = false
            };

            await _s3Client.PutObjectAsync(putRequest, cancellationToken);

            return Result.Success(new StoredFileResult(
                StorageKey: chaveNormalizada,
                ContentType: contentTypeNormalizado,
                TamanhoBytes: request.Conteudo.LongLength));
        }
        catch (AmazonS3Exception ex)
        {
            return Result.Failure<StoredFileResult>(
                Error.Failure("Storage.ErroUpload", $"Não foi possível enviar o arquivo ao armazenamento S3/MinIO: {ex.Message}"));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Result.Failure<StoredFileResult>(
                Error.Failure("Storage.Indisponivel", $"Falha de comunicação com o serviço de armazenamento: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<DownloadedFileResult>> DownloadAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        var chaveResult = FileStorageValidation.ValidarENormalizarStorageKey(storageKey);
        if (chaveResult.IsFailure)
        {
            return Result.Failure<DownloadedFileResult>(chaveResult.Error);
        }

        try
        {
            var getRequest = new GetObjectRequest
            {
                BucketName = _bucketName,
                Key = chaveResult.Value
            };

            using var response = await _s3Client.GetObjectAsync(getRequest, cancellationToken);
            await using var memoryStream = new MemoryStream();
            await response.ResponseStream.CopyToAsync(memoryStream, cancellationToken);

            var contentType = string.IsNullOrWhiteSpace(response.Headers.ContentType)
                ? "application/octet-stream"
                : response.Headers.ContentType;

            return Result.Success(new DownloadedFileResult(
                StorageKey: chaveResult.Value,
                Conteudo: memoryStream.ToArray(),
                ContentType: contentType));
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound ||
                                           string.Equals(ex.ErrorCode, "NoSuchKey", StringComparison.OrdinalIgnoreCase) ||
                                           string.Equals(ex.ErrorCode, "NoSuchBucket", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<DownloadedFileResult>(
                Error.NotFound("Storage.ArquivoNaoEncontrado", "O arquivo solicitado não foi encontrado no armazenamento."));
        }
        catch (AmazonS3Exception ex)
        {
            return Result.Failure<DownloadedFileResult>(
                Error.Failure("Storage.ErroDownload", $"Não foi possível baixar o arquivo do armazenamento S3/MinIO: {ex.Message}"));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Result.Failure<DownloadedFileResult>(
                Error.Failure("Storage.Indisponivel", $"Falha de comunicação com o serviço de armazenamento: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result> DeleteAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        var chaveResult = FileStorageValidation.ValidarENormalizarStorageKey(storageKey);
        if (chaveResult.IsFailure)
        {
            return Result.Failure(chaveResult.Error);
        }

        try
        {
            var deleteRequest = new DeleteObjectRequest
            {
                BucketName = _bucketName,
                Key = chaveResult.Value
            };

            await _s3Client.DeleteObjectAsync(deleteRequest, cancellationToken);
            return Result.Success();
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound ||
                                           string.Equals(ex.ErrorCode, "NoSuchKey", StringComparison.OrdinalIgnoreCase) ||
                                           string.Equals(ex.ErrorCode, "NoSuchBucket", StringComparison.OrdinalIgnoreCase))
        {
            // Exclusão idempotente: ausência do objeto ou bucket não falha a operação.
            return Result.Success();
        }
        catch (AmazonS3Exception ex)
        {
            return Result.Failure(
                Error.Failure("Storage.ErroExclusao", $"Não foi possível remover o arquivo do armazenamento S3/MinIO: {ex.Message}"));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Result.Failure(
                Error.Failure("Storage.Indisponivel", $"Falha de comunicação com o serviço de armazenamento: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<Result<string>> GetPresignedUrlAsync(
        string storageKey,
        TimeSpan expiracao,
        CancellationToken cancellationToken = default)
    {
        var chaveResult = FileStorageValidation.ValidarENormalizarStorageKey(storageKey);
        if (chaveResult.IsFailure)
        {
            return Result.Failure<string>(chaveResult.Error);
        }

        var expiracaoResult = FileStorageValidation.ValidarExpiracaoPresignedUrl(expiracao);
        if (expiracaoResult.IsFailure)
        {
            return Result.Failure<string>(expiracaoResult.Error);
        }

        try
        {
            var request = new GetPreSignedUrlRequest
            {
                BucketName = _bucketName,
                Key = chaveResult.Value,
                Verb = HttpVerb.GET,
                Expires = DateTime.UtcNow.Add(expiracao)
            };

            var url = await _s3Client.GetPreSignedURLAsync(request);
            return Result.Success(url);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Result.Failure<string>(
                Error.Failure("Storage.ErroPresignedUrl", $"Não foi possível gerar a URL temporária de acesso: {ex.Message}"));
        }
    }

    private async Task GarantirBucketAsync(CancellationToken cancellationToken)
    {
        if (_bucketGarantido)
        {
            return;
        }

        await _bucketLock.WaitAsync(cancellationToken);
        try
        {
            if (_bucketGarantido)
            {
                return;
            }

            var existe = await AmazonS3Util.DoesS3BucketExistV2Async(_s3Client, _bucketName);
            if (!existe)
            {
                await _s3Client.PutBucketAsync(new PutBucketRequest { BucketName = _bucketName }, cancellationToken);
            }

            _bucketGarantido = true;
        }
        finally
        {
            _bucketLock.Release();
        }
    }
}

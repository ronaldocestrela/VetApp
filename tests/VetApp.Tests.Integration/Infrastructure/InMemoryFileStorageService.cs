using System.Collections.Concurrent;
using VetApp.Shared.Results;
using VetApp.Shared.Storage;

namespace VetApp.Tests.Integration.Infrastructure;

/// <summary>
/// Implementação determinística em memória de <see cref="IFileStorageService"/> utilizada nos testes de integração
/// para validar fluxos completos de upload, download e remoção sem depender de um container MinIO em execução.
/// </summary>
public sealed class InMemoryFileStorageService : IFileStorageService
{
    private readonly ConcurrentDictionary<string, (byte[] Conteudo, string ContentType)> _objetos =
        new(StringComparer.Ordinal);

    /// <inheritdoc />
    public Task<Result<StoredFileResult>> UploadAsync(
        FileUploadRequest request,
        CancellationToken cancellationToken = default)
    {
        var validacao = FileStorageValidation.ValidarUpload(request);
        if (validacao.IsFailure)
        {
            return Task.FromResult(Result.Failure<StoredFileResult>(validacao.Error));
        }

        var chave = FileStorageValidation.ValidarENormalizarStorageKey(request.StorageKey).Value;
        var contentType = request.ContentType.Trim().ToLowerInvariant();
        var copia = request.Conteudo.ToArray();

        _objetos[chave] = (copia, contentType);

        return Task.FromResult(Result.Success(new StoredFileResult(chave, contentType, copia.LongLength)));
    }

    /// <inheritdoc />
    public Task<Result<DownloadedFileResult>> DownloadAsync(
        string storageKey,
        CancellationToken cancellationToken = default)
    {
        var chaveResult = FileStorageValidation.ValidarENormalizarStorageKey(storageKey);
        if (chaveResult.IsFailure)
        {
            return Task.FromResult(Result.Failure<DownloadedFileResult>(chaveResult.Error));
        }

        if (!_objetos.TryGetValue(chaveResult.Value, out var item))
        {
            return Task.FromResult(Result.Failure<DownloadedFileResult>(
                Error.NotFound("Storage.ArquivoNaoEncontrado", "O arquivo solicitado não foi encontrado no armazenamento.")));
        }

        return Task.FromResult(Result.Success(new DownloadedFileResult(
            chaveResult.Value,
            item.Conteudo.ToArray(),
            item.ContentType)));
    }

    /// <inheritdoc />
    public Task<Result> DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        var chaveResult = FileStorageValidation.ValidarENormalizarStorageKey(storageKey);
        if (chaveResult.IsFailure)
        {
            return Task.FromResult(Result.Failure(chaveResult.Error));
        }

        _objetos.TryRemove(chaveResult.Value, out _);
        return Task.FromResult(Result.Success());
    }

    /// <inheritdoc />
    public Task<Result<string>> GetPresignedUrlAsync(
        string storageKey,
        TimeSpan expiracao,
        CancellationToken cancellationToken = default)
    {
        var chaveResult = FileStorageValidation.ValidarENormalizarStorageKey(storageKey);
        if (chaveResult.IsFailure)
        {
            return Task.FromResult(Result.Failure<string>(chaveResult.Error));
        }

        var expiracaoResult = FileStorageValidation.ValidarExpiracaoPresignedUrl(expiracao);
        if (expiracaoResult.IsFailure)
        {
            return Task.FromResult(Result.Failure<string>(expiracaoResult.Error));
        }

        return Task.FromResult(Result.Success($"https://minio.local/vetapp-tests/{chaveResult.Value}?expires={(int)expiracao.TotalSeconds}"));
    }
}

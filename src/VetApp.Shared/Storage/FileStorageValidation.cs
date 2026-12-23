using VetApp.Shared.Results;

namespace VetApp.Shared.Storage;

/// <summary>
/// Regras puras de validação para chaves de armazenamento, tipos MIME, tamanho e assinatura binária (magic bytes) de arquivos.
/// </summary>
public static class FileStorageValidation
{
    /// <summary>
    /// Tamanho máximo padrão permitido para uploads genéricos (5 MB).
    /// </summary>
    public const long DefaultMaxFileSizeBytes = 5 * 1024 * 1024;

    /// <summary>
    /// Tamanho máximo permitido para assinatura visual (rubrica PNG) de veterinário (2 MB).
    /// </summary>
    public const long MaxAssinaturaVisualBytes = 2 * 1024 * 1024;

    /// <summary>
    /// Assinatura binária padrão (8 bytes) de um arquivo PNG válido (RFC 2083).
    /// </summary>
    private static readonly byte[] PngMagicBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    /// Valida e normaliza uma chave de armazenamento S3/MinIO, impedindo path traversal e caracteres inválidos.
    /// </summary>
    /// <param name="storageKey">Chave lógica informada.</param>
    /// <returns><see cref="Result{T}"/> com a chave normalizada ou erro de validação.</returns>
    public static Result<string> ValidarENormalizarStorageKey(string? storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
        {
            return Result.Failure<string>(
                Error.Validation("Storage.ChaveObrigatoria", "A chave de armazenamento do arquivo é obrigatória."));
        }

        var normalizada = storageKey.Trim().TrimStart('/');
        if (normalizada.Length == 0 || normalizada.Length > 500)
        {
            return Result.Failure<string>(
                Error.Validation("Storage.ChaveTamanhoInvalido", "A chave de armazenamento deve possuir entre 1 e 500 caracteres."));
        }

        if (normalizada.Contains("..", StringComparison.Ordinal) ||
            normalizada.Contains('\\', StringComparison.Ordinal) ||
            normalizada.Any(char.IsControl))
        {
            return Result.Failure<string>(
                Error.Validation("Storage.ChaveInvalida", "A chave de armazenamento contém caracteres ou segmentos não permitidos."));
        }

        return Result.Success(normalizada);
    }

    /// <summary>
    /// Valida uma requisição de upload verificando chave, conteúdo não vazio, limite de tamanho e tipo MIME permitido.
    /// </summary>
    /// <param name="request">Requisição de upload a validar.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou o primeiro erro de validação encontrado.</returns>
    public static Result ValidarUpload(FileUploadRequest? request)
    {
        if (request is null)
        {
            return Result.Failure(
                Error.Validation("Storage.RequisicaoObrigatoria", "Os dados de envio do arquivo são obrigatórios."));
        }

        var chaveResult = ValidarENormalizarStorageKey(request.StorageKey);
        if (chaveResult.IsFailure)
        {
            return Result.Failure(chaveResult.Error);
        }

        if (request.Conteudo is null || request.Conteudo.Length == 0)
        {
            return Result.Failure(
                Error.Validation("Storage.ArquivoVazio", "O arquivo enviado está vazio."));
        }

        if (request.TamanhoMaximoBytes <= 0)
        {
            return Result.Failure(
                Error.Validation("Storage.LimiteInvalido", "O limite máximo de tamanho configurado é inválido."));
        }

        if (request.Conteudo.Length > request.TamanhoMaximoBytes)
        {
            var limiteMb = Math.Round(request.TamanhoMaximoBytes / (1024d * 1024d), 2);
            return Result.Failure(
                Error.Validation("Storage.ArquivoMuitoGrande", $"O arquivo excede o tamanho máximo permitido de {limiteMb:0.##} MB."));
        }

        if (string.IsNullOrWhiteSpace(request.ContentType))
        {
            return Result.Failure(
                Error.Validation("Storage.ContentTypeObrigatorio", "O tipo MIME (Content-Type) do arquivo é obrigatório."));
        }

        var contentTypeNormalizado = request.ContentType.Trim().ToLowerInvariant();
        if (request.TiposMimePermitidos is { Count: > 0 })
        {
            var permitido = request.TiposMimePermitidos.Any(
                mime => string.Equals(mime.Trim(), contentTypeNormalizado, StringComparison.OrdinalIgnoreCase));

            if (!permitido)
            {
                return Result.Failure(
                    Error.Validation(
                        "Storage.TipoMimeNaoPermitido",
                        $"O tipo de arquivo '{contentTypeNormalizado}' não é permitido para esta operação."));
            }
        }

        return Result.Success();
    }

    /// <summary>
    /// Verifica se o buffer binário informado inicia com o cabeçalho padrão de uma imagem PNG válida.
    /// </summary>
    /// <param name="conteudo">Bytes do arquivo.</param>
    /// <returns><see langword="true"/> se possuir magic bytes PNG válidos; caso contrário, <see langword="false"/>.</returns>
    public static bool PossuiAssinaturaBinariaPng(ReadOnlySpan<byte> conteudo)
    {
        if (conteudo.Length < PngMagicBytes.Length)
        {
            return false;
        }

        return conteudo[..PngMagicBytes.Length].SequenceEqual(PngMagicBytes);
    }

    /// <summary>
    /// Valida o prazo de expiração para URLs pré-assinadas (entre 1 minuto e 7 dias).
    /// </summary>
    /// <param name="expiracao">Duração solicitada.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou erro de validação.</returns>
    public static Result ValidarExpiracaoPresignedUrl(TimeSpan expiracao)
    {
        if (expiracao < TimeSpan.FromMinutes(1) || expiracao > TimeSpan.FromDays(7))
        {
            return Result.Failure(
                Error.Validation(
                    "Storage.ExpiracaoInvalida",
                    "A validade da URL pré-assinada deve estar entre 1 minuto e 7 dias."));
        }

        return Result.Success();
    }
}

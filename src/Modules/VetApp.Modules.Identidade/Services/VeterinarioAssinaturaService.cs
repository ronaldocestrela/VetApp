using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Identidade.Data;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Results;
using VetApp.Shared.Storage;

namespace VetApp.Modules.Identidade.Services;

/// <summary>
/// Implementação de <see cref="IVeterinarioAssinaturaService"/> com validação estrita de PNG (MIME, magic bytes e limite de 2 MB).
/// </summary>
public sealed class VeterinarioAssinaturaService : IVeterinarioAssinaturaService
{
    private static readonly string[] MimePermitidos = ["image/png"];

    private readonly VetAppIdentityDbContext _dbContext;
    private readonly IFileStorageService _fileStorageService;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="VeterinarioAssinaturaService"/>.
    /// </summary>
    /// <param name="dbContext">Contexto isolado do módulo de Identidade.</param>
    /// <param name="fileStorageService">Serviço de armazenamento de objetos (MinIO/S3).</param>
    public VeterinarioAssinaturaService(
        VetAppIdentityDbContext dbContext,
        IFileStorageService fileStorageService)
    {
        _dbContext = dbContext;
        _fileStorageService = fileStorageService;
    }

    /// <inheritdoc />
    public async Task<Result<VeterinarioAssinaturaStatusDto>> SalvarAssinaturaAsync(
        Guid veterinarioId,
        byte[] conteudo,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        if (conteudo is null || conteudo.Length == 0)
        {
            return Result.Failure<VeterinarioAssinaturaStatusDto>(
                Error.Validation("Identidade.AssinaturaVazia", "Envie uma imagem PNG válida para a assinatura visual."));
        }

        if (conteudo.Length > FileStorageValidation.MaxAssinaturaVisualBytes)
        {
            return Result.Failure<VeterinarioAssinaturaStatusDto>(
                Error.Validation("Identidade.AssinaturaMuitoGrande", "A imagem da assinatura visual deve ter no máximo 2 MB."));
        }

        if (!string.Equals(contentType?.Trim(), "image/png", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<VeterinarioAssinaturaStatusDto>(
                Error.Validation("Identidade.AssinaturaTipoInvalido", "A assinatura visual deve ser enviada no formato PNG (image/png)."));
        }

        // Valida magic bytes PNG para evitar arquivos renomeados ou corrompidos.
        if (!FileStorageValidation.PossuiAssinaturaBinariaPng(conteudo))
        {
            return Result.Failure<VeterinarioAssinaturaStatusDto>(
                Error.Validation("Identidade.AssinaturaPngCorrompido", "O conteúdo enviado não corresponde a uma imagem PNG válida."));
        }

        var perfil = await _dbContext.VeterinariosPerfis
            .FirstOrDefaultAsync(v => v.UserId == veterinarioId, cancellationToken);

        if (perfil is null)
        {
            return Result.Failure<VeterinarioAssinaturaStatusDto>(
                Error.NotFound("Identidade.PerfilVeterinarioNaoEncontrado", "Perfil de médico veterinário não encontrado."));
        }

        var chaveAnterior = perfil.AssinaturaStorageKey;
        var novaChave = $"assinaturas/veterinarios/{veterinarioId:D}/{Guid.NewGuid():N}.png";

        var uploadResult = await _fileStorageService.UploadAsync(
            new FileUploadRequest(
                StorageKey: novaChave,
                Conteudo: conteudo,
                ContentType: "image/png",
                TiposMimePermitidos: MimePermitidos,
                TamanhoMaximoBytes: FileStorageValidation.MaxAssinaturaVisualBytes),
            cancellationToken);

        if (uploadResult.IsFailure)
        {
            return Result.Failure<VeterinarioAssinaturaStatusDto>(uploadResult.Error);
        }

        perfil.AssinaturaStorageKey = uploadResult.Value.StorageKey;
        await _dbContext.SaveChangesAsync(cancellationToken);

        // Remove o arquivo antigo do storage em modo best-effort após persistir a nova chave no banco.
        if (!string.IsNullOrWhiteSpace(chaveAnterior) &&
            !string.Equals(chaveAnterior, perfil.AssinaturaStorageKey, StringComparison.Ordinal))
        {
            _ = await _fileStorageService.DeleteAsync(chaveAnterior, cancellationToken);
        }

        return Result.Success(new VeterinarioAssinaturaStatusDto(
            PossuiAssinaturaVisual: true,
            TamanhoBytes: uploadResult.Value.TamanhoBytes,
            ContentType: uploadResult.Value.ContentType));
    }

    /// <inheritdoc />
    public async Task<Result<DownloadedFileResult>> ObterAssinaturaAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default)
    {
        var perfil = await _dbContext.VeterinariosPerfis
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.UserId == veterinarioId, cancellationToken);

        if (perfil is null || string.IsNullOrWhiteSpace(perfil.AssinaturaStorageKey))
        {
            return Result.Failure<DownloadedFileResult>(
                Error.NotFound("Identidade.AssinaturaNaoCadastrada", "Nenhuma assinatura visual cadastrada para este veterinário."));
        }

        return await _fileStorageService.DownloadAsync(perfil.AssinaturaStorageKey, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result> RemoverAssinaturaAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default)
    {
        var perfil = await _dbContext.VeterinariosPerfis
            .FirstOrDefaultAsync(v => v.UserId == veterinarioId, cancellationToken);

        if (perfil is null)
        {
            return Result.Failure(
                Error.NotFound("Identidade.PerfilVeterinarioNaoEncontrado", "Perfil de médico veterinário não encontrado."));
        }

        var chaveAtual = perfil.AssinaturaStorageKey;
        if (string.IsNullOrWhiteSpace(chaveAtual))
        {
            return Result.Success();
        }

        var deleteResult = await _fileStorageService.DeleteAsync(chaveAtual, cancellationToken);
        if (deleteResult.IsFailure)
        {
            return deleteResult;
        }

        perfil.AssinaturaStorageKey = null;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

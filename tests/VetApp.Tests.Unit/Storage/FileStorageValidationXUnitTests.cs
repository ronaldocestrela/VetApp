using VetApp.Shared.Results;
using VetApp.Shared.Storage;
using Xunit;

namespace VetApp.Tests.Unit.Storage;

/// <summary>
/// Testes unitários em xUnit para as validações puras de chaves, MIME, tamanho e magic bytes em <see cref="FileStorageValidation"/>.
/// </summary>
public sealed class FileStorageValidationXUnitTests
{
    private static readonly byte[] PngValidoMinimo = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];

    /// <summary>
    /// Garante que chaves com path traversal ou barra invertida são rejeitadas.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("../segredo.png")]
    [InlineData("assinaturas\\vet.png")]
    public void ValidarENormalizarStorageKey_ChaveInvalida_DeveRetornarErroValidation(string chaveInvalida)
    {
        var result = FileStorageValidation.ValidarENormalizarStorageKey(chaveInvalida);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    /// <summary>
    /// Garante que chaves válidas são normalizadas removendo barras iniciais.
    /// </summary>
    [Fact]
    public void ValidarENormalizarStorageKey_ChaveValidaComBarraInicial_DeveNormalizar()
    {
        var result = FileStorageValidation.ValidarENormalizarStorageKey("/assinaturas/vet/123.png");

        Assert.True(result.IsSuccess);
        Assert.Equal("assinaturas/vet/123.png", result.Value);
    }

    /// <summary>
    /// Garante que uploads acima do limite ou com MIME não permitido são bloqueados.
    /// </summary>
    [Fact]
    public void ValidarUpload_ArquivoAcimaDoLimite_DeveRetornarErroValidation()
    {
        var request = new FileUploadRequest(
            StorageKey: "assinaturas/vet/rubrica.png",
            Conteudo: new byte[1025],
            ContentType: "image/png",
            TiposMimePermitidos: ["image/png"],
            TamanhoMaximoBytes: 1024);

        var result = FileStorageValidation.ValidarUpload(request);

        Assert.True(result.IsFailure);
        Assert.Equal("Storage.ArquivoMuitoGrande", result.Error.Code);
    }

    /// <summary>
    /// Garante que tipos MIME fora da lista permitida são rejeitados.
    /// </summary>
    [Fact]
    public void ValidarUpload_TipoMimeNaoPermitido_DeveRetornarErroValidation()
    {
        var request = new FileUploadRequest(
            StorageKey: "assinaturas/vet/rubrica.jpg",
            Conteudo: PngValidoMinimo,
            ContentType: "image/jpeg",
            TiposMimePermitidos: ["image/png"],
            TamanhoMaximoBytes: FileStorageValidation.MaxAssinaturaVisualBytes);

        var result = FileStorageValidation.ValidarUpload(request);

        Assert.True(result.IsFailure);
        Assert.Equal("Storage.TipoMimeNaoPermitido", result.Error.Code);
    }

    /// <summary>
    /// Garante detecção correta de assinatura binária PNG (magic bytes).
    /// </summary>
    [Fact]
    public void PossuiAssinaturaBinariaPng_DeveDistinguirPngValidoDeBytesFalsos()
    {
        Assert.True(FileStorageValidation.PossuiAssinaturaBinariaPng(PngValidoMinimo));
        Assert.False(FileStorageValidation.PossuiAssinaturaBinariaPng([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46]));
        Assert.False(FileStorageValidation.PossuiAssinaturaBinariaPng([0x89, 0x50, 0x4E]));
    }

    /// <summary>
    /// Garante validação dos limites de expiração de URL pré-assinada.
    /// </summary>
    [Fact]
    public void ValidarExpiracaoPresignedUrl_ForaDoIntervalo_DeveRetornarErroValidation()
    {
        Assert.True(FileStorageValidation.ValidarExpiracaoPresignedUrl(TimeSpan.FromSeconds(30)).IsFailure);
        Assert.True(FileStorageValidation.ValidarExpiracaoPresignedUrl(TimeSpan.FromDays(8)).IsFailure);
        Assert.True(FileStorageValidation.ValidarExpiracaoPresignedUrl(TimeSpan.FromMinutes(15)).IsSuccess);
    }
}

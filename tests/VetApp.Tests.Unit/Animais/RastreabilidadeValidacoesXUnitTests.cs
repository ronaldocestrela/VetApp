using VetApp.Modules.Animais.Validation;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Results;
using Xunit;

namespace VetApp.Tests.Unit.Animais;

/// <summary>
/// Testes unitários xUnit (TDD) para validações puras de rastreabilidade física, documentos sanitários oficiais
/// e cálculos de desempenho de cria do módulo <c>Animais</c>.
/// </summary>
public sealed class RastreabilidadeValidacoesXUnitTests
{
    [Fact]
    public void ValidarIdentificador_QuandoCodigoVazio_DeveRetornarValidation()
    {
        var result = AnimaisValidacoes.ValidarIdentificador(TipoIdentificadorFisico.BrincoVisual, "   ");

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("Animais.IdentificadorCodigoObrigatorio", result.Error.Code);
    }

    [Fact]
    public void ValidarIdentificador_QuandoCodigoExcede80Caracteres_DeveRetornarValidation()
    {
        var codigoLongo = new string('9', 81);
        var result = AnimaisValidacoes.ValidarIdentificador(TipoIdentificadorFisico.ChipRfid, codigoLongo);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("Animais.IdentificadorCodigoMuitoLongo", result.Error.Code);
    }

    [Fact]
    public void ValidarIdentificador_QuandoTipoInvalido_DeveRetornarValidation()
    {
        var result = AnimaisValidacoes.ValidarIdentificador((TipoIdentificadorFisico)999, "BR-001");

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Fact]
    public void ValidarIdentificador_QuandoDadosValidos_DeveRetornarSucesso()
    {
        var result = AnimaisValidacoes.ValidarIdentificador(TipoIdentificadorFisico.ChipRfid, "982000123456789");

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData(45, StatusValidadeDocumentoOficial.Valido)]
    [InlineData(30, StatusValidadeDocumentoOficial.Vencendo)]
    [InlineData(0, StatusValidadeDocumentoOficial.Vencendo)]
    [InlineData(-1, StatusValidadeDocumentoOficial.Vencido)]
    public void CalcularStatusValidadeDocumento_DeveClassificarCorretamentePorDiasRestantes(
        int diasOffset,
        StatusValidadeDocumentoOficial esperado)
    {
        var hoje = new DateOnly(2026, 12, 23);
        var validade = hoje.AddDays(diasOffset);

        var (status, dias) = AnimaisValidacoes.CalcularStatusValidadeDocumento(validade, hoje);

        Assert.Equal(esperado, status);
        Assert.Equal(diasOffset, dias);
    }

    [Fact]
    public void CalcularStatusValidadeDocumento_QuandoSemValidade_DeveRetornarSemValidade()
    {
        var hoje = new DateOnly(2026, 12, 23);

        var (status, dias) = AnimaisValidacoes.CalcularStatusValidadeDocumento(null, hoje);

        Assert.Equal(StatusValidadeDocumentoOficial.SemValidade, status);
        Assert.Null(dias);
    }

    [Fact]
    public void ValidarDocumentoOficial_QuandoValidadeAnteriorAEmissao_DeveRetornarValidation()
    {
        var request = new CriarDocumentoSanitarioOficialRequest(
            TipoDocumentoSanitarioOficial.ExameAie,
            "LAUDO-123",
            "LabVet Credenciado",
            new DateOnly(2026, 12, 10),
            new DateOnly(2026, 12, 1),
            ResultadoExameOficial.Negativo);

        var result = AnimaisValidacoes.ValidarDocumentoOficial(request);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Fact]
    public void ValidarGenealogiaECria_QuandoDataDesmamaAnteriorANascimento_DeveRetornarValidation()
    {
        var result = AnimaisValidacoes.ValidarGenealogiaECria(
            paiId: null,
            maeId: null,
            nomePaiExterno: "Touro A",
            nomeMaeExterno: "Vaca B",
            linhagemGenetica: "Nelore PO",
            pesoNascimentoKg: 34m,
            dataNascimento: new DateOnly(2026, 6, 10),
            pesoDesmamaKg: 190m,
            dataDesmama: new DateOnly(2026, 6, 1));

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }

    [Fact]
    public void ValidarGenealogiaECria_QuandoPaiIgualAMae_DeveRetornarValidation()
    {
        var mesmoId = Guid.NewGuid();
        var result = AnimaisValidacoes.ValidarGenealogiaECria(
            paiId: mesmoId,
            maeId: mesmoId,
            nomePaiExterno: null,
            nomeMaeExterno: null,
            linhagemGenetica: null,
            pesoNascimentoKg: null,
            dataNascimento: null,
            pesoDesmamaKg: null,
            dataDesmama: null);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
    }
}

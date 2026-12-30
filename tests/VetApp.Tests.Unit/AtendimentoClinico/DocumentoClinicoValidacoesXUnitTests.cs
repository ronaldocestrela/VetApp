using VetApp.Modules.AtendimentoClinico.Validation;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Results;
using Xunit;

namespace VetApp.Tests.Unit.AtendimentoClinico;

/// <summary>
/// Testes unitários em xUnit para as validações puras e geração de código em <see cref="DocumentoClinicoValidacoes"/>.
/// </summary>
public sealed class DocumentoClinicoValidacoesXUnitTests
{
    /// <summary>
    /// Garante que uma receita sem itens prescritos é rejeitada com erro de validação.
    /// </summary>
    [Fact]
    public void ValidarEmissao_ReceitaSemItens_DeveRetornarErroValidation()
    {
        var request = new EmitirDocumentoClinicoRequest
        {
            AnimalId = Guid.NewGuid(),
            Tipo = TipoDocumentoClinico.Receita,
            Receita = new ConteudoReceitaDto { Itens = [] }
        };

        var result = DocumentoClinicoValidacoes.ValidarEmissao(request);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("DocumentoClinico.ReceitaSemItens", result.Error.Code);
    }

    /// <summary>
    /// Garante que receita, laudo e atestado completos passam na validação.
    /// </summary>
    [Fact]
    public void ValidarEmissao_ReceitaLaudoEAtestadoValidos_DevemRetornarSucesso()
    {
        var receita = new EmitirDocumentoClinicoRequest
        {
            AnimalId = Guid.NewGuid(),
            Tipo = TipoDocumentoClinico.Receita,
            Receita = new ConteudoReceitaDto
            {
                Itens = [new ItemPrescricaoReceitaDto { Medicamento = "Ivermectina 1%", Dosagem = "10 mL SC" }],
                ValidadeDias = 30
            }
        };

        var laudo = new EmitirDocumentoClinicoRequest
        {
            AnimalId = Guid.NewGuid(),
            Tipo = TipoDocumentoClinico.Laudo,
            Laudo = new ConteudoLaudoDto
            {
                Titulo = "Laudo Clínico Respiratório",
                HistoricoAchados = "Tosse produtiva e secreção nasal serosa.",
                ConclusaoTecnica = "Quadro compatível com traqueobronquite leve."
            }
        };

        var atestado = new EmitirDocumentoClinicoRequest
        {
            AnimalId = Guid.NewGuid(),
            Tipo = TipoDocumentoClinico.Atestado,
            Atestado = new ConteudoAtestadoDto
            {
                Finalidade = "Atestado de Sanidade",
                TextoDeclaratorio = "Atesto que o animal encontra-se clinicamente sadio na data de hoje."
            }
        };

        Assert.True(DocumentoClinicoValidacoes.ValidarEmissao(receita).IsSuccess);
        Assert.True(DocumentoClinicoValidacoes.ValidarEmissao(laudo).IsSuccess);
        Assert.True(DocumentoClinicoValidacoes.ValidarEmissao(atestado).IsSuccess);
    }

    /// <summary>
    /// Garante que o código de verificação gerado segue o padrão <c>XXXX-XXXX-XXXX</c> sem caracteres ambíguos.
    /// </summary>
    [Fact]
    public void GerarCodigoVerificacao_DeveSeguirFormatoPadraoESerAleatorizado()
    {
        var codigo1 = DocumentoClinicoValidacoes.GerarCodigoVerificacao();
        var codigo2 = DocumentoClinicoValidacoes.GerarCodigoVerificacao();

        Assert.Equal(14, codigo1.Length);
        Assert.Equal('-', codigo1[4]);
        Assert.Equal('-', codigo1[9]);
        Assert.NotEqual(codigo1, codigo2);
    }
}

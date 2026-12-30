using VetApp.Modules.Vacinacao.Validation;
using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Shared.Results;
using Xunit;

namespace VetApp.Tests.Unit.Vacinacao;

/// <summary>
/// Testes unitários em xUnit para as regras de validação e cálculo de status sanitário do módulo <c>Vacinacao</c>.
/// </summary>
public sealed class VacinacaoValidacoesXUnitTests
{
    private static readonly DateOnly HojeReferencia = new(2026, 12, 20);

    /// <summary>
    /// Garante que um registro de vacina válido passa nas validações.
    /// </summary>
    [Fact]
    public void ValidarRegistro_ComDadosValidos_DeveRetornarSucesso()
    {
        var resultado = VacinacaoValidacoes.ValidarRegistro(
            tipo: TipoAplicacaoSanitaria.Vacina,
            nomeProduto: "Vacina Aftosa Bivalente",
            dataAplicacao: new DateOnly(2026, 12, 10),
            proximaDose: new DateOnly(2027, 6, 10),
            observacoes: "Lote 1234",
            hoje: HojeReferencia);

        Assert.True(resultado.IsSuccess);
    }

    /// <summary>
    /// Garante que <c>ProximaDose</c> anterior à <c>DataAplicacao</c> é rejeitada com erro de validação.
    /// </summary>
    [Fact]
    public void ValidarRegistro_ComProximaDoseAnteriorADataAplicacao_DeveRetornarValidation()
    {
        var resultado = VacinacaoValidacoes.ValidarRegistro(
            tipo: TipoAplicacaoSanitaria.Vermifugo,
            nomeProduto: "Ivermectina 1%",
            dataAplicacao: new DateOnly(2026, 12, 15),
            proximaDose: new DateOnly(2026, 12, 14),
            observacoes: null,
            hoje: HojeReferencia);

        Assert.True(resultado.IsFailure);
        Assert.Equal(ErrorType.Validation, resultado.Error.Type);
        Assert.Equal("Vacinacao.ProximaDoseInvalida", resultado.Error.Code);
    }

    /// <summary>
    /// Garante que <c>ProximaDose</c> igual à <c>DataAplicacao</c> é aceita.
    /// </summary>
    [Fact]
    public void ValidarRegistro_ComProximaDoseIgualADataAplicacao_DeveRetornarSucesso()
    {
        var resultado = VacinacaoValidacoes.ValidarRegistro(
            tipo: TipoAplicacaoSanitaria.Vacina,
            nomeProduto: "Raiva Bovina",
            dataAplicacao: new DateOnly(2026, 12, 20),
            proximaDose: new DateOnly(2026, 12, 20),
            observacoes: null,
            hoje: HojeReferencia);

        Assert.True(resultado.IsSuccess);
    }

    /// <summary>
    /// Garante que <c>DataAplicacao</c> futura é rejeitada conforme regra de negócio.
    /// </summary>
    [Fact]
    public void ValidarRegistro_ComDataAplicacaoFutura_DeveRetornarValidation()
    {
        var resultado = VacinacaoValidacoes.ValidarRegistro(
            tipo: TipoAplicacaoSanitaria.Vacina,
            nomeProduto: "Clostridiose",
            dataAplicacao: new DateOnly(2026, 12, 21),
            proximaDose: null,
            observacoes: null,
            hoje: HojeReferencia);

        Assert.True(resultado.IsFailure);
        Assert.Equal(ErrorType.Validation, resultado.Error.Type);
        Assert.Equal("Vacinacao.DataAplicacaoFutura", resultado.Error.Code);
    }

    /// <summary>
    /// Garante que nome de produto vazio é rejeitado.
    /// </summary>
    [Fact]
    public void ValidarRegistro_ComNomeProdutoVazio_DeveRetornarValidation()
    {
        var resultado = VacinacaoValidacoes.ValidarRegistro(
            tipo: TipoAplicacaoSanitaria.Vermifugo,
            nomeProduto: "   ",
            dataAplicacao: new DateOnly(2026, 12, 1),
            proximaDose: null,
            observacoes: null,
            hoje: HojeReferencia);

        Assert.True(resultado.IsFailure);
        Assert.Equal(ErrorType.Validation, resultado.Error.Type);
        Assert.Equal("Vacinacao.NomeProdutoObrigatorio", resultado.Error.Code);
    }

    /// <summary>
    /// Verifica o cálculo determinístico de status sanitário (EmDia, ProximaDoVencimento com janela de 30 dias e Vencida).
    /// </summary>
    /// <param name="diasAteProximaDose">Deslocamento em dias em relação à data de referência (<c>null</c> quando não há próxima dose).</param>
    /// <param name="esperadoVencida">Valor esperado para a flag <c>Vencida</c>.</param>
    /// <param name="esperadoProxima">Valor esperado para a flag <c>ProximaDoVencimento</c>.</param>
    /// <param name="esperadoStatus">Status consolidado esperado.</param>
    [Theory]
    [InlineData(null, false, false, StatusSanitario.EmDia)]
    [InlineData(31, false, false, StatusSanitario.EmDia)]
    [InlineData(30, false, true, StatusSanitario.ProximaDoVencimento)]
    [InlineData(0, false, true, StatusSanitario.ProximaDoVencimento)]
    [InlineData(-1, true, false, StatusSanitario.Vencida)]
    public void CalcularStatus_DeveClassificarCorretamente(
        int? diasAteProximaDose,
        bool esperadoVencida,
        bool esperadoProxima,
        StatusSanitario esperadoStatus)
    {
        DateOnly? proximaDose = diasAteProximaDose.HasValue
            ? HojeReferencia.AddDays(diasAteProximaDose.Value)
            : null;

        var (vencida, proximaDoVencimento, status) = VacinacaoValidacoes.CalcularStatus(proximaDose, HojeReferencia);

        Assert.Equal(esperadoVencida, vencida);
        Assert.Equal(esperadoProxima, proximaDoVencimento);
        Assert.Equal(esperadoStatus, status);
    }

    /// <summary>
    /// Garante cálculo exato das datas de liberação de carência e dos dias restantes (ativo enquanto hoje &lt; dataLiberacao).
    /// </summary>
    [Fact]
    public void CalcularCarencia_DeveCalcularDataLiberacaoEDiasRestantesComPrecisao()
    {
        var dataAplicacao = new DateOnly(2026, 12, 10);
        var liberacaoCarne = VacinacaoValidacoes.CalcularDataLiberacao(dataAplicacao, 14);
        var liberacaoLeite = VacinacaoValidacoes.CalcularDataLiberacao(dataAplicacao, 5);
        var semCarencia = VacinacaoValidacoes.CalcularDataLiberacao(dataAplicacao, 0);

        Assert.Equal(new DateOnly(2026, 12, 24), liberacaoCarne);
        Assert.Equal(new DateOnly(2026, 12, 15), liberacaoLeite);
        Assert.Null(semCarencia);

        // Em 2026-12-20: carne tem 4 dias restantes (libera em 24/12), leite já venceu em 15/12 (0 dias).
        Assert.Equal(4, VacinacaoValidacoes.CalcularDiasRestantesCarencia(liberacaoCarne, HojeReferencia));
        Assert.Equal(0, VacinacaoValidacoes.CalcularDiasRestantesCarencia(liberacaoLeite, HojeReferencia));
        // No próprio dia da liberação, restam 0 dias.
        Assert.Equal(0, VacinacaoValidacoes.CalcularDiasRestantesCarencia(liberacaoCarne, new DateOnly(2026, 12, 24)));
    }

    /// <summary>
    /// Garante que dias de carência negativos (carne ou leite) são rejeitados com erro de validação.
    /// </summary>
    [Fact]
    public void ValidarRegistro_ComCarenciaNegativa_DeveRetornarValidation()
    {
        var resCarne = VacinacaoValidacoes.ValidarRegistro(
            TipoAplicacaoSanitaria.Vermifugo,
            "Ivermectina 1%",
            new DateOnly(2026, 12, 10),
            null,
            null,
            HojeReferencia,
            carenciaCarneDias: -1);

        var resLeite = VacinacaoValidacoes.ValidarRegistro(
            TipoAplicacaoSanitaria.Vermifugo,
            "Ivermectina 1%",
            new DateOnly(2026, 12, 10),
            null,
            null,
            HojeReferencia,
            carenciaLeiteDias: -5);

        Assert.True(resCarne.IsFailure);
        Assert.Equal("Vacinacao.CarenciaCarneInvalida", resCarne.Error.Code);
        Assert.True(resLeite.IsFailure);
        Assert.Equal("Vacinacao.CarenciaLeiteInvalida", resLeite.Error.Code);
    }
}

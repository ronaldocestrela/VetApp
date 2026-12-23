using VetApp.Modules.AtendimentoClinico.Validation;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Results;
using Xunit;

namespace VetApp.Tests.Unit.AtendimentoClinico;

/// <summary>
/// Testes unitários em xUnit para as regras puras de validação do módulo <c>AtendimentoClinico</c>.
/// </summary>
public sealed class AtendimentoClinicoValidacoesXUnitTests
{
    private static CriarAtendimentoClinicoRequest CriarRequestValidoMinimo() => new(
        AnimalId: Guid.NewGuid(),
        DataAtendimentoUtc: null,
        QueixaPrincipal: "Claudicação em membro anterior direito há 2 dias.",
        HistoricoMedicoPregresso: null,
        FormaContencao: null,
        Temperamento: null,
        NivelConsciencia: null,
        Postura: null,
        EstadoNutricional: null,
        FrequenciaCardiacaBpm: null,
        ClassificacaoFC: null,
        FrequenciaRespiratoriaMpm: null,
        ClassificacaoFR: null,
        TemperaturaCelsius: null,
        ClassificacaoTemp: null,
        Hidratacao: null,
        Mucosa: null,
        GloboOcular: null,
        Comportamento: null,
        TempoPreenchimentoCapilar: null,
        Pulso: null,
        ExamesSistemas: null,
        SuspeitaClinica: null,
        ExamesComplementares: null,
        Prognostico: null,
        PrescricaoTratamentos: null);

    /// <summary>
    /// Garante que uma ficha mínima contendo apenas animal e queixa principal é aceita.
    /// </summary>
    [Fact]
    public void ValidarCriacao_DeveRetornarSucesso_QuandoFichaMinimaForValida()
    {
        var result = AtendimentoClinicoValidacoes.ValidarCriacao(CriarRequestValidoMinimo());

        Assert.True(result.IsSuccess);
    }

    /// <summary>
    /// Garante que uma ficha completa com todos os campos clínicos e múltiplos sistemas é aceita.
    /// </summary>
    [Fact]
    public void ValidarCriacao_DeveRetornarSucesso_QuandoFichaCompletaForValida()
    {
        var request = CriarRequestValidoMinimo() with
        {
            HistoricoMedicoPregresso = "Vacinação em dia, sem cirurgias anteriores.",
            FormaContencao = "Tronco de contenção",
            Temperamento = Temperamento.Docil,
            NivelConsciencia = NivelConsciencia.Alerta,
            Postura = Postura.Quadrupedal,
            EstadoNutricional = EstadoNutricional.Regular,
            FrequenciaCardiacaBpm = 44,
            ClassificacaoFC = ClassificacaoFrequenciaCardiaca.Normocardia,
            FrequenciaRespiratoriaMpm = 16,
            ClassificacaoFR = ClassificacaoFrequenciaRespiratoria.Normopneia,
            TemperaturaCelsius = 38.2m,
            ClassificacaoTemp = ClassificacaoTemperatura.Normotermia,
            Hidratacao = "Normohidratado",
            Mucosa = "Rósea",
            GloboOcular = "Normal",
            Comportamento = "Calmo",
            TempoPreenchimentoCapilar = "2 segundos",
            Pulso = "Forte e regular",
            ExamesSistemas =
            [
                new ExameSistemaRequest(SistemaCorporal.Respiratorio, "Sem secreções", "Murmúrio vesicular normal", "Traqueia livre", "Claro pulmonar"),
                new ExameSistemaRequest(SistemaCorporal.Locomotor, "Aumento de volume em boleto", null, "Sensibilidade à palpação", null)
            ],
            SuspeitaClinica = "Tendinite superficial aguda",
            ExamesComplementares = "Ultrassonografia de tendão flexor",
            Prognostico = "Favorável com repouso",
            PrescricaoTratamentos = "Fenilbutazona 4,4 mg/kg IV a cada 24h por 3 dias."
        };

        var result = AtendimentoClinicoValidacoes.ValidarCriacao(request);

        Assert.True(result.IsSuccess);
    }

    /// <summary>
    /// Rejeita criação quando o identificador do animal for vazio.
    /// </summary>
    [Fact]
    public void ValidarCriacao_DeveRetornarValidation_QuandoAnimalIdForVazio()
    {
        var request = CriarRequestValidoMinimo() with { AnimalId = Guid.Empty };

        var result = AtendimentoClinicoValidacoes.ValidarCriacao(request);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("AtendimentoClinico.AnimalObrigatorio", result.Error.Code);
    }

    /// <summary>
    /// Rejeita criação quando a queixa principal estiver vazia ou apenas com espaços.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidarCriacao_DeveRetornarValidation_QuandoQueixaPrincipalForVazia(string queixa)
    {
        var request = CriarRequestValidoMinimo() with { QueixaPrincipal = queixa };

        var result = AtendimentoClinicoValidacoes.ValidarCriacao(request);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("AtendimentoClinico.QueixaPrincipalObrigatoria", result.Error.Code);
    }

    /// <summary>
    /// Rejeita frequência cardíaca fora da faixa fisiológica plausível (1 a 300 bpm).
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    [InlineData(301)]
    public void ValidarCriacao_DeveRetornarValidation_QuandoFrequenciaCardiacaForInvalida(int fc)
    {
        var request = CriarRequestValidoMinimo() with { FrequenciaCardiacaBpm = fc };

        var result = AtendimentoClinicoValidacoes.ValidarCriacao(request);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("AtendimentoClinico.FrequenciaCardiacaInvalida", result.Error.Code);
    }

    /// <summary>
    /// Rejeita frequência respiratória fora da faixa fisiológica plausível (1 a 200 mpm).
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(201)]
    public void ValidarCriacao_DeveRetornarValidation_QuandoFrequenciaRespiratoriaForInvalida(int fr)
    {
        var request = CriarRequestValidoMinimo() with { FrequenciaRespiratoriaMpm = fr };

        var result = AtendimentoClinicoValidacoes.ValidarCriacao(request);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("AtendimentoClinico.FrequenciaRespiratoriaInvalida", result.Error.Code);
    }

    /// <summary>
    /// Rejeita temperatura corporal fora da faixa fisiológica plausível (25,0 a 46,0 °C).
    /// </summary>
    [Theory]
    [InlineData(24.9)]
    [InlineData(46.1)]
    public void ValidarCriacao_DeveRetornarValidation_QuandoTemperaturaForInvalida(double temp)
    {
        var request = CriarRequestValidoMinimo() with { TemperaturaCelsius = (decimal)temp };

        var result = AtendimentoClinicoValidacoes.ValidarCriacao(request);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("AtendimentoClinico.TemperaturaInvalida", result.Error.Code);
    }

    /// <summary>
    /// Rejeita sistemas corporais duplicados na mesma ficha de atendimento clínico.
    /// </summary>
    [Fact]
    public void ValidarCriacao_DeveRetornarValidation_QuandoExamesSistemasTiveremSistemaDuplicado()
    {
        var request = CriarRequestValidoMinimo() with
        {
            ExamesSistemas =
            [
                new ExameSistemaRequest(SistemaCorporal.Cardiaco, "Normal", "Bulhas normofonéticas", null, null),
                new ExameSistemaRequest(SistemaCorporal.Cardiaco, "Duplicado", null, null, null)
            ]
        };

        var result = AtendimentoClinicoValidacoes.ValidarCriacao(request);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("AtendimentoClinico.SistemaDuplicado", result.Error.Code);
    }

    /// <summary>
    /// Rejeita valores de enum não definidos.
    /// </summary>
    [Fact]
    public void ValidarCriacao_DeveRetornarValidation_QuandoEnumClinicoForInvalido()
    {
        var request = CriarRequestValidoMinimo() with { Temperamento = (Temperamento)999 };

        var result = AtendimentoClinicoValidacoes.ValidarCriacao(request);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("AtendimentoClinico.EnumInvalido", result.Error.Code);
    }

    /// <summary>
    /// Garante que os sistemas Gênito-urinário e Reprodutor são aceitos simultaneamente na mesma ficha.
    /// </summary>
    [Fact]
    public void ValidarCriacao_DeveRetornarSucesso_QuandoIncluirSistemaGenitoUrinarioEReprodutor()
    {
        var request = CriarRequestValidoMinimo() with
        {
            ExamesSistemas =
            [
                new ExameSistemaRequest(SistemaCorporal.GenitoUrinario, "Micção normal", null, "Bexiga sem distensão", null),
                new ExameSistemaRequest(SistemaCorporal.Reprodutor, "Vulva sem secreções anormais", null, "Útero involuído", null)
            ]
        };

        var result = AtendimentoClinicoValidacoes.ValidarCriacao(request);

        Assert.True(result.IsSuccess);
    }

    /// <summary>
    /// Rejeita duplicidade do sistema Reprodutor na mesma ficha.
    /// </summary>
    [Fact]
    public void ValidarCriacao_DeveRetornarValidation_QuandoSistemaReprodutorForDuplicado()
    {
        var request = CriarRequestValidoMinimo() with
        {
            ExamesSistemas =
            [
                new ExameSistemaRequest(SistemaCorporal.Reprodutor, "Achado 1", null, null, null),
                new ExameSistemaRequest(SistemaCorporal.Reprodutor, "Achado 2", null, null, null)
            ]
        };

        var result = AtendimentoClinicoValidacoes.ValidarCriacao(request);

        Assert.True(result.IsFailure);
        Assert.Equal(ErrorType.Validation, result.Error.Type);
        Assert.Equal("AtendimentoClinico.SistemaDuplicado", result.Error.Code);
    }
}

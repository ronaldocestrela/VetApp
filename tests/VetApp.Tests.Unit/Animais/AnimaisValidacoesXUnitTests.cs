using VetApp.Modules.Animais.Validation;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Results;
using Xunit;

namespace VetApp.Tests.Unit.Animais;

/// <summary>
/// Testes unitários em xUnit para as regras de validação de domínio do módulo <c>Animais</c>.
/// </summary>
public sealed class AnimaisValidacoesXUnitTests
{
    /// <summary>
    /// Garante que dados válidos de cadastro de animal passam na validação.
    /// </summary>
    [Fact]
    public void ValidarDadosAnimal_ComDadosValidos_DeveRetornarSucesso()
    {
        var resultado = AnimaisValidacoes.ValidarDadosAnimal(
            nome: "Estrela",
            especie: EspecieAnimal.Equino,
            raca: "Mangalarga Marchador",
            idadeMeses: 48,
            tamanhoCm: 152.5m,
            pesoKg: 430.0m,
            alimentacao: "Pasto e ração balanceada",
            ambienteVive: "Baia e piquete");

        Assert.True(resultado.IsSuccess);
    }

    /// <summary>
    /// Garante que nome vazio ou apenas espaços é rejeitado com erro de validação.
    /// </summary>
    /// <param name="nomeInvalido">Valor inválido para o nome do animal.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidarDadosAnimal_ComNomeVazio_DeveRetornarValidation(string nomeInvalido)
    {
        var resultado = AnimaisValidacoes.ValidarDadosAnimal(
            nome: nomeInvalido,
            especie: EspecieAnimal.Bovino,
            raca: null,
            idadeMeses: null,
            tamanhoCm: null,
            pesoKg: null,
            alimentacao: null,
            ambienteVive: null);

        Assert.True(resultado.IsFailure);
        Assert.Equal(ErrorType.Validation, resultado.Error.Type);
        Assert.Equal("Animais.NomeObrigatorio", resultado.Error.Code);
    }

    /// <summary>
    /// Garante que nome acima de 100 caracteres é rejeitado.
    /// </summary>
    [Fact]
    public void ValidarDadosAnimal_ComNomeAcimaDe100Caracteres_DeveRetornarValidation()
    {
        var resultado = AnimaisValidacoes.ValidarDadosAnimal(
            nome: new string('A', 101),
            especie: EspecieAnimal.Bovino,
            raca: null,
            idadeMeses: null,
            tamanhoCm: null,
            pesoKg: null,
            alimentacao: null,
            ambienteVive: null);

        Assert.True(resultado.IsFailure);
        Assert.Equal(ErrorType.Validation, resultado.Error.Type);
        Assert.Equal("Animais.NomeMuitoLongo", resultado.Error.Code);
    }

    /// <summary>
    /// Garante que espécie fora do enum definido é rejeitada.
    /// </summary>
    [Fact]
    public void ValidarDadosAnimal_ComEspecieInvalida_DeveRetornarValidation()
    {
        var resultado = AnimaisValidacoes.ValidarDadosAnimal(
            nome: "Touro",
            especie: (EspecieAnimal)777,
            raca: null,
            idadeMeses: null,
            tamanhoCm: null,
            pesoKg: null,
            alimentacao: null,
            ambienteVive: null);

        Assert.True(resultado.IsFailure);
        Assert.Equal(ErrorType.Validation, resultado.Error.Type);
        Assert.Equal("Animais.EspecieInvalida", resultado.Error.Code);
    }

    /// <summary>
    /// Garante que peso menor ou igual a zero é rejeitado.
    /// </summary>
    /// <param name="pesoInvalido">Peso inválido em quilogramas.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-10.5)]
    public void ValidarDadosAnimal_ComPesoMenorOuIgualAZero_DeveRetornarValidation(decimal pesoInvalido)
    {
        var resultado = AnimaisValidacoes.ValidarDadosAnimal(
            nome: "Mimosa",
            especie: EspecieAnimal.Bovino,
            raca: "Nelore",
            idadeMeses: 24,
            tamanhoCm: 140m,
            pesoKg: pesoInvalido,
            alimentacao: null,
            ambienteVive: null);

        Assert.True(resultado.IsFailure);
        Assert.Equal(ErrorType.Validation, resultado.Error.Type);
        Assert.Equal("Animais.PesoInvalido", resultado.Error.Code);
    }

    /// <summary>
    /// Garante que tamanho menor ou igual a zero é rejeitado.
    /// </summary>
    /// <param name="tamanhoInvalido">Tamanho inválido em centímetros.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ValidarDadosAnimal_ComTamanhoMenorOuIgualAZero_DeveRetornarValidation(decimal tamanhoInvalido)
    {
        var resultado = AnimaisValidacoes.ValidarDadosAnimal(
            nome: "Trovão",
            especie: EspecieAnimal.Equino,
            raca: null,
            idadeMeses: 36,
            tamanhoCm: tamanhoInvalido,
            pesoKg: 420m,
            alimentacao: null,
            ambienteVive: null);

        Assert.True(resultado.IsFailure);
        Assert.Equal(ErrorType.Validation, resultado.Error.Type);
        Assert.Equal("Animais.TamanhoInvalido", resultado.Error.Code);
    }

    /// <summary>
    /// Garante que idade negativa em meses é rejeitada.
    /// </summary>
    [Fact]
    public void ValidarDadosAnimal_ComIdadeNegativa_DeveRetornarValidation()
    {
        var resultado = AnimaisValidacoes.ValidarDadosAnimal(
            nome: "Cabrito",
            especie: EspecieAnimal.Caprino,
            raca: "Boer",
            idadeMeses: -2,
            tamanhoCm: null,
            pesoKg: 25m,
            alimentacao: null,
            ambienteVive: null);

        Assert.True(resultado.IsFailure);
        Assert.Equal(ErrorType.Validation, resultado.Error.Type);
        Assert.Equal("Animais.IdadeInvalida", resultado.Error.Code);
    }

    /// <summary>
    /// Garante que dados válidos de genealogia e cria (completos ou todos nulos) passam na validação.
    /// </summary>
    [Fact]
    public void ValidarGenealogiaECria_ComDadosValidosOuNulos_DeveRetornarSucesso()
    {
        var vazio = AnimaisValidacoes.ValidarGenealogiaECria(null, null, null, null, null, null, null, null, null);
        Assert.True(vazio.IsSuccess);

        var completo = AnimaisValidacoes.ValidarGenealogiaECria(
            paiId: Guid.NewGuid(),
            maeId: Guid.NewGuid(),
            nomePaiExterno: "Touro Importado",
            nomeMaeExterno: "Matriz Elite",
            linhagemGenetica: "Nelore PO",
            pesoNascimentoKg: 35.5m,
            dataNascimento: new DateOnly(2026, 1, 10),
            pesoDesmamaKg: 210m,
            dataDesmama: new DateOnly(2026, 7, 15));
        Assert.True(completo.IsSuccess);
    }

    /// <summary>
    /// Garante que informar o mesmo identificador para pai e mãe é rejeitado.
    /// </summary>
    [Fact]
    public void ValidarGenealogiaECria_ComPaiIgualAMae_DeveRetornarValidation()
    {
        var mesmoId = Guid.NewGuid();
        var resultado = AnimaisValidacoes.ValidarGenealogiaECria(
            paiId: mesmoId,
            maeId: mesmoId,
            nomePaiExterno: null,
            nomeMaeExterno: null,
            linhagemGenetica: null,
            pesoNascimentoKg: null,
            dataNascimento: null,
            pesoDesmamaKg: null,
            dataDesmama: null);

        Assert.True(resultado.IsFailure);
        Assert.Equal(ErrorType.Validation, resultado.Error.Type);
        Assert.Equal("Animais.PaiIgualAMae", resultado.Error.Code);
    }

    /// <summary>
    /// Garante que limites de tamanho de nomes externos e linhagem genética são respeitados.
    /// </summary>
    [Fact]
    public void ValidarGenealogiaECria_ComTextosAcimaDoLimite_DeveRetornarValidation()
    {
        var paiLongo = AnimaisValidacoes.ValidarGenealogiaECria(null, null, new string('P', 121), null, null, null, null, null, null);
        Assert.True(paiLongo.IsFailure);
        Assert.Equal("Animais.NomePaiExternoMuitoLongo", paiLongo.Error.Code);

        var maeLonga = AnimaisValidacoes.ValidarGenealogiaECria(null, null, null, new string('M', 121), null, null, null, null, null);
        Assert.True(maeLonga.IsFailure);
        Assert.Equal("Animais.NomeMaeExternoMuitoLongo", maeLonga.Error.Code);

        var linhagemLonga = AnimaisValidacoes.ValidarGenealogiaECria(null, null, null, null, new string('L', 151), null, null, null, null);
        Assert.True(linhagemLonga.IsFailure);
        Assert.Equal("Animais.LinhagemGeneticaMuitoLonga", linhagemLonga.Error.Code);
    }

    /// <summary>
    /// Garante que pesos de nascimento e desmama menores ou iguais a zero são rejeitados.
    /// </summary>
    /// <param name="pesoInvalido">Peso inválido em quilogramas.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(-2.5)]
    public void ValidarGenealogiaECria_ComPesosInvalidos_DeveRetornarValidation(decimal pesoInvalido)
    {
        var nascInvalido = AnimaisValidacoes.ValidarGenealogiaECria(null, null, null, null, null, pesoInvalido, null, null, null);
        Assert.True(nascInvalido.IsFailure);
        Assert.Equal("Animais.PesoNascimentoInvalido", nascInvalido.Error.Code);

        var desmamaInvalida = AnimaisValidacoes.ValidarGenealogiaECria(null, null, null, null, null, null, null, pesoInvalido, null);
        Assert.True(desmamaInvalida.IsFailure);
        Assert.Equal("Animais.PesoDesmamaInvalido", desmamaInvalida.Error.Code);
    }

    /// <summary>
    /// Garante que data de desmama anterior à data de nascimento é rejeitada.
    /// </summary>
    [Fact]
    public void ValidarGenealogiaECria_ComDataDesmamaAnteriorAoNascimento_DeveRetornarValidation()
    {
        var resultado = AnimaisValidacoes.ValidarGenealogiaECria(
            paiId: null,
            maeId: null,
            nomePaiExterno: null,
            nomeMaeExterno: null,
            linhagemGenetica: null,
            pesoNascimentoKg: 35m,
            dataNascimento: new DateOnly(2026, 6, 1),
            pesoDesmamaKg: 190m,
            dataDesmama: new DateOnly(2026, 5, 31));

        Assert.True(resultado.IsFailure);
        Assert.Equal(ErrorType.Validation, resultado.Error.Type);
        Assert.Equal("Animais.DataDesmamaInvalida", resultado.Error.Code);
    }
}

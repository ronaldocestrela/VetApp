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
}

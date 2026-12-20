using VetApp.Shared.Results;
using Xunit;

namespace VetApp.Tests.Unit.Results;

/// <summary>
/// Testes unitários em xUnit para <see cref="Error"/>, <see cref="Result"/> e <see cref="Result{T}"/>.
/// </summary>
public sealed class ResultXUnitTests
{
    /// <summary>
    /// Garante que <see cref="Result.Success()"/> representa sucesso sem erro.
    /// </summary>
    [Fact]
    public void Success_SemValor_DeveRetornarIsSuccessVerdadeiroEErrorNone()
    {
        var result = Result.Success();

        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Equal(Error.None, result.Error);
    }

    /// <summary>
    /// Garante que <see cref="Result.Failure(Error)"/> representa falha com o erro informado.
    /// </summary>
    [Fact]
    public void Failure_SemValor_DeveRetornarIsFailureVerdadeiroComErroInformado()
    {
        var error = Error.Validation("Animal.NomeObrigatorio", "O nome do animal é obrigatório.");

        var result = Result.Failure(error);

        Assert.False(result.IsSuccess);
        Assert.True(result.IsFailure);
        Assert.Equal(error, result.Error);
    }

    /// <summary>
    /// Garante que não é permitido criar uma falha utilizando <see cref="Error.None"/>.
    /// </summary>
    [Fact]
    public void Failure_ComErrorNone_DeveLancarArgumentException()
    {
        Assert.Throws<ArgumentException>(() => Result.Failure(Error.None));
    }

    /// <summary>
    /// Garante conversão implícita de <see cref="Error"/> para <see cref="Result"/>.
    /// </summary>
    [Fact]
    public void OperadorImplicito_DeErrorParaResult_DeveCriarResultadoDeFalha()
    {
        var error = Error.NotFound("Animal.NaoEncontrado", "Animal não encontrado.");

        Result result = error;

        Assert.True(result.IsFailure);
        Assert.Equal(error, result.Error);
    }

    /// <summary>
    /// Garante que <see cref="Result{T}"/> de sucesso preserva o valor informado.
    /// </summary>
    [Fact]
    public void Success_ComValor_DevePreservarValorEIndicarSucesso()
    {
        var result = Result.Success("Bovino");

        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Equal(Error.None, result.Error);
        Assert.Equal("Bovino", result.Value);
    }

    /// <summary>
    /// Garante que acessar <see cref="Result{T}.Value"/> em resultado com falha lança <see cref="InvalidOperationException"/>.
    /// </summary>
    [Fact]
    public void Value_EmResultadoComFalha_DeveLancarInvalidOperationException()
    {
        var error = Error.Forbidden("Acesso.Negado", "Veterinário não autorizado.");
        var result = Result.Failure<string>(error);

        Assert.True(result.IsFailure);
        Assert.Throws<InvalidOperationException>(() => _ = result.Value);
    }

    /// <summary>
    /// Garante conversões implícitas de valor e de erro para <see cref="Result{T}"/>.
    /// </summary>
    [Fact]
    public void OperadoresImplicitos_ResultGenerico_DevemConverterValorEErroCorretamente()
    {
        Result<int> sucesso = 42;
        Result<int> falha = Error.Conflict("Usuario.Duplicado", "E-mail já cadastrado.");

        Assert.True(sucesso.IsSuccess);
        Assert.Equal(42, sucesso.Value);

        Assert.True(falha.IsFailure);
        Assert.Equal(ErrorType.Conflict, falha.Error.Type);
        Assert.Equal("Usuario.Duplicado", falha.Error.Code);
    }

    /// <summary>
    /// Garante que todas as fábricas estáticas de <see cref="Error"/> atribuem o <see cref="ErrorType"/> esperado.
    /// </summary>
    [Theory]
    [InlineData(ErrorType.Validation)]
    [InlineData(ErrorType.NotFound)]
    [InlineData(ErrorType.Unauthorized)]
    [InlineData(ErrorType.Forbidden)]
    [InlineData(ErrorType.Conflict)]
    [InlineData(ErrorType.Failure)]
    public void ErrorFactories_DevemCriarErroComTipoCorreto(ErrorType expectedType)
    {
        var error = expectedType switch
        {
            ErrorType.Validation => Error.Validation("Cod", "Msg"),
            ErrorType.NotFound => Error.NotFound("Cod", "Msg"),
            ErrorType.Unauthorized => Error.Unauthorized("Cod", "Msg"),
            ErrorType.Forbidden => Error.Forbidden("Cod", "Msg"),
            ErrorType.Conflict => Error.Conflict("Cod", "Msg"),
            ErrorType.Failure => Error.Failure("Cod", "Msg"),
            _ => throw new ArgumentOutOfRangeException(nameof(expectedType))
        };

        Assert.Equal("Cod", error.Code);
        Assert.Equal("Msg", error.Message);
        Assert.Equal(expectedType, error.Type);
    }
}

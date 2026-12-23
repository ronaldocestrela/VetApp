using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using NUnit.Framework;
using VetApp.Api.Extensions;
using VetApp.Shared.Results;

namespace VetApp.Tests.Unit.Results;

/// <summary>
/// Testes unitários em NUnit para o mapeamento HTTP de <see cref="Result"/> e <see cref="Result{T}"/>.
/// </summary>
[TestFixture]
public sealed class ResultHttpExtensionsNUnitTests
{
    /// <summary>
    /// Garante que <see cref="Result.Success()"/> é mapeado para HTTP 204 No Content.
    /// </summary>
    [Test]
    public void ToHttpResult_ResultSemValorSucesso_DeveRetornarNoContent()
    {
        var result = Result.Success();

        var httpResult = result.ToHttpResult();

        Assert.That(httpResult, Is.InstanceOf<NoContent>());
    }

    /// <summary>
    /// Garante que <see cref="Result{T}"/> de sucesso é mapeado para HTTP 200 OK com o valor no corpo.
    /// </summary>
    [Test]
    public void ToHttpResult_ResultComValorSucesso_DeveRetornarOkComValor()
    {
        var result = Result.Success("Equino");

        var httpResult = result.ToHttpResult();

        Assert.That(httpResult, Is.InstanceOf<Ok<string>>());
        var ok = (Ok<string>)httpResult;
        Assert.That(ok.Value, Is.EqualTo("Equino"));
    }

    /// <summary>
    /// Garante que <see cref="ResultHttpExtensions.ToCreatedHttpResult{T}"/> mapeia sucesso para HTTP 201 Created com URI e valor.
    /// </summary>
    [Test]
    public void ToCreatedHttpResult_ResultComValorSucesso_DeveRetornarCreatedComUriEValor()
    {
        var result = Result.Success(new { Id = 10 });

        var httpResult = result.ToCreatedHttpResult("/api/v1/animais/10");

        Assert.That(httpResult, Is.InstanceOf<IStatusCodeHttpResult>());
        var statusResult = (IStatusCodeHttpResult)httpResult;
        Assert.That(statusResult.StatusCode, Is.EqualTo(StatusCodes.Status201Created));

        var valueResult = httpResult as IValueHttpResult;
        Assert.That(valueResult, Is.Not.Null);
        Assert.That(valueResult!.Value, Is.Not.Null);
    }

    /// <summary>
    /// Garante que cada <see cref="ErrorType"/> é convertido para o código HTTP e <c>ProblemDetails</c> corretos.
    /// </summary>
    [TestCase(ErrorType.Validation, StatusCodes.Status400BadRequest)]
    [TestCase(ErrorType.Unauthorized, StatusCodes.Status401Unauthorized)]
    [TestCase(ErrorType.PaymentRequired, StatusCodes.Status402PaymentRequired)]
    [TestCase(ErrorType.Forbidden, StatusCodes.Status403Forbidden)]
    [TestCase(ErrorType.NotFound, StatusCodes.Status404NotFound)]
    [TestCase(ErrorType.Conflict, StatusCodes.Status409Conflict)]
    [TestCase(ErrorType.Failure, StatusCodes.Status500InternalServerError)]
    public void ToHttpResult_Falha_DeveRetornarProblemDetailsComStatusEErroCorretos(
        ErrorType errorType,
        int expectedStatusCode)
    {
        var error = new Error("Teste.Codigo", "Mensagem de erro de negócio.", errorType);
        var result = Result.Failure<string>(error);

        var httpResult = result.ToHttpResult();

        Assert.That(httpResult, Is.InstanceOf<ProblemHttpResult>());
        var problem = (ProblemHttpResult)httpResult;
        Assert.That(problem.StatusCode, Is.EqualTo(expectedStatusCode));
        Assert.That(problem.ProblemDetails.Status, Is.EqualTo(expectedStatusCode));
        Assert.That(problem.ProblemDetails.Detail, Is.EqualTo("Mensagem de erro de negócio."));
        Assert.That(problem.ProblemDetails.Extensions["errorCode"], Is.EqualTo("Teste.Codigo"));
        Assert.That(problem.ProblemDetails.Extensions["errorType"], Is.EqualTo(errorType.ToString()));
    }

    /// <summary>
    /// Garante que <see cref="Result"/> sem valor em falha também retorna <c>ProblemDetails</c>.
    /// </summary>
    [Test]
    public void ToHttpResult_ResultSemValorFalha_DeveRetornarProblemDetails()
    {
        var result = Result.Failure(Error.NotFound("Recurso.NaoEncontrado", "Registro não localizado."));

        var httpResult = result.ToHttpResult();

        Assert.That(httpResult, Is.InstanceOf<ProblemHttpResult>());
        var problem = (ProblemHttpResult)httpResult;
        Assert.That(problem.StatusCode, Is.EqualTo(StatusCodes.Status404NotFound));
        Assert.That(problem.ProblemDetails.Extensions["errorCode"], Is.EqualTo("Recurso.NaoEncontrado"));
    }
}

using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using NUnit.Framework;
using VetApp.Api.OpenApi;
using VetApp.Shared.Contracts.Animais;

namespace VetApp.Tests.Unit.OpenApi;

/// <summary>
/// Testes unitários em NUnit para o transformador <see cref="PayloadExamplesSchemaTransformer"/>.
/// </summary>
[TestFixture]
public sealed class PayloadExamplesSchemaTransformerNUnitTests
{
    /// <summary>
    /// Garante que o transformador anexa um objeto JSON de exemplo para contratos conhecidos.
    /// </summary>
    [Test]
    public async Task TransformAsync_ContratoConhecido_DevePreencherExemploJson()
    {
        var transformer = new PayloadExamplesSchemaTransformer();
        var schema = new OpenApiSchema();
        var jsonTypeInfo = JsonTypeInfo.CreateJsonTypeInfo<CriarAnimalRequest>(JsonSerializerOptions.Web);
        var context = new OpenApiSchemaTransformerContext
        {
            DocumentName = "v1",
            JsonTypeInfo = jsonTypeInfo,
            JsonPropertyInfo = null,
            ParameterDescription = null,
            ApplicationServices = null!
        };

        await transformer.TransformAsync(schema, context, CancellationToken.None);

        Assert.That(schema.Examples, Is.Not.Null);
        Assert.That(schema.Examples, Has.Count.EqualTo(1));
        Assert.That(schema.Examples![0]["nome"]?.GetValue<string>(), Is.EqualTo("Trovão"));
    }

    /// <summary>
    /// Garante que tipos não mapeados permanecem sem alteração no schema.
    /// </summary>
    [Test]
    public async Task TransformAsync_TipoDesconhecido_DeveManterExemploNulo()
    {
        var transformer = new PayloadExamplesSchemaTransformer();
        var schema = new OpenApiSchema();
        var jsonTypeInfo = JsonTypeInfo.CreateJsonTypeInfo<string>(JsonSerializerOptions.Web);
        var context = new OpenApiSchemaTransformerContext
        {
            DocumentName = "v1",
            JsonTypeInfo = jsonTypeInfo,
            JsonPropertyInfo = null,
            ParameterDescription = null,
            ApplicationServices = null!
        };

        await transformer.TransformAsync(schema, context, CancellationToken.None);

        Assert.That(schema.Examples, Is.Null.Or.Empty);
    }
}

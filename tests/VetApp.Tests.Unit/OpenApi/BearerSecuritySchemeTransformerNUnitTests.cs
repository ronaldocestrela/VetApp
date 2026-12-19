using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using NUnit.Framework;
using VetApp.Api.OpenApi;

namespace VetApp.Tests.Unit.OpenApi;

/// <summary>
/// Testes unitários em NUnit para o transformador <see cref="BearerSecuritySchemeTransformer"/>.
/// </summary>
[TestFixture]
public sealed class BearerSecuritySchemeTransformerNUnitTests
{
    /// <summary>
    /// Garante que o transformador registra o esquema de autenticação HTTP Bearer JWT no documento OpenAPI.
    /// </summary>
    [Test]
    public async Task TransformAsync_DeveRegistrarEsquemaBearerJwtNoDocumento()
    {
        var transformer = new BearerSecuritySchemeTransformer();
        var document = new OpenApiDocument();
        var context = new OpenApiDocumentTransformerContext
        {
            DocumentName = "v1",
            DescriptionGroups = [],
            ApplicationServices = null!
        };

        await transformer.TransformAsync(document, context, CancellationToken.None);

        Assert.That(document.Components, Is.Not.Null);
        Assert.That(document.Components!.SecuritySchemes, Is.Not.Null);
        Assert.That(document.Components.SecuritySchemes!.ContainsKey("Bearer"), Is.True);

        var scheme = document.Components.SecuritySchemes["Bearer"] as OpenApiSecurityScheme;
        Assert.That(scheme, Is.Not.Null);
        Assert.That(scheme!.Type, Is.EqualTo(SecuritySchemeType.Http));
        Assert.That(scheme.Scheme, Is.EqualTo("bearer"));
        Assert.That(scheme.BearerFormat, Is.EqualTo("JWT"));
    }
}

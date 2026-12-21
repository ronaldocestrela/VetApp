using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using VetApp.Tests.Integration.Infrastructure;
using Xunit;

namespace VetApp.Tests.Integration.Configuration;

/// <summary>
/// Testes de integração para validar o suporte a cabeçalhos de proxy reverso
/// (<c>X-Forwarded-Proto</c> e <c>X-Forwarded-For</c>) utilizados por Caddy e Cloudflare em produção.
/// </summary>
public sealed class ForwardedHeadersIntegrationTests : IClassFixture<VetAppWebApplicationFactory>
{
    private readonly VetAppWebApplicationFactory _factory;

    /// <summary>
    /// Inicializa os testes de cabeçalhos encaminhados com a fábrica de integração do VetApp.
    /// </summary>
    /// <param name="factory">Fábrica isolada da aplicação ASP.NET Core.</param>
    public ForwardedHeadersIntegrationTests(VetAppWebApplicationFactory factory)
    {
        _factory = factory;
    }

    /// <summary>
    /// Garante que o pipeline da API registre <see cref="ForwardedHeadersOptions"/> habilitando
    /// <see cref="ForwardedHeaders.XForwardedFor"/> e <see cref="ForwardedHeaders.XForwardedProto"/>
    /// para operação correta atrás do Caddy e da Cloudflare.
    /// </summary>
    [Fact]
    public void ServicosDaApi_DevemConfigurarForwardedHeadersParaProxyReverso()
    {
        var options = _factory.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

        Assert.True(options.ForwardedHeaders.HasFlag(ForwardedHeaders.XForwardedFor));
        Assert.True(options.ForwardedHeaders.HasFlag(ForwardedHeaders.XForwardedProto));
        Assert.Empty(options.KnownProxies);
        Assert.Empty(options.KnownIPNetworks);
    }

    /// <summary>
    /// Garante que uma requisição HTTP interna vinda do proxy reverso com <c>X-Forwarded-Proto: https</c>
    /// seja tratada sem redirecionamento (307/308), retornando <c>200 OK</c> no endpoint de saúde.
    /// </summary>
    [Fact]
    public async Task HealthEndpoint_ComCabecalhoXForwardedProtoHttps_NaoDeveRedirecionar()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            AllowAutoRedirect = false
        });

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/health");
        request.Headers.Add("X-Forwarded-Proto", "https");
        request.Headers.Add("X-Forwarded-For", "203.0.113.42");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}

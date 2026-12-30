using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using VetApp.Api.Configuration;
using VetApp.Client.Auth;
using VetApp.Client.Services;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;
using Xunit;

namespace VetApp.Tests.Unit.Identidade;

/// <summary>
/// Testes unitários em xUnit para <see cref="TrialStatusMiddleware"/> e <see cref="AuthorizationMessageHandler"/>
/// no fluxo de bloqueio gracioso de escrita após expiração do período de teste gratuito de 14 dias.
/// </summary>
public sealed class TrialMiddlewareEOfflineXUnitTests
{
    /// <summary>
    /// Garante que o middleware bloqueia operações de escrita (<c>POST</c>, <c>PUT</c>, <c>PATCH</c>, <c>DELETE</c>),
    /// incluindo rotas de escrita de perfil em <c>/api/v1/auth/veterinario/*</c>, retornando HTTP <c>402</c> e <c>TRIAL_EXPIRED</c>.
    /// </summary>
    [Theory]
    [InlineData("POST", "/api/v1/animais")]
    [InlineData("PUT", "/api/v1/animais/11111111-1111-1111-1111-111111111111")]
    [InlineData("PATCH", "/api/v1/acessos/11111111-1111-1111-1111-111111111111/permissao")]
    [InlineData("DELETE", "/api/v1/agenda/visitas/11111111-1111-1111-1111-111111111111")]
    [InlineData("PUT", "/api/v1/auth/veterinario/pix")]
    [InlineData("PUT", "/api/v1/auth/veterinario/assinatura")]
    [InlineData("DELETE", "/api/v1/auth/veterinario/assinatura")]
    public async Task TrialStatusMiddleware_QuandoTrialExpirado_DeveBloquearEscritasCom402(string metodo, string caminho)
    {
        var proximoChamado = false;
        var middleware = new TrialStatusMiddleware(_ =>
        {
            proximoChamado = true;
            return Task.CompletedTask;
        });

        var context = CriarHttpContextAutenticado(metodo, caminho, Guid.NewGuid());
        var api = new FakeIdentidadeModuleApi(StatusPlano.Expirado);

        await middleware.InvokeAsync(context, api);

        Assert.False(proximoChamado);
        Assert.Equal(StatusCodes.Status402PaymentRequired, context.Response.StatusCode);

        context.Response.Body.Position = 0;
        using var doc = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal("TRIAL_EXPIRED", doc.RootElement.GetProperty("errorCode").GetString());
        Assert.Equal("PaymentRequired", doc.RootElement.GetProperty("errorType").GetString());
    }

    /// <summary>
    /// Garante que consultas <c>GET</c> e rotas públicas de autenticação/saúde permanecem liberadas mesmo com trial expirado.
    /// </summary>
    [Theory]
    [InlineData("GET", "/api/v1/animais")]
    [InlineData("GET", "/api/v1/auth/me")]
    [InlineData("GET", "/api/v1/documentos-clinicos/11111111-1111-1111-1111-111111111111/pdf")]
    [InlineData("POST", "/api/v1/auth/login")]
    [InlineData("POST", "/api/v1/auth/registrar-proprietario")]
    [InlineData("POST", "/api/v1/auth/registrar-veterinario")]
    [InlineData("POST", "/health")]
    public async Task TrialStatusMiddleware_QuandoLeituraOuRotaIsenta_DevePermitirMesmoExpirado(string metodo, string caminho)
    {
        var proximoChamado = false;
        var middleware = new TrialStatusMiddleware(_ =>
        {
            proximoChamado = true;
            return Task.CompletedTask;
        });

        var context = CriarHttpContextAutenticado(metodo, caminho, Guid.NewGuid());
        var api = new FakeIdentidadeModuleApi(StatusPlano.Expirado);

        await middleware.InvokeAsync(context, api);

        Assert.True(proximoChamado);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    /// <summary>
    /// Garante que usuários com trial vigente ou plano ativo podem executar operações de escrita normalmente.
    /// </summary>
    [Theory]
    [InlineData(StatusPlano.Trial)]
    [InlineData(StatusPlano.Ativo)]
    public async Task TrialStatusMiddleware_QuandoTrialVigenteOuPlanoAtivo_DevePermitirEscrita(StatusPlano status)
    {
        var proximoChamado = false;
        var middleware = new TrialStatusMiddleware(_ =>
        {
            proximoChamado = true;
            return Task.CompletedTask;
        });

        var context = CriarHttpContextAutenticado("POST", "/api/v1/animais", Guid.NewGuid());
        var api = new FakeIdentidadeModuleApi(status);

        await middleware.InvokeAsync(context, api);

        Assert.True(proximoChamado);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    /// <summary>
    /// Garante que <see cref="AuthorizationMessageHandler"/> redireciona para <c>/plano-expirado</c> ao receber HTTP <c>402</c>
    /// e evita redirecionamento redundante quando o usuário já está em <c>/plano-expirado</c>.
    /// </summary>
    [Fact]
    public async Task AuthorizationMessageHandler_QuandoRecebe402_DeveRedirecionarParaPlanoExpiradoSemLoop()
    {
        var nav = new FakeNavigationManager("https://vetporte.local/meus-animais");
        var handler = new AuthorizationMessageHandler(new EmptyLocalStorageService(), nav)
        {
            InnerHandler = new StubStatusHttpMessageHandler(HttpStatusCode.PaymentRequired)
        };

        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://vetporte.local/") };
        var response1 = await client.PostAsync("api/v1/animais", new StringContent("{}"));

        Assert.Equal(HttpStatusCode.PaymentRequired, response1.StatusCode);
        Assert.Single(nav.NavigatedUris);
        Assert.Equal("/plano-expirado", nav.NavigatedUris[0]);

        // Segunda chamada já estando na página /plano-expirado não deve disparar novo NavigateTo.
        var response2 = await client.PostAsync("api/v1/animais", new StringContent("{}"));
        Assert.Equal(HttpStatusCode.PaymentRequired, response2.StatusCode);
        Assert.Single(nav.NavigatedUris);
    }

    private static DefaultHttpContext CriarHttpContextAutenticado(string metodo, string caminho, Guid userId)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = metodo;
        context.Request.Path = caminho;
        context.Response.Body = new MemoryStream();
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, userId.ToString())
        ], authenticationType: "Bearer"));
        return context;
    }

    private sealed class FakeIdentidadeModuleApi(StatusPlano status) : IIdentidadeModuleApi
    {
        public Task<Result<UsuarioResumoDto>> ObterResumoUsuarioAsync(Guid userId, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Result<IReadOnlyDictionary<Guid, UsuarioResumoDto>>> ObterResumosUsuariosAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Result<ProprietarioPendenteDto>> ObterOuCriarProprietarioPendenteAsync(Guid veterinarioId, ProprietarioPendenteRequest request, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Result<ProprietarioPendenteDto>> ValidarProprietarioPendenteAsync(Guid proprietarioId, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Result<IReadOnlyList<ProprietarioPendenteDto>>> ListarProprietariosPendentesPorVeterinarioAsync(Guid veterinarioId, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Result<IReadOnlyList<VeterinarioBuscaDto>>> BuscarVeterinariosAsync(string termo, int limite = 10, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Result<UsuarioResumoDto>> ObterProprietarioPorEmailOuTelefoneAsync(string identificador, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Result<string?>> ObterAssinaturaStorageKeyAsync(Guid veterinarioId, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Result<DadosPixVeterinarioDto?>> ObterDadosPixVeterinarioAsync(Guid veterinarioId, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<Result<StatusPlano>> ObterStatusPlanoEfetivoAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(status));
    }

    private sealed class EmptyLocalStorageService : ILocalStorageService
    {
        public ValueTask<string?> GetItemAsync(string key, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<string?>(null);

        public ValueTask SetItemAsync(string key, string value, CancellationToken cancellationToken = default) =>
            ValueTask.CompletedTask;

        public ValueTask RemoveItemAsync(string key, CancellationToken cancellationToken = default) =>
            ValueTask.CompletedTask;
    }

    private sealed class StubStatusHttpMessageHandler(HttpStatusCode statusCode) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(statusCode));
    }

    private sealed class FakeNavigationManager : NavigationManager
    {
        public List<string> NavigatedUris { get; } = [];

        public FakeNavigationManager(string initialUri)
        {
            Initialize("https://vetporte.local/", initialUri);
        }

        protected override void NavigateToCore(string uri, NavigationOptions options)
        {
            NavigatedUris.Add(uri);
            Uri = ToAbsoluteUri(uri).ToString();
        }
    }
}

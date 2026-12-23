using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using VetApp.Api.Extensions;
using VetApp.Modules.Vacinacao.Services;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Vacinacao;

namespace VetApp.Api.Endpoints;

/// <summary>
/// Define os endpoints de gestão sanitária e medicamentosa do módulo <c>Vacinacao</c>:
/// cartão de vacinas/vermífugos, medicamentos, carências ativas, rodízio de antiparasitários e calendário profilático regional.
/// </summary>
public static class VacinacaoEndpoints
{
    /// <summary>
    /// Mapeia todas as rotas do módulo <c>Vacinacao</c>.
    /// </summary>
    /// <param name="app">Construtor de rotas da aplicação ASP.NET Core.</param>
    /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
    public static IEndpointRouteBuilder MapVacinacaoEndpoints(this IEndpointRouteBuilder app)
    {
        var vacinasGroup = app
            .MapGroup("/api/v1/animais/{animalId:guid}/vacinas")
            .WithTags("Vacinação")
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario));

        vacinasGroup.MapPost("/", RegistrarVacinaAsync)
            .WithName("RegistrarVacina")
            .WithSummary("Registra uma aplicação de vacina, vermífugo ou carrapaticida para o animal.")
            .WithDescription("Valida acesso ao animal (proprietário dono ou veterinário com edição total), calcula datas de liberação de carência e persiste o registro sanitário.")
            .Produces<RegistroVacinaDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        vacinasGroup.MapGet("/", ListarVacinasAsync)
            .WithName("ListarVacinas")
            .WithSummary("Lista o cartão de vacinação, vermifugação e carrapaticidas do animal.")
            .WithDescription("Retorna o histórico ordenado por DataAplicacao decrescente com status sanitário e indicadores de carência.")
            .Produces<IReadOnlyList<RegistroVacinaDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        vacinasGroup.MapPut("/{id:guid}", AtualizarVacinaAsync)
            .WithName("AtualizarVacina")
            .WithSummary("Atualiza um registro existente de vacina, vermífugo ou carrapaticida.")
            .WithDescription("Permitido ao proprietário dono do animal ou ao autor do lançamento sanitário.")
            .Produces<RegistroVacinaDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        vacinasGroup.MapDelete("/{id:guid}", ExcluirVacinaAsync)
            .WithName("ExcluirVacina")
            .WithSummary("Remove um registro de vacina, vermífugo ou carrapaticida do cartão do animal.")
            .WithDescription("Permitido ao proprietário dono do animal ou ao autor do lançamento sanitário.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        var animalSanitarioGroup = app
            .MapGroup("/api/v1/animais/{animalId:guid}")
            .WithTags("Vacinação")
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario));

        animalSanitarioGroup.MapGet("/carencias-ativas", ObterCarenciasAtivasAsync)
            .WithName("ObterCarenciasAtivas")
            .WithSummary("Lista os períodos de carência (carne e leite) atualmente vigentes para o animal.")
            .WithDescription("Consolida aplicações de vacinas/vermífugos e medicamentos cuja data de liberação ainda é futura.")
            .Produces<IReadOnlyList<CarenciaAtivaDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        animalSanitarioGroup.MapPost("/medicamentos", RegistrarMedicamentoAsync)
            .WithName("RegistrarAplicacaoMedicamento")
            .WithSummary("Registra uma aplicação de medicamento (antibiótico, anti-inflamatório ou antiparasitário) com carência.")
            .WithDescription("Calcula automaticamente as datas de liberação para abate (carne) e ordenha (leite).")
            .Produces<RegistroAplicacaoMedicamentoDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        animalSanitarioGroup.MapGet("/medicamentos", ListarMedicamentosAsync)
            .WithName("ListarAplicacoesMedicamentos")
            .WithSummary("Lista o histórico de aplicações de medicamentos de um animal.")
            .WithDescription("Retorna as aplicações ordenadas por DataAplicacao decrescente com flags de carência ativa.")
            .Produces<IReadOnlyList<RegistroAplicacaoMedicamentoDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        animalSanitarioGroup.MapDelete("/medicamentos/{id:guid}", ExcluirMedicamentoAsync)
            .WithName("ExcluirAplicacaoMedicamento")
            .WithSummary("Remove um registro de aplicação de medicamento do animal.")
            .WithDescription("Permitido ao proprietário dono do animal ou ao autor do lançamento.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        animalSanitarioGroup.MapGet("/rodizio-antiparasitarios", ObterRodizioAntiparasitariosAsync)
            .WithName("ObterRodizioAntiparasitarios")
            .WithSummary("Analisa o histórico antiparasitário recente e sugere rotação de grupos químicos.")
            .WithDescription("Detecta uso consecutivo do mesmo grupo químico (risco de resistência parasitária) e recomenda grupos alternativos.")
            .Produces<RodizioAntiparasitarioDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        var calendarioGroup = app
            .MapGroup("/api/v1/vacinacao")
            .WithTags("Vacinação")
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario));

        calendarioGroup.MapGet("/calendario-regional", ObterCalendarioRegionalAsync)
            .WithName("ObterCalendarioProfilaticoRegional")
            .WithSummary("Retorna o calendário profilático regional cruzado com a UF, espécies e idades do rebanho.")
            .WithDescription("Classifica cada campanha aplicável como Pendente, EmAndamento ou Cumprida e lista os animais elegíveis pendentes.")
            .Produces<CalendarioRegionalResponseDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden);

        calendarioGroup.MapGet("/principios-ativos", ListarPrincipiosAtivosAsync)
            .WithName("ListarPrincipiosAtivosAntiparasitarios")
            .WithSummary("Lista o catálogo de princípios ativos antiparasitários vinculados aos seus grupos químicos.")
            .WithDescription("Suporta busca parcial tolerante a acentos por termo e filtragem opcional por grupo químico para autocomplete e rodízio.")
            .Produces<IReadOnlyList<PrincipioAtivoCatalogoDto>>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static async Task<IResult> RegistrarVacinaAsync(
        Guid animalId,
        [FromBody] CriarRegistroVacinaRequest request,
        ClaimsPrincipal user,
        IVacinacaoService vacinacaoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await vacinacaoService.RegistrarAsync(
            animalId,
            usuario.Value.UserId,
            usuario.Value.Role,
            request,
            cancellationToken);

        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/animais/{animalId}/vacinas/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> ListarVacinasAsync(
        Guid animalId,
        ClaimsPrincipal user,
        IVacinacaoService vacinacaoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await vacinacaoService.ListarPorAnimalAsync(
            animalId,
            usuario.Value.UserId,
            usuario.Value.Role,
            cancellationToken);

        return result.ToHttpResult();
    }

    private static async Task<IResult> AtualizarVacinaAsync(
        Guid animalId,
        Guid id,
        [FromBody] AtualizarRegistroVacinaRequest request,
        ClaimsPrincipal user,
        IVacinacaoService vacinacaoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await vacinacaoService.AtualizarAsync(
            animalId,
            id,
            usuario.Value.UserId,
            usuario.Value.Role,
            request,
            cancellationToken);

        return result.ToHttpResult();
    }

    private static async Task<IResult> ExcluirVacinaAsync(
        Guid animalId,
        Guid id,
        ClaimsPrincipal user,
        IVacinacaoService vacinacaoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await vacinacaoService.ExcluirAsync(
            animalId,
            id,
            usuario.Value.UserId,
            usuario.Value.Role,
            cancellationToken);

        return result.ToHttpResult();
    }

    private static async Task<IResult> ObterCarenciasAtivasAsync(
        Guid animalId,
        ClaimsPrincipal user,
        IVacinacaoService vacinacaoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await vacinacaoService.ObterCarenciasAtivasAsync(
            animalId,
            usuario.Value.UserId,
            usuario.Value.Role,
            cancellationToken);

        return result.ToHttpResult();
    }

    private static async Task<IResult> RegistrarMedicamentoAsync(
        Guid animalId,
        [FromBody] CriarAplicacaoMedicamentoRequest request,
        ClaimsPrincipal user,
        IVacinacaoService vacinacaoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await vacinacaoService.RegistrarMedicamentoAsync(
            animalId,
            usuario.Value.UserId,
            usuario.Value.Role,
            request,
            cancellationToken);

        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/animais/{animalId}/medicamentos/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> ListarMedicamentosAsync(
        Guid animalId,
        ClaimsPrincipal user,
        IVacinacaoService vacinacaoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await vacinacaoService.ListarMedicamentosPorAnimalAsync(
            animalId,
            usuario.Value.UserId,
            usuario.Value.Role,
            cancellationToken);

        return result.ToHttpResult();
    }

    private static async Task<IResult> ExcluirMedicamentoAsync(
        Guid animalId,
        Guid id,
        ClaimsPrincipal user,
        IVacinacaoService vacinacaoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await vacinacaoService.ExcluirMedicamentoAsync(
            animalId,
            id,
            usuario.Value.UserId,
            usuario.Value.Role,
            cancellationToken);

        return result.ToHttpResult();
    }

    private static async Task<IResult> ObterRodizioAntiparasitariosAsync(
        Guid animalId,
        ClaimsPrincipal user,
        IVacinacaoService vacinacaoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await vacinacaoService.ObterRodizioAntiparasitariosAsync(
            animalId,
            usuario.Value.UserId,
            usuario.Value.Role,
            cancellationToken);

        return result.ToHttpResult();
    }

    private static async Task<IResult> ObterCalendarioRegionalAsync(
        [FromQuery] string? uf,
        [FromQuery] int? ano,
        [FromQuery] Guid? proprietarioId,
        ClaimsPrincipal user,
        IVacinacaoService vacinacaoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await vacinacaoService.ObterCalendarioRegionalAsync(
            usuario.Value.UserId,
            usuario.Value.Role,
            uf,
            ano,
            proprietarioId,
            cancellationToken);

        return result.ToHttpResult();
    }

    private static async Task<IResult> ListarPrincipiosAtivosAsync(
        [FromQuery] string? termo,
        [FromQuery] GrupoQuimicoAntiparasitario? grupoQuimico,
        IVacinacaoService vacinacaoService,
        CancellationToken cancellationToken)
    {
        var result = await vacinacaoService.ListarPrincipiosAtivosAsync(termo, grupoQuimico, cancellationToken);
        return result.ToHttpResult();
    }
}

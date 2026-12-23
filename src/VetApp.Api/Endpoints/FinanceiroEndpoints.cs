using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using VetApp.Api.Extensions;
using VetApp.Modules.Financeiro.Services;
using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.Contracts.Identidade;

namespace VetApp.Api.Endpoints;

/// <summary>
/// Define os endpoints do módulo <c>Financeiro</c> em <c>/api/v1/financeiro</c> (custos por propriedade/animal/lote e resumo financeiro de visita).
/// </summary>
public static class FinanceiroEndpoints
{
    /// <summary>
    /// Mapeia as rotas do módulo <c>Financeiro</c> em <c>/api/v1/financeiro</c>.
    /// </summary>
    /// <param name="app">Construtor de rotas da aplicação ASP.NET Core.</param>
    /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
    public static IEndpointRouteBuilder MapFinanceiroEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/v1/financeiro")
            .WithTags("Financeiro");

        group.MapPost("/lancamentos", CriarLancamentoAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario))
            .WithName("CriarLancamentoCusto")
            .WithSummary("Registra um novo lançamento de custo operacional (por propriedade, animal ou lote com rateio).")
            .WithDescription("Cria um lançamento financeiro associado à propriedade, opcionalmente vinculado a um animal ou lote com rateio automático por cabeça.")
            .Produces<LancamentoCustoDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status402PaymentRequired)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden);

        group.MapGet("/lancamentos", ListarLancamentosAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario))
            .WithName("ListarLancamentosCusto")
            .WithSummary("Lista os lançamentos de custo da propriedade com filtros opcionais.")
            .WithDescription("Retorna todos os lançamentos financeiros da propriedade ordenados por data, filtráveis por período, animal, lote e categoria.")
            .Produces<IReadOnlyList<LancamentoCustoDto>>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest);

        group.MapPut("/lancamentos/{id:guid}", AtualizarLancamentoAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario))
            .WithName("AtualizarLancamentoCusto")
            .WithSummary("Atualiza um lançamento de custo existente da propriedade.")
            .WithDescription("Altera descrição, categoria, valor, data ou vínculo de animal/lote de um lançamento pertencente ao proprietário autenticado.")
            .Produces<LancamentoCustoDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapDelete("/lancamentos/{id:guid}", ExcluirLancamentoAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario))
            .WithName("ExcluirLancamentoCusto")
            .WithSummary("Exclui um lançamento de custo da propriedade.")
            .WithDescription("Remove permanentemente um lançamento financeiro pertencente ao proprietário autenticado.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/custo-animal/{animalId:guid}", ObterCustoAnimalAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("ObterCustoAnimal")
            .WithSummary("Calcula o custo consolidado de um animal (lançamentos diretos + parcelas rateadas de lotes ativos).")
            .WithDescription("Soma lançamentos vinculados diretamente ao animal com a fração rateada de cada lote ativo onde o animal está alocado.")
            .Produces<CustoAnimalResumoDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/resumo-propriedade", ObterResumoPropriedadeAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario))
            .WithName("ObterResumoPropriedadeFinanceiro")
            .WithSummary("Consolida o resumo financeiro da propriedade por categoria e período.")
            .WithDescription("Agrega o total gasto no período, a distribuição por categoria de custo e a listagem detalhada dos lançamentos.")
            .Produces<ResumoPropriedadeFinanceiroDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest);

        group.MapPut("/visitas/{atendimentoId:guid}", SalvarResumoVisitaAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("SalvarResumoFinanceiroVisita")
            .WithSummary("Salva ou atualiza o resumo financeiro (honorários, medicações, deslocamento, desconto e Pix no PDF) de um atendimento clínico.")
            .WithDescription("Calcula o valor líquido total da visita e opcionalmente habilita a impressão da seção financeira com QR Code Pix no PDF da ficha clínica.")
            .Produces<ResumoFinanceiroVisitaDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden);

        group.MapGet("/visitas/{atendimentoId:guid}", ObterResumoVisitaAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("ObterResumoFinanceiroVisita")
            .WithSummary("Obtém o resumo financeiro e payload Pix de um atendimento clínico.")
            .WithDescription("Retorna os valores detalhados da visita clínica e o payload BR Code Pix Copia e Cola quando configurado pelo veterinário.")
            .Produces<ResumoFinanceiroVisitaDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> CriarLancamentoAsync(
        ClaimsPrincipal user,
        CriarLancamentoCustoRequest request,
        IFinanceiroService service,
        CancellationToken cancellationToken)
    {
        if (!user.TryObterUsuarioId(out var proprietarioId))
        {
            return Results.Unauthorized();
        }

        var result = await service.CriarLancamentoAsync(proprietarioId, request, cancellationToken);
        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/financeiro/lancamentos/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> ListarLancamentosAsync(
        ClaimsPrincipal user,
        DateOnly? inicio,
        DateOnly? fim,
        Guid? animalId,
        Guid? loteId,
        CategoriaCusto? categoria,
        IFinanceiroService service,
        CancellationToken cancellationToken)
    {
        if (!user.TryObterUsuarioId(out var proprietarioId))
        {
            return Results.Unauthorized();
        }

        var result = await service.ListarLancamentosAsync(
            proprietarioId, inicio, fim, animalId, loteId, categoria, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> AtualizarLancamentoAsync(
        Guid id,
        ClaimsPrincipal user,
        AtualizarLancamentoCustoRequest request,
        IFinanceiroService service,
        CancellationToken cancellationToken)
    {
        if (!user.TryObterUsuarioId(out var proprietarioId))
        {
            return Results.Unauthorized();
        }

        var result = await service.AtualizarLancamentoAsync(proprietarioId, id, request, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ExcluirLancamentoAsync(
        Guid id,
        ClaimsPrincipal user,
        IFinanceiroService service,
        CancellationToken cancellationToken)
    {
        if (!user.TryObterUsuarioId(out var proprietarioId))
        {
            return Results.Unauthorized();
        }

        var result = await service.ExcluirLancamentoAsync(proprietarioId, id, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ObterCustoAnimalAsync(
        Guid animalId,
        ClaimsPrincipal user,
        IFinanceiroService service,
        CancellationToken cancellationToken)
    {
        if (!user.TryObterUsuarioId(out var userId))
        {
            return Results.Unauthorized();
        }

        var isVeterinario = user.IsInRole(VetAppRoles.Veterinario);
        var result = await service.ObterCustoAnimalAsync(userId, isVeterinario, animalId, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ObterResumoPropriedadeAsync(
        ClaimsPrincipal user,
        DateOnly? inicio,
        DateOnly? fim,
        IFinanceiroService service,
        CancellationToken cancellationToken)
    {
        if (!user.TryObterUsuarioId(out var proprietarioId))
        {
            return Results.Unauthorized();
        }

        var result = await service.ObterResumoPropriedadeAsync(proprietarioId, inicio, fim, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> SalvarResumoVisitaAsync(
        Guid atendimentoId,
        ClaimsPrincipal user,
        SalvarResumoFinanceiroVisitaRequest request,
        IFinanceiroService service,
        CancellationToken cancellationToken)
    {
        if (!user.TryObterUsuarioId(out var veterinarioId))
        {
            return Results.Unauthorized();
        }

        var result = await service.SalvarResumoVisitaAsync(veterinarioId, atendimentoId, request, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ObterResumoVisitaAsync(
        Guid atendimentoId,
        ClaimsPrincipal user,
        IFinanceiroService service,
        CancellationToken cancellationToken)
    {
        if (!user.TryObterUsuarioId(out var userId))
        {
            return Results.Unauthorized();
        }

        var isVeterinario = user.IsInRole(VetAppRoles.Veterinario);
        var result = await service.ObterResumoVisitaAsync(userId, isVeterinario, atendimentoId, cancellationToken);
        return result.ToHttpResult();
    }
}

using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using VetApp.Api.Extensions;
using VetApp.Modules.Manejo.Services;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Manejo;

namespace VetApp.Api.Endpoints;

/// <summary>
/// Define os endpoints do módulo <c>Manejo</c>: gestão de lotes/piquetes, ações de manejo coletivo
/// (vacinação, vermifugação e pesagem em lote) e histórico de pesagens com curva de GMD.
/// </summary>
public static class ManejoEndpoints
{
    /// <summary>
    /// Mapeia todas as rotas de lotes, manejo coletivo e pesagens/GMD na API.
    /// </summary>
    /// <param name="app">Construtor de rotas da aplicação ASP.NET Core.</param>
    /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
    public static IEndpointRouteBuilder MapManejoEndpoints(this IEndpointRouteBuilder app)
    {
        var lotesGroup = app
            .MapGroup("/api/v1/lotes")
            .WithTags("Manejo");

        var lotesProprietario = lotesGroup
            .MapGroup(string.Empty)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario));

        var lotesCompartilhado = lotesGroup
            .MapGroup(string.Empty)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario));

        lotesProprietario.MapPost("/", CriarLoteAsync)
            .WithName("CriarLote")
            .WithSummary("Cria um novo lote ou piquete para o proprietário autenticado.")
            .WithDescription("Permite organizar o rebanho em lotes/piquetes para ações de manejo coletivo.")
            .Produces<LoteDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        lotesCompartilhado.MapGet("/", ListarLotesAsync)
            .WithName("ListarLotes")
            .WithSummary("Lista os lotes ativos acessíveis pelo usuário autenticado.")
            .WithDescription("Proprietários veem todos os seus lotes ativos; veterinários veem lotes que contenham animais autorizados.")
            .Produces<IReadOnlyList<LoteDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        lotesCompartilhado.MapGet("/{id:guid}", ObterDetalheLoteAsync)
            .WithName("ObterDetalheLote")
            .WithSummary("Obtém os detalhes de um lote, seus animais ativos e as últimas operações de manejo.")
            .WithDescription("Retorna metadados do lote, lista de animais ativos e histórico recente de operações coletivas.")
            .Produces<LoteDetalheDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        lotesProprietario.MapPut("/{id:guid}", AtualizarLoteAsync)
            .WithName("AtualizarLote")
            .WithSummary("Atualiza nome, piquete, espécie predominante e observações de um lote.")
            .WithDescription("Permitido exclusivamente ao proprietário dono do lote.")
            .Produces<LoteDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        lotesProprietario.MapDelete("/{id:guid}", InativarLoteAsync)
            .WithName("InativarLote")
            .WithSummary("Inativa um lote e encerra os vínculos ativos de animais nele.")
            .WithDescription("Realiza soft delete do lote preservando o histórico de movimentações e operações.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        lotesProprietario.MapPost("/{id:guid}/animais", AdicionarAnimaisAsync)
            .WithName("AdicionarAnimaisLote")
            .WithSummary("Adiciona um ou mais animais em massa ao lote informado.")
            .WithDescription("Encerra automaticamente qualquer vínculo ativo anterior dos animais em outros lotes (regra de 1 lote ativo por vez).")
            .Produces<ResultadoMovimentacaoLoteDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        lotesProprietario.MapDelete("/{id:guid}/animais/{animalId:guid}", RemoverAnimalAsync)
            .WithName("RemoverAnimalLote")
            .WithSummary("Remove um animal do lote encerrando seu vínculo ativo.")
            .WithDescription("Define DataSaidaUtc preservando o histórico de permanência do animal no lote.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        lotesProprietario.MapPost("/{id:guid}/transferir", TransferirAnimaisAsync)
            .WithName("TransferirAnimaisLote")
            .WithSummary("Transfere animais em massa do lote de origem para outro lote ativo do mesmo proprietário.")
            .WithDescription("Encerra os vínculos no lote de origem e cria novos vínculos ativos no lote de destino em uma única transação.")
            .Produces<ResultadoMovimentacaoLoteDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        lotesCompartilhado.MapPost("/{id:guid}/aplicar-sanitario", AplicarSanitarioLoteAsync)
            .WithName("AplicarSanitarioLote")
            .WithSummary("Executa vacinação, vermifugação ou aplicação de carrapaticida em lote.")
            .WithDescription("Cria registros sanitários individuais no módulo Vacinacao via DI (incluindo carência e princípio ativo) e registra a operação coletiva.")
            .Produces<OperacaoManejoLoteDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        lotesCompartilhado.MapPost("/{id:guid}/registrar-pesagens", RegistrarPesagensLoteAsync)
            .WithName("RegistrarPesagensLote")
            .WithSummary("Registra pesagens em lote (individuais por animal ou por peso médio estimado).")
            .WithDescription("Persiste o histórico de pesagens no módulo Manejo e atualiza o peso atual dos animais no módulo Animais via DI.")
            .Produces<OperacaoManejoLoteDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        var pesagensGroup = app
            .MapGroup("/api/v1/animais/{animalId:guid}")
            .WithTags("Pesagens & GMD")
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario));

        pesagensGroup.MapPost("/pesagens", RegistrarPesagemIndividualAsync)
            .WithName("RegistrarPesagemAnimal")
            .WithSummary("Registra uma pesagem individual para o animal com idempotência via ClientRequestId.")
            .WithDescription("Rejeita duplicata na mesma data para o mesmo animal e atualiza o peso atual quando for a pesagem mais recente.")
            .Produces<RegistroPesagemDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        pesagensGroup.MapPut("/pesagens/{id:guid}", AtualizarPesagemAsync)
            .WithName("AtualizarPesagemAnimal")
            .WithSummary("Atualiza peso, data e observações de um registro de pesagem do animal.")
            .WithDescription("Permitido ao proprietário dono do animal ou ao autor do registro com permissão de edição, ressincronizando o peso atual quando necessário.")
            .Produces<RegistroPesagemDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        pesagensGroup.MapDelete("/pesagens/{id:guid}", ExcluirPesagemAsync)
            .WithName("ExcluirPesagemAnimal")
            .WithSummary("Remove um registro de pesagem do animal.")
            .WithDescription("Permitido ao proprietário dono do animal ou ao autor do registro com permissão de edição.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        pesagensGroup.MapGet("/gmd", ObterCurvaGmdAsync)
            .WithName("ObterCurvaGmdAnimal")
            .WithSummary("Retorna a série histórica de pesagens, a curva de GMD e alertas de perda de peso atípica.")
            .WithDescription("Calcula o GMD (kg/dia) em cada intervalo consecutivo e o GMD acumulado do período filtrado.")
            .Produces<CurvaGmdResponseDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> CriarLoteAsync(
        [FromBody] CriarLoteRequest request,
        ClaimsPrincipal user,
        IManejoService manejoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await manejoService.CriarLoteAsync(usuario.Value.UserId, request, cancellationToken);
        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/lotes/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> ListarLotesAsync(
        ClaimsPrincipal user,
        IManejoService manejoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await manejoService.ListarLotesAsync(usuario.Value.UserId, usuario.Value.Role, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ObterDetalheLoteAsync(
        Guid id,
        ClaimsPrincipal user,
        IManejoService manejoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await manejoService.ObterDetalheLoteAsync(id, usuario.Value.UserId, usuario.Value.Role, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> AtualizarLoteAsync(
        Guid id,
        [FromBody] AtualizarLoteRequest request,
        ClaimsPrincipal user,
        IManejoService manejoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await manejoService.AtualizarLoteAsync(id, usuario.Value.UserId, request, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> InativarLoteAsync(
        Guid id,
        ClaimsPrincipal user,
        IManejoService manejoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await manejoService.InativarLoteAsync(id, usuario.Value.UserId, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> AdicionarAnimaisAsync(
        Guid id,
        [FromBody] GerenciarAnimaisLoteRequest request,
        ClaimsPrincipal user,
        IManejoService manejoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await manejoService.AdicionarAnimaisAsync(id, usuario.Value.UserId, request, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> RemoverAnimalAsync(
        Guid id,
        Guid animalId,
        ClaimsPrincipal user,
        IManejoService manejoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await manejoService.RemoverAnimalAsync(id, animalId, usuario.Value.UserId, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> TransferirAnimaisAsync(
        Guid id,
        [FromBody] TransferirAnimaisLoteRequest request,
        ClaimsPrincipal user,
        IManejoService manejoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await manejoService.TransferirAnimaisAsync(id, usuario.Value.UserId, request, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> AplicarSanitarioLoteAsync(
        Guid id,
        [FromBody] AplicarSanitarioLoteRequest request,
        ClaimsPrincipal user,
        IManejoService manejoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await manejoService.AplicarSanitarioLoteAsync(
            id,
            usuario.Value.UserId,
            usuario.Value.Role,
            request,
            cancellationToken);

        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/lotes/{id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> RegistrarPesagensLoteAsync(
        Guid id,
        [FromBody] RegistrarPesagensLoteRequest request,
        ClaimsPrincipal user,
        IManejoService manejoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await manejoService.RegistrarPesagensLoteAsync(
            id,
            usuario.Value.UserId,
            usuario.Value.Role,
            request,
            cancellationToken);

        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/lotes/{id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> RegistrarPesagemIndividualAsync(
        Guid animalId,
        [FromBody] RegistrarPesagemRequest request,
        ClaimsPrincipal user,
        IManejoService manejoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await manejoService.RegistrarPesagemIndividualAsync(
            animalId,
            usuario.Value.UserId,
            usuario.Value.Role,
            request,
            cancellationToken);

        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/animais/{animalId}/pesagens/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> AtualizarPesagemAsync(
        Guid animalId,
        Guid id,
        [FromBody] AtualizarPesagemRequest request,
        ClaimsPrincipal user,
        IManejoService manejoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await manejoService.AtualizarPesagemAsync(
            animalId,
            id,
            usuario.Value.UserId,
            usuario.Value.Role,
            request,
            cancellationToken);

        return result.ToHttpResult();
    }

    private static async Task<IResult> ExcluirPesagemAsync(
        Guid animalId,
        Guid id,
        ClaimsPrincipal user,
        IManejoService manejoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await manejoService.ExcluirPesagemAsync(
            animalId,
            id,
            usuario.Value.UserId,
            usuario.Value.Role,
            cancellationToken);

        return result.ToHttpResult();
    }

    private static async Task<IResult> ObterCurvaGmdAsync(
        Guid animalId,
        [FromQuery] DateOnly? inicio,
        [FromQuery] DateOnly? fim,
        [FromQuery] decimal? limiarPerdaPercentual,
        ClaimsPrincipal user,
        IManejoService manejoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await manejoService.ObterCurvaGmdAsync(
            animalId,
            usuario.Value.UserId,
            usuario.Value.Role,
            inicio,
            fim,
            limiarPerdaPercentual,
            cancellationToken);

        return result.ToHttpResult();
    }
}

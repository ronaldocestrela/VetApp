using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using VetApp.Api.Extensions;
using VetApp.Modules.Animais.Services;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;

namespace VetApp.Api.Endpoints;

/// <summary>
/// Define os endpoints de gestão de animais de grande porte em <c>/api/v1/animais</c>.
/// </summary>
public static class AnimaisEndpoints
{
    /// <summary>
    /// Mapeia o grupo de rotas de animais em <c>/api/v1/animais</c>.
    /// </summary>
    /// <param name="app">Construtor de rotas da aplicação ASP.NET Core.</param>
    /// <returns>O próprio <see cref="IEndpointRouteBuilder"/> para encadeamento.</returns>
    public static IEndpointRouteBuilder MapAnimaisEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app
            .MapGroup("/api/v1/animais")
            .WithTags("Animais");

        group.MapPost("/", CriarAnimalAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario))
            .WithName("CriarAnimal")
            .WithSummary("Cadastra um novo animal para o proprietário autenticado.")
            .WithDescription("Cria um registro ativo no schema animais vinculado ao proprietário autenticado via JWT.")
            .Produces<AnimalDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        group.MapPost("/veterinario", CriarAnimalPeloVeterinarioAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("CriarAnimalPeloVeterinario")
            .WithSummary("Cadastra um novo animal pelo veterinário vinculado a um proprietário pendente.")
            .WithDescription("Pré-cadastra ou reutiliza um proprietário pendente de ativação, cria o animal e concede acesso clínico automático ao veterinário autor.")
            .Produces<AnimalDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        group.MapGet("/proprietarios-pendentes", ListarProprietariosPendentesAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Veterinario))
            .WithName("ListarProprietariosPendentes")
            .WithSummary("Lista os proprietários pré-cadastrados (pendentes) pelo veterinário autenticado.")
            .WithDescription("Permite reutilizar proprietários pendentes ao cadastrar múltiplos animais da mesma propriedade.")
            .Produces<IReadOnlyList<ProprietarioPendenteDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        group.MapPut("/{id:guid}", AtualizarAnimalAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("AtualizarAnimal")
            .WithSummary("Atualiza os dados cadastrais de um animal.")
            .WithDescription("Permite ao proprietário dono atualizar os dados do animal, ou ao veterinário autor enquanto o proprietário estiver com cadastro pendente.")
            .Produces<AnimalDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:guid}", InativarAnimalAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("InativarAnimal")
            .WithSummary("Inativa logicamente (soft delete) um animal.")
            .WithDescription("Marca o animal como inativo. Permitido ao proprietário dono ou ao veterinário autor enquanto o proprietário estiver com cadastro pendente.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/", ListarAnimaisAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario))
            .WithName("ListarAnimais")
            .WithSummary("Lista os animais ativos do proprietário autenticado.")
            .WithDescription("Retorna os animais ativos ordenados por nome, com filtros opcionais por espécie e busca parcial por nome.")
            .Produces<IReadOnlyList<AnimalDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        group.MapGet("/{id:guid}", ObterAnimalPorIdAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("ObterAnimalPorId")
            .WithSummary("Obtém os detalhes de um animal específico.")
            .WithDescription("Acessível pelo proprietário dono do animal ou por um médico veterinário com autorização ativa.")
            .Produces<AnimalDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/buscar-identificador", BuscarPorIdentificadorAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("BuscarAnimalPorIdentificador")
            .WithSummary("Busca animais acessíveis pelo código do brinco visual, chip RFID ou outro identificador físico.")
            .WithDescription("Localiza animais ativos vinculados ao proprietário autenticado ou autorizados ao veterinário por busca parcial no código do identificador físico.")
            .Produces<IReadOnlyList<BuscaAnimalPorIdentificadorDto>>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/{id:guid}/identificadores", ListarIdentificadoresAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("ListarIdentificadoresAnimal")
            .WithSummary("Lista os identificadores físicos ativos vinculados ao animal.")
            .WithDescription("Retorna brincos visuais, chips RFID, marcas a ferro, tatuagens e registros genealógicos ativos do animal autorizado.")
            .Produces<IReadOnlyList<IdentificadorAnimalDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapPost("/{id:guid}/identificadores", AdicionarIdentificadorAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("AdicionarIdentificadorAnimal")
            .WithSummary("Vincula um identificador físico (brinco, chip RFID, marca, tatuagem ou registro) ao animal.")
            .WithDescription("Registra um identificador físico único por propriedade, tipo e código normalizado. Permitido ao proprietário ou veterinário com edição total.")
            .Produces<IdentificadorAnimalDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
            .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        group.MapDelete("/{id:guid}/identificadores/{identificadorId:guid}", InativarIdentificadorAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("InativarIdentificadorAnimal")
            .WithSummary("Inativa um identificador físico vinculado ao animal.")
            .WithDescription("Realiza inativação lógica de um identificador físico. Permitido ao proprietário ou veterinário com edição total.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}/qr-status", VerificarAcessoQrCodeAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("VerificarAcessoQrCodeAnimal")
            .WithSummary("Avalia com segurança o acesso ao QR Code individual (/a/{animalId}) sem vazar dados quando não autorizado.")
            .WithDescription("Retorna AcessoPermitido para dono/vet autorizado, PodeSolicitarAcesso (sem nome do animal) para vet sem acesso e 403 para outro proprietário.")
            .Produces<QrCodeAcessoAnimalDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}/qrcode", GerarEtiquetaQrCodeAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("GerarEtiquetaQrCodeAnimal")
            .WithSummary("Gera a etiqueta imprimível do QR Code individual do animal em PDF (padrão) ou SVG.")
            .WithDescription("Gera etiqueta pronta para impressão em baia/curral contendo QR Code apontando para /a/{animalId}, nome, espécie e identificador principal.")
            .Produces(StatusCodes.Status200OK, contentType: "application/pdf")
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapPost("/{id:guid}/documentos-oficiais", AnexarDocumentoOficialAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .DisableAntiforgery()
            .WithName("AnexarDocumentoSanitarioOficial")
            .WithSummary("Anexa um documento sanitário oficial (Mormo, AIE, Certificado ou GTA) no MinIO.")
            .WithDescription("Recebe multipart/form-data com arquivo PDF ou imagem e metadados do exame/guia, armazenando no MinIO e registrando no schema animais.")
            .Produces<DocumentoSanitarioOficialDto>(StatusCodes.Status201Created)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}/documentos-oficiais", ListarDocumentosOficiaisAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("ListarDocumentosSanitariosOficiais")
            .WithSummary("Lista os documentos sanitários oficiais do animal com status de validade calculado.")
            .WithDescription("Retorna todos os documentos sanitários oficiais do animal ordenados por data de emissão decrescente com classificação Valido, Vencendo ou Vencido.")
            .Produces<IReadOnlyList<DocumentoSanitarioOficialDto>>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}/documentos-oficiais/{documentoId:guid}/download", BaixarDocumentoOficialAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("BaixarDocumentoSanitarioOficial")
            .WithSummary("Realiza download autenticado do arquivo PDF ou imagem de um documento sanitário oficial.")
            .WithDescription("Recupera o binário do documento oficial a partir do storage MinIO após validar permissão de acesso ao animal.")
            .Produces(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:guid}/documentos-oficiais/{documentoId:guid}", ExcluirDocumentoOficialAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("ExcluirDocumentoSanitarioOficial")
            .WithSummary("Remove um documento sanitário oficial do cadastro e do storage MinIO.")
            .WithDescription("Exclui os metadados do documento no banco de dados e remove o objeto correspondente no MinIO.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}/resumo-gta", ObterResumoGtaAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("ObterResumoGtaAnimal")
            .WithSummary("Consolida dados do proprietário, identificadores, exames oficiais válidos e vacinas vigentes para emissão de GTA.")
            .WithDescription("Gera o checklist de trânsito animal (GTA), sinalizando pendências impeditivas como AIE e Mormo ausentes ou vencidos em equinos.")
            .Produces<ResumoGtaAnimalDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}/resumo-gta/pdf", ObterResumoGtaPdfAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("ExportarResumoGtaAnimalPdf")
            .WithSummary("Exporta em PDF o resumo consolidado do animal para conferência e preenchimento da GTA.")
            .WithDescription("Gera um arquivo PDF A4 (QuestPDF) contendo dados da propriedade, identificadores físicos, exames oficiais, vacinas vigentes, carências e pendências de GTA.")
            .Produces(StatusCodes.Status200OK, contentType: "application/pdf")
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        group.MapGet("/{id:guid}/pedigree", ObterPedigreeAsync)
            .RequireAuthorization(policy => policy.RequireRole(VetAppRoles.Proprietario, VetAppRoles.Veterinario))
            .WithName("ObterPedigreeAnimal")
            .WithSummary("Obtém a árvore genealógica multi-geracional (pedigree) e o desempenho da prole do animal.")
            .WithDescription("Retorna nós recursivos de ancestrais (cadastrados e externos) até a profundidade solicitada (1 a 5) e a lista de crias com ganho nascimento-desmama.")
            .Produces<PedigreeAnimalDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status403Forbidden)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> CriarAnimalAsync(
        [FromBody] CriarAnimalRequest request,
        ClaimsPrincipal user,
        IAnimaisService animaisService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await animaisService.CriarAnimalAsync(usuario.Value.UserId, request, cancellationToken);
        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/animais/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> CriarAnimalPeloVeterinarioAsync(
        [FromBody] CriarAnimalPeloVeterinarioRequest request,
        ClaimsPrincipal user,
        IAnimaisService animaisService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await animaisService.CriarAnimalPeloVeterinarioAsync(usuario.Value.UserId, request, cancellationToken);
        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/animais/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> ListarProprietariosPendentesAsync(
        ClaimsPrincipal user,
        IIdentidadeModuleApi identidadeModuleApi,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await identidadeModuleApi.ListarProprietariosPendentesPorVeterinarioAsync(
            usuario.Value.UserId,
            cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> AtualizarAnimalAsync(
        Guid id,
        [FromBody] AtualizarAnimalRequest request,
        ClaimsPrincipal user,
        IAnimaisService animaisService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await animaisService.AtualizarAnimalAsync(
            id,
            usuario.Value.UserId,
            request,
            usuario.Value.Role,
            cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> InativarAnimalAsync(
        Guid id,
        ClaimsPrincipal user,
        IAnimaisService animaisService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await animaisService.InativarAnimalAsync(
            id,
            usuario.Value.UserId,
            usuario.Value.Role,
            cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ListarAnimaisAsync(
        [FromQuery] EspecieAnimal? especie,
        [FromQuery] string? busca,
        ClaimsPrincipal user,
        IAnimaisService animaisService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await animaisService.ListarPorProprietarioAsync(usuario.Value.UserId, especie, busca, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ObterAnimalPorIdAsync(
        Guid id,
        ClaimsPrincipal user,
        IAnimaisService animaisService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await animaisService.ObterPorIdAsync(id, usuario.Value.UserId, usuario.Value.Role, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> BuscarPorIdentificadorAsync(
        [FromQuery] string codigo,
        ClaimsPrincipal user,
        IRastreabilidadeService rastreabilidadeService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await rastreabilidadeService.BuscarPorIdentificadorAsync(codigo, usuario.Value.UserId, usuario.Value.Role, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ListarIdentificadoresAsync(
        Guid id,
        ClaimsPrincipal user,
        IRastreabilidadeService rastreabilidadeService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await rastreabilidadeService.ListarIdentificadoresAsync(id, usuario.Value.UserId, usuario.Value.Role, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> AdicionarIdentificadorAsync(
        Guid id,
        [FromBody] CriarIdentificadorAnimalRequest request,
        ClaimsPrincipal user,
        IRastreabilidadeService rastreabilidadeService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await rastreabilidadeService.AdicionarIdentificadorAsync(id, usuario.Value.UserId, usuario.Value.Role, request, cancellationToken);
        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/animais/{id}/identificadores/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> InativarIdentificadorAsync(
        Guid id,
        Guid identificadorId,
        ClaimsPrincipal user,
        IRastreabilidadeService rastreabilidadeService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await rastreabilidadeService.InativarIdentificadorAsync(id, identificadorId, usuario.Value.UserId, usuario.Value.Role, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> VerificarAcessoQrCodeAsync(
        Guid id,
        ClaimsPrincipal user,
        IRastreabilidadeService rastreabilidadeService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await rastreabilidadeService.VerificarAcessoQrCodeAsync(id, usuario.Value.UserId, usuario.Value.Role, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> GerarEtiquetaQrCodeAsync(
        Guid id,
        [FromQuery] string? formato,
        [FromQuery] string? baseUrl,
        HttpContext httpContext,
        ClaimsPrincipal user,
        IRastreabilidadeService rastreabilidadeService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var origem = string.IsNullOrWhiteSpace(baseUrl)
            ? $"{httpContext.Request.Scheme}://{httpContext.Request.Host}"
            : baseUrl;

        var result = await rastreabilidadeService.GerarEtiquetaQrCodeAsync(
            id, usuario.Value.UserId, usuario.Value.Role, origem, formato, cancellationToken);

        return result.IsSuccess
            ? Results.File(result.Value.Conteudo, result.Value.ContentType, result.Value.NomeArquivo)
            : result.ToHttpResult();
    }

    private static async Task<IResult> AnexarDocumentoOficialAsync(
        Guid id,
        HttpRequest httpRequest,
        ClaimsPrincipal user,
        IDocumentoSanitarioOficialService documentoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        if (!httpRequest.HasFormContentType)
        {
            return Results.Problem(
                title: "Requisição inválida",
                detail: "Envie os dados e o arquivo em formato multipart/form-data.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var form = await httpRequest.ReadFormAsync(cancellationToken);
        var arquivo = form.Files.GetFile("arquivo") ?? form.Files.FirstOrDefault();
        if (arquivo is null || arquivo.Length == 0)
        {
            return Results.Problem(
                title: "Arquivo obrigatório",
                detail: "Envie um arquivo PDF ou imagem no campo 'arquivo'.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        const long maxDocumentoBytes = 10 * 1024 * 1024;
        if (arquivo.Length > maxDocumentoBytes)
        {
            return Results.Problem(
                title: "Arquivo excede o limite permitido",
                detail: "O documento sanitário oficial deve ter no máximo 10 MB.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        if (!Enum.TryParse<TipoDocumentoSanitarioOficial>(form["tipo"], ignoreCase: true, out var tipo)
            || !Enum.IsDefined(tipo))
        {
            return Results.Problem(title: "Tipo inválido", detail: "Informe um tipo de documento sanitário válido.", statusCode: StatusCodes.Status400BadRequest);
        }

        var dataEmissaoRaw = form["dataEmissao"].ToString();
        if (!DateOnly.TryParseExact(dataEmissaoRaw, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var dataEmissao)
            && !DateOnly.TryParse(dataEmissaoRaw, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out dataEmissao))
        {
            return Results.Problem(title: "Data de emissão inválida", detail: "Informe a data de emissão no formato YYYY-MM-DD.", statusCode: StatusCodes.Status400BadRequest);
        }

        DateOnly? dataValidade = null;
        var dataValidadeRaw = form["dataValidade"].ToString();
        if (!string.IsNullOrWhiteSpace(dataValidadeRaw))
        {
            if (!DateOnly.TryParseExact(dataValidadeRaw, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var validadeParsed)
                && !DateOnly.TryParse(dataValidadeRaw, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out validadeParsed))
            {
                return Results.Problem(title: "Data de validade inválida", detail: "Informe a data de validade no formato YYYY-MM-DD.", statusCode: StatusCodes.Status400BadRequest);
            }

            dataValidade = validadeParsed;
        }

        var resultado = ResultadoExameOficial.NaoAplicavel;
        var resultadoRaw = form["resultado"].ToString();
        if (!string.IsNullOrWhiteSpace(resultadoRaw))
        {
            if (!Enum.TryParse<ResultadoExameOficial>(resultadoRaw, ignoreCase: true, out var resultadoParsed)
                || !Enum.IsDefined(resultadoParsed))
            {
                return Results.Problem(title: "Resultado inválido", detail: "Informe um resultado válido (Negativo, Positivo ou NaoAplicavel).", statusCode: StatusCodes.Status400BadRequest);
            }

            resultado = resultadoParsed;
        }

        await using var ms = new MemoryStream();
        await arquivo.CopyToAsync(ms, cancellationToken);

        var metadata = new CriarDocumentoSanitarioOficialRequest(
            Tipo: tipo,
            NumeroDocumento: form["numeroDocumento"].ToString(),
            LaboratorioOrgaoEmissor: form["laboratorioOrgaoEmissor"].ToString(),
            DataEmissao: dataEmissao,
            DataValidade: dataValidade,
            Resultado: resultado);

        var result = await documentoService.AnexarDocumentoAsync(
            id,
            usuario.Value.UserId,
            usuario.Value.Role,
            metadata,
            ms.ToArray(),
            arquivo.FileName,
            arquivo.ContentType ?? "application/octet-stream",
            cancellationToken);

        return result.IsSuccess
            ? result.ToCreatedHttpResult($"/api/v1/animais/{id}/documentos-oficiais/{result.Value.Id}")
            : result.ToHttpResult();
    }

    private static async Task<IResult> ListarDocumentosOficiaisAsync(
        Guid id,
        ClaimsPrincipal user,
        IDocumentoSanitarioOficialService documentoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await documentoService.ListarDocumentosAsync(id, usuario.Value.UserId, usuario.Value.Role, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> BaixarDocumentoOficialAsync(
        Guid id,
        Guid documentoId,
        ClaimsPrincipal user,
        IDocumentoSanitarioOficialService documentoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await documentoService.BaixarDocumentoAsync(id, documentoId, usuario.Value.UserId, usuario.Value.Role, cancellationToken);
        return result.IsSuccess
            ? Results.File(result.Value.Arquivo.Conteudo, result.Value.Arquivo.ContentType, result.Value.NomeArquivoOriginal)
            : result.ToHttpResult();
    }

    private static async Task<IResult> ExcluirDocumentoOficialAsync(
        Guid id,
        Guid documentoId,
        ClaimsPrincipal user,
        IDocumentoSanitarioOficialService documentoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await documentoService.ExcluirDocumentoAsync(id, documentoId, usuario.Value.UserId, usuario.Value.Role, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ObterResumoGtaAsync(
        Guid id,
        ClaimsPrincipal user,
        IDocumentoSanitarioOficialService documentoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await documentoService.ObterResumoGtaAsync(id, usuario.Value.UserId, usuario.Value.Role, cancellationToken);
        return result.ToHttpResult();
    }

    private static async Task<IResult> ObterResumoGtaPdfAsync(
        Guid id,
        ClaimsPrincipal user,
        IDocumentoSanitarioOficialService documentoService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await documentoService.GerarResumoGtaPdfAsync(id, usuario.Value.UserId, usuario.Value.Role, cancellationToken);
        return result.IsSuccess
            ? Results.File(result.Value.Conteudo, result.Value.ContentType, result.Value.NomeArquivo)
            : result.ToHttpResult();
    }

    private static async Task<IResult> ObterPedigreeAsync(
        Guid id,
        [FromQuery] int? profundidade,
        ClaimsPrincipal user,
        IAnimaisService animaisService,
        CancellationToken cancellationToken)
    {
        var usuario = user.ExtrairUsuarioAutenticado();
        if (usuario.IsFailure)
        {
            return usuario.ToHttpResult();
        }

        var result = await animaisService.ObterPedigreeAsync(
            id, usuario.Value.UserId, usuario.Value.Role, profundidade ?? 3, cancellationToken);
        return result.ToHttpResult();
    }
}

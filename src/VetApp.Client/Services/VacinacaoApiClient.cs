using System.Net.Http.Json;
using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Cliente HTTP tipado para consumir os endpoints do módulo <c>Vacinacao</c> (<c>/api/v1/animais/{animalId}/vacinas</c>).
/// </summary>
public sealed class VacinacaoApiClient : IVacinacaoApiClient
{
    private readonly HttpClient _httpClient;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="VacinacaoApiClient"/>.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP autenticado com JWT Bearer.</param>
    public VacinacaoApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <summary>
    /// Lista o cartão de vacinação e vermifugação do animal ordenado por data de aplicação decrescente.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="RegistroVacinaDto"/>.</returns>
    public async Task<Result<IReadOnlyList<RegistroVacinaDto>>> ListarPorAnimalAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/animais/{animalId}/vacinas", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<RegistroVacinaDto>>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<RegistroVacinaDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<RegistroVacinaDto>>(lista);
    }

    /// <summary>
    /// Registra uma nova aplicação de vacina ou vermífugo para o animal.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="request">Dados do registro sanitário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="RegistroVacinaDto"/> criado.</returns>
    public async Task<Result<RegistroVacinaDto>> RegistrarAsync(
        Guid animalId,
        CriarRegistroVacinaRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync($"api/v1/animais/{animalId}/vacinas", request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<RegistroVacinaDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
            }

            var dto = await response.Content.ReadFromJsonAsync<RegistroVacinaDto>(cancellationToken: cancellationToken);
            return dto is null
                ? Result.Failure<RegistroVacinaDto>(Error.Failure("Vacinacao.RespostaVazia", "Resposta inválida ao registrar aplicação."))
                : Result.Success(dto);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<RegistroVacinaDto>(Error.Failure(
                AtendimentoClinicoApiClient.CodigoErroRedeOffline,
                "Sem conexão com o servidor. O registro sanitário permanecerá salvo localmente para sincronização posterior."));
        }
    }

    /// <summary>
    /// Atualiza um registro existente de vacina ou vermífugo.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="registroId">Identificador do registro sanitário.</param>
    /// <param name="request">Novos dados do registro.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="RegistroVacinaDto"/> atualizado.</returns>
    public async Task<Result<RegistroVacinaDto>> AtualizarAsync(
        Guid animalId,
        Guid registroId,
        AtualizarRegistroVacinaRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PutAsJsonAsync($"api/v1/animais/{animalId}/vacinas/{registroId}", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<RegistroVacinaDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<RegistroVacinaDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<RegistroVacinaDto>(Error.Failure("Vacinacao.RespostaVazia", "Resposta inválida ao atualizar aplicação."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Remove um registro de vacina ou vermífugo do cartão sanitário do animal.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="registroId">Identificador do registro sanitário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha.</returns>
    public async Task<Result> ExcluirAsync(
        Guid animalId,
        Guid registroId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"api/v1/animais/{animalId}/vacinas/{registroId}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        return Result.Success();
    }

    /// <summary>
    /// Obtém os períodos de carência (abate/carne e ordenha/leite) atualmente vigentes para o animal.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="CarenciaAtivaDto"/> vigentes.</returns>
    public async Task<Result<IReadOnlyList<CarenciaAtivaDto>>> ObterCarenciasAtivasAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/animais/{animalId}/carencias-ativas", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<CarenciaAtivaDto>>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<CarenciaAtivaDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<CarenciaAtivaDto>>(lista);
    }

    /// <summary>
    /// Lista o histórico de aplicações de medicamentos de um animal.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="RegistroAplicacaoMedicamentoDto"/>.</returns>
    public async Task<Result<IReadOnlyList<RegistroAplicacaoMedicamentoDto>>> ListarMedicamentosPorAnimalAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/animais/{animalId}/medicamentos", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<RegistroAplicacaoMedicamentoDto>>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<RegistroAplicacaoMedicamentoDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<RegistroAplicacaoMedicamentoDto>>(lista);
    }

    /// <summary>
    /// Registra uma nova aplicação de medicamento com controle de carência para o animal.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="request">Dados da aplicação de medicamento.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="RegistroAplicacaoMedicamentoDto"/> criado.</returns>
    public async Task<Result<RegistroAplicacaoMedicamentoDto>> RegistrarMedicamentoAsync(
        Guid animalId,
        CriarAplicacaoMedicamentoRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync($"api/v1/animais/{animalId}/medicamentos", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<RegistroAplicacaoMedicamentoDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<RegistroAplicacaoMedicamentoDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<RegistroAplicacaoMedicamentoDto>(Error.Failure("Vacinacao.RespostaVazia", "Resposta inválida ao registrar medicamento."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Remove um registro de aplicação de medicamento do histórico do animal.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="medicamentoId">Identificador do registro de medicamento.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha.</returns>
    public async Task<Result> ExcluirMedicamentoAsync(
        Guid animalId,
        Guid medicamentoId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"api/v1/animais/{animalId}/medicamentos/{medicamentoId}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        return Result.Success();
    }

    /// <summary>
    /// Obtém a análise de rodízio de antiparasitários e alertas de resistência parasitária do animal.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="RodizioAntiparasitarioDto"/>.</returns>
    public async Task<Result<RodizioAntiparasitarioDto>> ObterRodizioAntiparasitariosAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/animais/{animalId}/rodizio-antiparasitarios", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<RodizioAntiparasitarioDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<RodizioAntiparasitarioDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<RodizioAntiparasitarioDto>(Error.Failure("Vacinacao.RespostaVazia", "Resposta inválida ao consultar rodízio de antiparasitários."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Obtém o calendário profilático regional cruzado com a UF e o rebanho autorizado.
    /// </summary>
    /// <param name="uf">UF opcional para sobrescrever a UF da propriedade.</param>
    /// <param name="ano">Ano de referência opcional.</param>
    /// <param name="proprietarioId">Filtro opcional de proprietário para veterinários.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="CalendarioRegionalResponseDto"/>.</returns>
    public async Task<Result<CalendarioRegionalResponseDto>> ObterCalendarioRegionalAsync(
        string? uf = null,
        int? ano = null,
        Guid? proprietarioId = null,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(uf))
        {
            query.Add($"uf={Uri.EscapeDataString(uf.Trim().ToUpperInvariant())}");
        }

        if (ano.HasValue)
        {
            query.Add($"ano={ano.Value}");
        }

        if (proprietarioId.HasValue)
        {
            query.Add($"proprietarioId={proprietarioId.Value}");
        }

        var url = query.Count > 0
            ? $"api/v1/vacinacao/calendario-regional?{string.Join("&", query)}"
            : "api/v1/vacinacao/calendario-regional";

        var response = await _httpClient.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<CalendarioRegionalResponseDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<CalendarioRegionalResponseDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<CalendarioRegionalResponseDto>(Error.Failure("Vacinacao.RespostaVazia", "Resposta inválida ao carregar o calendário profilático regional."))
            : Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PrincipioAtivoCatalogoDto>>> ListarPrincipiosAtivosAsync(
        string? termo = null,
        GrupoQuimicoAntiparasitario? grupoQuimico = null,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(termo))
        {
            query.Add($"termo={Uri.EscapeDataString(termo.Trim())}");
        }

        if (grupoQuimico.HasValue)
        {
            query.Add($"grupoQuimico={(int)grupoQuimico.Value}");
        }

        var url = query.Count > 0
            ? $"api/v1/vacinacao/principios-ativos?{string.Join("&", query)}"
            : "api/v1/vacinacao/principios-ativos";

        try
        {
            var response = await _httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Success(CatalogoAntiparasitariosPadrao.FiltrarCatalogoPadrao(termo, grupoQuimico));
            }

            var lista = await response.Content.ReadFromJsonAsync<List<PrincipioAtivoCatalogoDto>>(cancellationToken: cancellationToken);
            if (lista is null || lista.Count == 0 && string.IsNullOrWhiteSpace(termo) && !grupoQuimico.HasValue)
            {
                return Result.Success(CatalogoAntiparasitariosPadrao.FiltrarCatalogoPadrao(termo, grupoQuimico));
            }

            return Result.Success<IReadOnlyList<PrincipioAtivoCatalogoDto>>(lista);
        }
        catch (HttpRequestException)
        {
            // Fallback 100% offline usando o catálogo embarcado em VetApp.Shared.
            return Result.Success(CatalogoAntiparasitariosPadrao.FiltrarCatalogoPadrao(termo, grupoQuimico));
        }
    }
}

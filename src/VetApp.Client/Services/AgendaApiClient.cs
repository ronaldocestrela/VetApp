using System.Net.Http.Json;
using VetApp.Shared.Contracts.Agenda;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Cliente HTTP tipado para consumir os endpoints do módulo <c>Agenda</c> (<c>/api/v1/agenda</c>).
/// </summary>
public sealed class AgendaApiClient
{
    private readonly HttpClient _httpClient;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgendaApiClient"/>.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP configurado com o endereço base da API e autenticação JWT.</param>
    public AgendaApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <summary>
    /// Lista os agendamentos de visita do usuário autenticado.
    /// </summary>
    /// <param name="inicioUtc">Início opcional do filtro (UTC).</param>
    /// <param name="fimUtc">Fim opcional do filtro (UTC).</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de visitas.</returns>
    public async Task<Result<IReadOnlyList<AgendamentoVisitaDto>>> ListarVisitasAsync(
        DateTime? inicioUtc = null,
        DateTime? fimUtc = null,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (inicioUtc.HasValue)
        {
            query.Add($"inicioUtc={Uri.EscapeDataString(inicioUtc.Value.ToString("O"))}");
        }

        if (fimUtc.HasValue)
        {
            query.Add($"fimUtc={Uri.EscapeDataString(fimUtc.Value.ToString("O"))}");
        }

        var url = query.Count > 0
            ? $"api/v1/agenda/visitas?{string.Join('&', query)}"
            : "api/v1/agenda/visitas";

        var response = await _httpClient.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<AgendamentoVisitaDto>>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<AgendamentoVisitaDto>>(cancellationToken: cancellationToken);
        return Result.Success<IReadOnlyList<AgendamentoVisitaDto>>(lista ?? []);
    }

    /// <summary>
    /// Cria um novo agendamento de visita veterinária.
    /// </summary>
    /// <param name="request">Dados do agendamento.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o agendamento criado.</returns>
    public async Task<Result<AgendamentoVisitaDto>> CriarVisitaAsync(
        CriarAgendamentoVisitaRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync("api/v1/agenda/visitas", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<AgendamentoVisitaDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<AgendamentoVisitaDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<AgendamentoVisitaDto>(Error.Failure("Agenda.RespostaVazia", "Não foi possível ler o agendamento criado."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Atualiza título, animal, descrição, local ou horário de uma visita agendada pelo veterinário.
    /// </summary>
    /// <param name="visitaId">Identificador único da visita.</param>
    /// <param name="request">Novos dados do agendamento.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o agendamento atualizado.</returns>
    public async Task<Result<AgendamentoVisitaDto>> AtualizarVisitaAsync(
        Guid visitaId,
        AtualizarAgendamentoVisitaRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PutAsJsonAsync($"api/v1/agenda/visitas/{visitaId}", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<AgendamentoVisitaDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<AgendamentoVisitaDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<AgendamentoVisitaDto>(Error.Failure("Agenda.RespostaVazia", "Não foi possível ler o agendamento atualizado."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Reexecuta manualmente a sincronização de uma visita com o Google Calendar do veterinário.
    /// </summary>
    /// <param name="visitaId">Identificador único da visita.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o agendamento sincronizado.</returns>
    public async Task<Result<AgendamentoVisitaDto>> SincronizarVisitaGoogleAsync(
        Guid visitaId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsync($"api/v1/agenda/visitas/{visitaId}/sincronizar-google", null, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<AgendamentoVisitaDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<AgendamentoVisitaDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<AgendamentoVisitaDto>(Error.Failure("Agenda.RespostaVazia", "Não foi possível ler o resultado da sincronização."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Atualiza o status de uma visita agendada.
    /// </summary>
    /// <param name="visitaId">Identificador da visita.</param>
    /// <param name="novoStatus">Novo status desejado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a visita atualizada.</returns>
    public async Task<Result<AgendamentoVisitaDto>> AtualizarStatusAsync(
        Guid visitaId,
        StatusVisita novoStatus,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PatchAsJsonAsync(
            $"api/v1/agenda/visitas/{visitaId}/status",
            new AtualizarStatusVisitaRequest { Status = novoStatus },
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<AgendamentoVisitaDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<AgendamentoVisitaDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<AgendamentoVisitaDto>(Error.Failure("Agenda.RespostaVazia", "Não foi possível ler a visita atualizada."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Exclui uma visita agendada pelo médico veterinário.
    /// </summary>
    /// <param name="visitaId">Identificador da visita.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou erro.</returns>
    public async Task<Result> ExcluirVisitaAsync(Guid visitaId, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"api/v1/agenda/visitas/{visitaId}", cancellationToken);
        return response.IsSuccessStatusCode
            ? Result.Success()
            : Result.Failure(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
    }

    /// <summary>
    /// Baixa o arquivo iCalendar (<c>.ics</c>) de uma visita agendada.
    /// </summary>
    /// <param name="visitaId">Identificador da visita.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com os bytes UTF-8 do arquivo <c>.ics</c>.</returns>
    public async Task<Result<byte[]>> BaixarIcsAsync(Guid visitaId, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/agenda/visitas/{visitaId}/ics", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<byte[]>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        return Result.Success(bytes);
    }

    /// <summary>
    /// Consulta o estado da integração com o Google Calendar.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="StatusIntegracaoGoogleDto"/>.</returns>
    public async Task<Result<StatusIntegracaoGoogleDto>> ObterStatusGoogleAsync(CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync("api/v1/agenda/google/status", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<StatusIntegracaoGoogleDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<StatusIntegracaoGoogleDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<StatusIntegracaoGoogleDto>(Error.Failure("Agenda.RespostaVazia", "Não foi possível consultar o status do Google Calendar."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Solicita a URL de autorização OAuth 2.0 do Google Calendar.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="GoogleConectarResponseDto"/>.</returns>
    public async Task<Result<GoogleConectarResponseDto>> ObterUrlConexaoGoogleAsync(CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync("api/v1/agenda/google/conectar", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<GoogleConectarResponseDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<GoogleConectarResponseDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<GoogleConectarResponseDto>(Error.Failure("Agenda.RespostaVazia", "Não foi possível iniciar a conexão com o Google Calendar."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Desconecta a integração do usuário com o Google Calendar.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou erro.</returns>
    public async Task<Result> DesconectarGoogleAsync(CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync("api/v1/agenda/google/desconectar", cancellationToken);
        return response.IsSuccessStatusCode
            ? Result.Success()
            : Result.Failure(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
    }
}

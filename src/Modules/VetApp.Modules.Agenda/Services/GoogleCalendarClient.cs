using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using VetApp.Modules.Agenda.Configuration;
using VetApp.Shared.Results;

namespace VetApp.Modules.Agenda.Services;

/// <summary>
/// Cliente HTTP resiliente para integração OAuth 2.0 e CRUD de eventos na Google Calendar API v3.
/// </summary>
public sealed class GoogleCalendarClient : IGoogleCalendarClient
{
    private const string AuthEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
    private const string TokenEndpoint = "https://oauth2.googleapis.com/token";
    private const string CalendarBaseUrl = "https://www.googleapis.com/calendar/v3/calendars";
    private const string CalendarScope = "https://www.googleapis.com/auth/calendar.events";

    private readonly HttpClient _httpClient;
    private readonly GoogleCalendarSettings _settings;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="GoogleCalendarClient"/>.
    /// </summary>
    /// <param name="httpClient">Instância de <see cref="HttpClient"/> gerenciada por <c>IHttpClientFactory</c>.</param>
    /// <param name="settings">Configurações OAuth 2.0 carregadas do ambiente (<c>.env</c>).</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    public GoogleCalendarClient(
        HttpClient httpClient,
        GoogleCalendarSettings settings,
        TimeProvider timeProvider)
    {
        _httpClient = httpClient;
        _settings = settings;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public Result<string> ConstruirUrlAutorizacao(string state)
    {
        if (!_settings.IsConfigured)
        {
            return Result.Failure<string>(Error.Validation(
                "Agenda.GoogleNaoConfigurado",
                "A integração com o Google Calendar não está configurada neste ambiente."));
        }

        var query = string.Join('&',
            $"client_id={Uri.EscapeDataString(_settings.ClientId!)}",
            $"redirect_uri={Uri.EscapeDataString(_settings.RedirectUri!)}",
            "response_type=code",
            $"scope={Uri.EscapeDataString(CalendarScope)}",
            "access_type=offline",
            "prompt=consent",
            $"state={Uri.EscapeDataString(state)}");

        return Result.Success($"{AuthEndpoint}?{query}");
    }

    /// <inheritdoc />
    public async Task<Result<GoogleOAuthTokens>> TrocarCodigoPorTokensAsync(
        string code,
        CancellationToken cancellationToken = default)
    {
        if (!_settings.IsConfigured)
        {
            return Result.Failure<GoogleOAuthTokens>(Error.Validation(
                "Agenda.GoogleNaoConfigurado",
                "A integração com o Google Calendar não está configurada neste ambiente."));
        }

        try
        {
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["code"] = code,
                ["client_id"] = _settings.ClientId!,
                ["client_secret"] = _settings.ClientSecret!,
                ["redirect_uri"] = _settings.RedirectUri!,
                ["grant_type"] = "authorization_code"
            });

            using var response = await _httpClient.PostAsync(TokenEndpoint, form, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<GoogleOAuthTokens>(Error.Failure(
                    "Agenda.GoogleOAuthFalha",
                    $"Falha ao trocar código OAuth com o Google (HTTP {(int)response.StatusCode})."));
            }

            var payload = await response.Content.ReadFromJsonAsync<GoogleTokenResponse>(cancellationToken: cancellationToken);
            if (payload is null || string.IsNullOrWhiteSpace(payload.AccessToken))
            {
                return Result.Failure<GoogleOAuthTokens>(Error.Failure(
                    "Agenda.GoogleOAuthInvalido",
                    "Resposta inválida do servidor OAuth do Google."));
            }

            var expira = _timeProvider.GetUtcNow().AddSeconds(Math.Max(60, payload.ExpiresIn - 60));
            return Result.Success(new GoogleOAuthTokens(payload.AccessToken, payload.RefreshToken, expira));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return Result.Failure<GoogleOAuthTokens>(Error.Failure(
                "Agenda.GoogleIndisponivel",
                "Não foi possível comunicar com os servidores do Google no momento."));
        }
    }

    /// <inheritdoc />
    public async Task<Result<GoogleOAuthTokens>> RenovarAccessTokenAsync(
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        if (!_settings.IsConfigured)
        {
            return Result.Failure<GoogleOAuthTokens>(Error.Validation(
                "Agenda.GoogleNaoConfigurado",
                "A integração com o Google Calendar não está configurada neste ambiente."));
        }

        try
        {
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["refresh_token"] = refreshToken,
                ["client_id"] = _settings.ClientId!,
                ["client_secret"] = _settings.ClientSecret!,
                ["grant_type"] = "refresh_token"
            });

            using var response = await _httpClient.PostAsync(TokenEndpoint, form, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<GoogleOAuthTokens>(Error.Failure(
                    "Agenda.GoogleRefreshFalha",
                    $"Não foi possível renovar o token do Google Calendar (HTTP {(int)response.StatusCode})."));
            }

            var payload = await response.Content.ReadFromJsonAsync<GoogleTokenResponse>(cancellationToken: cancellationToken);
            if (payload is null || string.IsNullOrWhiteSpace(payload.AccessToken))
            {
                return Result.Failure<GoogleOAuthTokens>(Error.Failure(
                    "Agenda.GoogleRefreshInvalido",
                    "Resposta inválida ao renovar token do Google Calendar."));
            }

            var expira = _timeProvider.GetUtcNow().AddSeconds(Math.Max(60, payload.ExpiresIn - 60));
            return Result.Success(new GoogleOAuthTokens(payload.AccessToken, refreshToken, expira));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return Result.Failure<GoogleOAuthTokens>(Error.Failure(
                "Agenda.GoogleIndisponivel",
                "Serviço do Google Calendar temporariamente indisponível."));
        }
    }

    /// <inheritdoc />
    public async Task<Result<string>> CriarOuAtualizarEventoAsync(
        string accessToken,
        string calendarId,
        string? googleEventIdExistente,
        GoogleCalendarEventPayload evento,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var calId = Uri.EscapeDataString(string.IsNullOrWhiteSpace(calendarId) ? "primary" : calendarId);
            var isUpdate = !string.IsNullOrWhiteSpace(googleEventIdExistente);
            var url = isUpdate
                ? $"{CalendarBaseUrl}/{calId}/events/{Uri.EscapeDataString(googleEventIdExistente!)}"
                : $"{CalendarBaseUrl}/{calId}/events";

            using var request = new HttpRequestMessage(isUpdate ? HttpMethod.Patch : HttpMethod.Post, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            request.Content = JsonContent.Create(new
            {
                summary = evento.Titulo,
                description = evento.Descricao,
                location = evento.Local,
                start = new { dateTime = DateTime.SpecifyKind(evento.InicioUtc, DateTimeKind.Utc).ToString("O") },
                end = new { dateTime = DateTime.SpecifyKind(evento.FimUtc, DateTimeKind.Utc).ToString("O") }
            });

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<string>(Error.Failure(
                    "Agenda.GoogleEventoFalha",
                    $"Falha ao sincronizar evento com o Google Calendar (HTTP {(int)response.StatusCode})."));
            }

            var body = await response.Content.ReadFromJsonAsync<GoogleEventResponse>(cancellationToken: cancellationToken);
            if (body is null || string.IsNullOrWhiteSpace(body.Id))
            {
                return Result.Failure<string>(Error.Failure(
                    "Agenda.GoogleEventoInvalido",
                    "Resposta inválida ao criar/atualizar evento no Google Calendar."));
            }

            return Result.Success(body.Id);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return Result.Failure<string>(Error.Failure(
                "Agenda.GoogleIndisponivel",
                "Não foi possível conectar ao Google Calendar para sincronizar a visita."));
        }
    }

    /// <inheritdoc />
    public async Task<Result> ExcluirEventoAsync(
        string accessToken,
        string calendarId,
        string googleEventId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var calId = Uri.EscapeDataString(string.IsNullOrWhiteSpace(calendarId) ? "primary" : calendarId);
            var url = $"{CalendarBaseUrl}/{calId}/events/{Uri.EscapeDataString(googleEventId)}";

            using var request = new HttpRequestMessage(HttpMethod.Delete, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode || response.StatusCode == HttpStatusCode.NotFound || response.StatusCode == HttpStatusCode.Gone)
            {
                return Result.Success();
            }

            return Result.Failure(Error.Failure(
                "Agenda.GoogleExclusaoFalha",
                $"Falha ao remover evento no Google Calendar (HTTP {(int)response.StatusCode})."));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return Result.Failure(Error.Failure(
                "Agenda.GoogleIndisponivel",
                "Não foi possível conectar ao Google Calendar para cancelar o evento."));
        }
    }

    private sealed class GoogleTokenResponse
    {
        [JsonPropertyName("access_token")]
        public string? AccessToken { get; set; }

        [JsonPropertyName("refresh_token")]
        public string? RefreshToken { get; set; }

        [JsonPropertyName("expires_in")]
        public int ExpiresIn { get; set; }
    }

    private sealed class GoogleEventResponse
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }
    }
}

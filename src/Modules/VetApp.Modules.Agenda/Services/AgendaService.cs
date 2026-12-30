using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Agenda.Configuration;
using VetApp.Modules.Agenda.Data;
using VetApp.Modules.Agenda.Data.Entities;
using VetApp.Modules.Agenda.Validation;
using VetApp.Shared.Contracts.Agenda;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Modules.Agenda.Services;

/// <summary>
/// Implementação dos casos de uso do módulo <c>Agenda</c>, com exportação <c>.ics</c> (RFC 5545)
/// e sincronização opcional e resiliente com Google Calendar (OAuth 2.0 + AES-256-GCM).
/// </summary>
public sealed class AgendaService : IAgendaService
{
    private readonly AgendaDbContext _dbContext;
    private readonly IIdentidadeModuleApi _identidadeModuleApi;
    private readonly IAnimaisModuleApi _animaisModuleApi;
    private readonly IAcessoModuleApi _acessoModuleApi;
    private readonly IIcsCalendarGenerator _icsGenerator;
    private readonly IGoogleCalendarClient _googleClient;
    private readonly ITokenCryptoService _tokenCrypto;
    private readonly GoogleCalendarSettings _googleSettings;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgendaService"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo Agenda.</param>
    /// <param name="identidadeModuleApi">Contrato público do módulo Identidade.</param>
    /// <param name="animaisModuleApi">Contrato público do módulo Animais.</param>
    /// <param name="acessoModuleApi">Contrato público do módulo Acesso.</param>
    /// <param name="icsGenerator">Gerador de arquivos <c>.ics</c> RFC 5545.</param>
    /// <param name="googleClient">Cliente HTTP da Google Calendar API.</param>
    /// <param name="tokenCrypto">Serviço de criptografia AES-256-GCM de tokens OAuth.</param>
    /// <param name="googleSettings">Configurações OAuth 2.0 do Google Calendar.</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    public AgendaService(
        AgendaDbContext dbContext,
        IIdentidadeModuleApi identidadeModuleApi,
        IAnimaisModuleApi animaisModuleApi,
        IAcessoModuleApi acessoModuleApi,
        IIcsCalendarGenerator icsGenerator,
        IGoogleCalendarClient googleClient,
        ITokenCryptoService tokenCrypto,
        GoogleCalendarSettings googleSettings,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _identidadeModuleApi = identidadeModuleApi;
        _animaisModuleApi = animaisModuleApi;
        _acessoModuleApi = acessoModuleApi;
        _icsGenerator = icsGenerator;
        _googleClient = googleClient;
        _tokenCrypto = tokenCrypto;
        _googleSettings = googleSettings;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public async Task<Result<AgendamentoVisitaDto>> CriarVisitaAsync(
        Guid veterinarioId,
        CriarAgendamentoVisitaRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            return Result.Failure<AgendamentoVisitaDto>(Error.Validation(
                "Agenda.DadosObrigatorios",
                "Os dados do agendamento são obrigatórios."));
        }

        if (request.ProprietarioId == Guid.Empty)
        {
            return Result.Failure<AgendamentoVisitaDto>(Error.Validation(
                "Agenda.ProprietarioObrigatorio",
                "Selecione um proprietário para agendar a visita."));
        }

        var validacao = AgendaValidacoes.ValidarVisita(
            request.Titulo,
            request.Descricao,
            request.LocalPropriedade,
            request.InicioUtc,
            request.FimUtc);

        if (validacao.IsFailure)
        {
            return Result.Failure<AgendamentoVisitaDto>(validacao.Error);
        }

        var proprietarioResult = await _identidadeModuleApi.ObterResumoUsuarioAsync(request.ProprietarioId, cancellationToken);
        if (proprietarioResult.IsFailure)
        {
            return Result.Failure<AgendamentoVisitaDto>(proprietarioResult.Error);
        }

        var validacaoAnimal = await ValidarVinculoAnimalAsync(
            veterinarioId,
            request.ProprietarioId,
            request.AnimalId,
            cancellationToken);

        if (validacaoAnimal.IsFailure)
        {
            return Result.Failure<AgendamentoVisitaDto>(validacaoAnimal.Error);
        }

        var local = string.IsNullOrWhiteSpace(request.LocalPropriedade)
            ? proprietarioResult.Value.NomePropriedade
            : request.LocalPropriedade.Trim();

        var entidade = new AgendamentoVisita
        {
            Id = Guid.NewGuid(),
            VeterinarioId = veterinarioId,
            ProprietarioId = request.ProprietarioId,
            AnimalId = request.AnimalId,
            Titulo = request.Titulo.Trim(),
            Descricao = string.IsNullOrWhiteSpace(request.Descricao) ? null : request.Descricao.Trim(),
            LocalPropriedade = string.IsNullOrWhiteSpace(local) ? null : local.Trim(),
            InicioUtc = NormalizarUtc(request.InicioUtc),
            FimUtc = NormalizarUtc(request.FimUtc),
            Status = StatusVisita.Agendada,
            DataCriacaoUtc = _timeProvider.GetUtcNow()
        };

        _dbContext.AgendamentosVisitas.Add(entidade);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var avisoSync = await TentarSincronizarComGoogleAsync(entidade, cancellationToken);
        var dto = await MapearDtoAsync(entidade, avisoSync, cancellationToken);
        return Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<AgendamentoVisitaDto>>> ListarVisitasAsync(
        Guid userId,
        bool isVeterinario,
        DateTime? inicioUtc = null,
        DateTime? fimUtc = null,
        CancellationToken cancellationToken = default)
    {
        if (inicioUtc.HasValue && fimUtc.HasValue && fimUtc.Value < inicioUtc.Value)
        {
            return Result.Failure<IReadOnlyList<AgendamentoVisitaDto>>(Error.Validation(
                "Agenda.IntervaloInvalido",
                "A data final do filtro não pode ser anterior à data inicial."));
        }

        var query = _dbContext.AgendamentosVisitas.AsNoTracking();
        query = isVeterinario
            ? query.Where(v => v.VeterinarioId == userId)
            : query.Where(v => v.ProprietarioId == userId);

        if (inicioUtc.HasValue)
        {
            query = query.Where(v => v.FimUtc >= inicioUtc.Value);
        }

        if (fimUtc.HasValue)
        {
            query = query.Where(v => v.InicioUtc <= fimUtc.Value);
        }

        var visitas = await query
            .OrderBy(v => v.InicioUtc)
            .ToListAsync(cancellationToken);

        var dtos = await MapearListaDtosAsync(visitas, cancellationToken);
        return Result.Success<IReadOnlyList<AgendamentoVisitaDto>>(dtos);
    }

    /// <inheritdoc />
    public async Task<Result<AgendamentoVisitaDto>> ObterVisitaPorIdAsync(
        Guid userId,
        bool isVeterinario,
        Guid visitaId,
        CancellationToken cancellationToken = default)
    {
        var entidade = await _dbContext.AgendamentosVisitas
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == visitaId, cancellationToken);

        if (entidade is null)
        {
            return Result.Failure<AgendamentoVisitaDto>(Error.NotFound(
                "Agenda.VisitaNaoEncontrada",
                "Agendamento de visita não encontrado."));
        }

        if (!UsuarioTemAcessoVisita(entidade, userId, isVeterinario))
        {
            return Result.Failure<AgendamentoVisitaDto>(Error.Forbidden(
                "Agenda.AcessoNegado",
                "Você não tem permissão para acessar este agendamento."));
        }

        var dto = await MapearDtoAsync(entidade, null, cancellationToken);
        return Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<AgendamentoVisitaDto>> AtualizarVisitaAsync(
        Guid veterinarioId,
        Guid visitaId,
        AtualizarAgendamentoVisitaRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            return Result.Failure<AgendamentoVisitaDto>(Error.Validation(
                "Agenda.DadosObrigatorios",
                "Os dados do agendamento são obrigatórios."));
        }

        var entidade = await _dbContext.AgendamentosVisitas
            .FirstOrDefaultAsync(v => v.Id == visitaId, cancellationToken);

        if (entidade is null)
        {
            return Result.Failure<AgendamentoVisitaDto>(Error.NotFound(
                "Agenda.VisitaNaoEncontrada",
                "Agendamento de visita não encontrado."));
        }

        if (entidade.VeterinarioId != veterinarioId)
        {
            return Result.Failure<AgendamentoVisitaDto>(Error.Forbidden(
                "Agenda.AcessoNegado",
                "Apenas o médico veterinário responsável pode editar este agendamento."));
        }

        var validacao = AgendaValidacoes.ValidarVisita(
            request.Titulo,
            request.Descricao,
            request.LocalPropriedade,
            request.InicioUtc,
            request.FimUtc);

        if (validacao.IsFailure)
        {
            return Result.Failure<AgendamentoVisitaDto>(validacao.Error);
        }

        var validacaoAnimal = await ValidarVinculoAnimalAsync(
            veterinarioId,
            entidade.ProprietarioId,
            request.AnimalId,
            cancellationToken);

        if (validacaoAnimal.IsFailure)
        {
            return Result.Failure<AgendamentoVisitaDto>(validacaoAnimal.Error);
        }

        entidade.AnimalId = request.AnimalId;
        entidade.Titulo = request.Titulo.Trim();
        entidade.Descricao = string.IsNullOrWhiteSpace(request.Descricao) ? null : request.Descricao.Trim();
        entidade.LocalPropriedade = string.IsNullOrWhiteSpace(request.LocalPropriedade) ? null : request.LocalPropriedade.Trim();
        entidade.InicioUtc = NormalizarUtc(request.InicioUtc);
        entidade.FimUtc = NormalizarUtc(request.FimUtc);

        await _dbContext.SaveChangesAsync(cancellationToken);

        var avisoSync = await TentarSincronizarComGoogleAsync(entidade, cancellationToken);
        var dto = await MapearDtoAsync(entidade, avisoSync, cancellationToken);
        return Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<AgendamentoVisitaDto>> AtualizarStatusVisitaAsync(
        Guid userId,
        bool isVeterinario,
        Guid visitaId,
        StatusVisita novoStatus,
        CancellationToken cancellationToken = default)
    {
        var validacaoStatus = AgendaValidacoes.ValidarStatus(novoStatus);
        if (validacaoStatus.IsFailure)
        {
            return Result.Failure<AgendamentoVisitaDto>(validacaoStatus.Error);
        }

        var entidade = await _dbContext.AgendamentosVisitas
            .FirstOrDefaultAsync(v => v.Id == visitaId, cancellationToken);

        if (entidade is null)
        {
            return Result.Failure<AgendamentoVisitaDto>(Error.NotFound(
                "Agenda.VisitaNaoEncontrada",
                "Agendamento de visita não encontrado."));
        }

        if (!UsuarioTemAcessoVisita(entidade, userId, isVeterinario))
        {
            return Result.Failure<AgendamentoVisitaDto>(Error.Forbidden(
                "Agenda.AcessoNegado",
                "Você não tem permissão para alterar o status deste agendamento."));
        }

        // Regra de negócio: o proprietário pode apenas confirmar ou cancelar uma visita agendada.
        if (!isVeterinario && novoStatus is not (StatusVisita.Confirmada or StatusVisita.Cancelada))
        {
            return Result.Failure<AgendamentoVisitaDto>(Error.Forbidden(
                "Agenda.StatusNaoPermitidoProprietario",
                "O proprietário pode apenas confirmar ou cancelar uma visita agendada."));
        }

        entidade.Status = novoStatus;
        await _dbContext.SaveChangesAsync(cancellationToken);

        string? avisoSync = null;
        if (novoStatus == StatusVisita.Cancelada && !string.IsNullOrWhiteSpace(entidade.GoogleEventId))
        {
            avisoSync = await TentarExcluirEventoGoogleAsync(entidade, cancellationToken);
        }
        else if (novoStatus != StatusVisita.Cancelada)
        {
            avisoSync = await TentarSincronizarComGoogleAsync(entidade, cancellationToken);
        }

        var dto = await MapearDtoAsync(entidade, avisoSync, cancellationToken);
        return Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result> ExcluirVisitaAsync(
        Guid veterinarioId,
        Guid visitaId,
        CancellationToken cancellationToken = default)
    {
        var entidade = await _dbContext.AgendamentosVisitas
            .FirstOrDefaultAsync(v => v.Id == visitaId, cancellationToken);

        if (entidade is null)
        {
            return Result.Failure(Error.NotFound(
                "Agenda.VisitaNaoEncontrada",
                "Agendamento de visita não encontrado."));
        }

        if (entidade.VeterinarioId != veterinarioId)
        {
            return Result.Failure(Error.Forbidden(
                "Agenda.AcessoNegado",
                "Apenas o médico veterinário responsável pode excluir este agendamento."));
        }

        if (!string.IsNullOrWhiteSpace(entidade.GoogleEventId))
        {
            _ = await TentarExcluirEventoGoogleAsync(entidade, cancellationToken);
        }

        _dbContext.AgendamentosVisitas.Remove(entidade);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<(string ConteudoIcs, string NomeArquivo)>> ExportarIcsAsync(
        Guid userId,
        bool isVeterinario,
        Guid visitaId,
        CancellationToken cancellationToken = default)
    {
        var visitaResult = await ObterVisitaPorIdAsync(userId, isVeterinario, visitaId, cancellationToken);
        if (visitaResult.IsFailure)
        {
            return Result.Failure<(string, string)>(visitaResult.Error);
        }

        var ics = _icsGenerator.GerarIcs(visitaResult.Value);
        var nomeArquivo = $"visita-{visitaResult.Value.InicioUtc:yyyyMMdd-HHmm}.ics";
        return Result.Success((ics, nomeArquivo));
    }

    /// <inheritdoc />
    public async Task<Result<AgendamentoVisitaDto>> SincronizarVisitaGoogleAsync(
        Guid veterinarioId,
        Guid visitaId,
        CancellationToken cancellationToken = default)
    {
        var entidade = await _dbContext.AgendamentosVisitas
            .FirstOrDefaultAsync(v => v.Id == visitaId, cancellationToken);

        if (entidade is null)
        {
            return Result.Failure<AgendamentoVisitaDto>(Error.NotFound(
                "Agenda.VisitaNaoEncontrada",
                "Agendamento de visita não encontrado."));
        }

        if (entidade.VeterinarioId != veterinarioId)
        {
            return Result.Failure<AgendamentoVisitaDto>(Error.Forbidden(
                "Agenda.AcessoNegado",
                "Apenas o médico veterinário responsável pode sincronizar este agendamento."));
        }

        var integracao = await _dbContext.IntegracoesGoogleCalendar
            .FirstOrDefaultAsync(i => i.UserId == veterinarioId && i.SincronizacaoAtiva, cancellationToken);

        if (integracao is null)
        {
            return Result.Failure<AgendamentoVisitaDto>(Error.Validation(
                "Agenda.GoogleNaoConectado",
                "Conecte sua conta do Google Calendar antes de sincronizar visitas."));
        }

        // Se a visita foi cancelada e ainda possui evento pendente no Google Calendar, remove o evento em vez de recriá-lo.
        var aviso = entidade.Status == StatusVisita.Cancelada
            ? await TentarExcluirEventoGoogleAsync(entidade, cancellationToken)
            : await TentarSincronizarComGoogleAsync(entidade, cancellationToken);
        if (!string.IsNullOrWhiteSpace(aviso))
        {
            return Result.Failure<AgendamentoVisitaDto>(Error.Failure("Agenda.GoogleSyncFalhou", aviso));
        }

        var dto = await MapearDtoAsync(entidade, null, cancellationToken);
        return Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<StatusIntegracaoGoogleDto>> ObterStatusGoogleAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var integracao = await _dbContext.IntegracoesGoogleCalendar
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.UserId == userId && i.SincronizacaoAtiva, cancellationToken);

        return Result.Success(new StatusIntegracaoGoogleDto(
            GoogleOAuthConfigurado: _googleSettings.IsConfigured,
            Conectado: integracao is not null,
            CalendarId: integracao?.CalendarId,
            ExpiraEmUtc: integracao?.ExpiraEmUtc));
    }

    /// <inheritdoc />
    public Result<GoogleConectarResponseDto> GerarUrlConexaoGoogle(Guid userId)
    {
        if (!_googleSettings.IsConfigured)
        {
            return Result.Failure<GoogleConectarResponseDto>(Error.Validation(
                "Agenda.GoogleNaoConfigurado",
                "A integração com o Google Calendar não está configurada neste ambiente."));
        }

        var state = AssinarStateOAuth(userId);
        var urlResult = _googleClient.ConstruirUrlAutorizacao(state);
        if (urlResult.IsFailure)
        {
            return Result.Failure<GoogleConectarResponseDto>(urlResult.Error);
        }

        return Result.Success(new GoogleConectarResponseDto(urlResult.Value));
    }

    /// <inheritdoc />
    public async Task<Result<StatusIntegracaoGoogleDto>> ProcessarCallbackGoogleAsync(
        string code,
        string state,
        CancellationToken cancellationToken = default)
    {
        if (!_googleSettings.IsConfigured)
        {
            return Result.Failure<StatusIntegracaoGoogleDto>(Error.Validation(
                "Agenda.GoogleNaoConfigurado",
                "A integração com o Google Calendar não está configurada neste ambiente."));
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            return Result.Failure<StatusIntegracaoGoogleDto>(Error.Validation(
                "Agenda.CodigoOAuthAusente",
                "Código de autorização OAuth do Google ausente."));
        }

        var userIdResult = ValidarStateOAuth(state);
        if (userIdResult.IsFailure)
        {
            return Result.Failure<StatusIntegracaoGoogleDto>(userIdResult.Error);
        }

        var userId = userIdResult.Value;

        var tokensResult = await _googleClient.TrocarCodigoPorTokensAsync(code, cancellationToken);
        if (tokensResult.IsFailure)
        {
            return Result.Failure<StatusIntegracaoGoogleDto>(tokensResult.Error);
        }

        var tokens = tokensResult.Value;
        var accessEnc = _tokenCrypto.Protect(tokens.AccessToken);
        if (accessEnc.IsFailure)
        {
            return Result.Failure<StatusIntegracaoGoogleDto>(accessEnc.Error);
        }

        var existente = await _dbContext.IntegracoesGoogleCalendar
            .FirstOrDefaultAsync(i => i.UserId == userId, cancellationToken);

        string refreshEncValue;
        if (!string.IsNullOrWhiteSpace(tokens.RefreshToken))
        {
            var refreshEnc = _tokenCrypto.Protect(tokens.RefreshToken);
            if (refreshEnc.IsFailure)
            {
                return Result.Failure<StatusIntegracaoGoogleDto>(refreshEnc.Error);
            }

            refreshEncValue = refreshEnc.Value;
        }
        else if (existente is not null && !string.IsNullOrWhiteSpace(existente.RefreshTokenCriptografado))
        {
            refreshEncValue = existente.RefreshTokenCriptografado;
        }
        else
        {
            // Não reaproveita access token como refresh token; força reconexão limpa caso o token expire sem refresh.
            refreshEncValue = string.Empty;
        }

        var agora = _timeProvider.GetUtcNow();
        if (existente is null)
        {
            existente = new IntegracaoGoogleCalendar
            {
                UserId = userId,
                AccessTokenCriptografado = accessEnc.Value,
                RefreshTokenCriptografado = refreshEncValue,
                ExpiraEmUtc = tokens.ExpiraEmUtc,
                CalendarId = "primary",
                SincronizacaoAtiva = true,
                DataAtualizacaoUtc = agora
            };
            _dbContext.IntegracoesGoogleCalendar.Add(existente);
        }
        else
        {
            existente.AccessTokenCriptografado = accessEnc.Value;
            existente.RefreshTokenCriptografado = refreshEncValue;
            existente.ExpiraEmUtc = tokens.ExpiraEmUtc;
            existente.SincronizacaoAtiva = true;
            existente.DataAtualizacaoUtc = agora;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(new StatusIntegracaoGoogleDto(
            GoogleOAuthConfigurado: true,
            Conectado: true,
            CalendarId: existente.CalendarId,
            ExpiraEmUtc: existente.ExpiraEmUtc));
    }

    /// <inheritdoc />
    public async Task<Result> DesconectarGoogleAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var existente = await _dbContext.IntegracoesGoogleCalendar
            .FirstOrDefaultAsync(i => i.UserId == userId, cancellationToken);

        if (existente is not null)
        {
            _dbContext.IntegracoesGoogleCalendar.Remove(existente);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return Result.Success();
    }

    private async Task<string?> TentarSincronizarComGoogleAsync(
        AgendamentoVisita visita,
        CancellationToken cancellationToken)
    {
        if (!_googleSettings.IsConfigured)
        {
            return null;
        }

        var integracao = await _dbContext.IntegracoesGoogleCalendar
            .FirstOrDefaultAsync(i => i.UserId == visita.VeterinarioId && i.SincronizacaoAtiva, cancellationToken);

        if (integracao is null)
        {
            return null;
        }

        var accessTokenResult = await ObterAccessTokenValidoAsync(integracao, cancellationToken);
        if (accessTokenResult.IsFailure)
        {
            return $"Agendamento salvo localmente, mas a sincronização com Google Calendar falhou: {accessTokenResult.Error.Message}";
        }

        var syncResult = await _googleClient.CriarOuAtualizarEventoAsync(
            accessTokenResult.Value,
            integracao.CalendarId,
            visita.GoogleEventId,
            new GoogleCalendarEventPayload(
                visita.Titulo,
                visita.Descricao,
                visita.LocalPropriedade,
                visita.InicioUtc,
                visita.FimUtc),
            cancellationToken);

        if (syncResult.IsFailure)
        {
            return $"Agendamento salvo localmente, mas a sincronização com Google Calendar falhou: {syncResult.Error.Message}";
        }

        if (visita.GoogleEventId != syncResult.Value)
        {
            visita.GoogleEventId = syncResult.Value;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return null;
    }

    private async Task<string?> TentarExcluirEventoGoogleAsync(
        AgendamentoVisita visita,
        CancellationToken cancellationToken)
    {
        if (!_googleSettings.IsConfigured || string.IsNullOrWhiteSpace(visita.GoogleEventId))
        {
            return null;
        }

        var integracao = await _dbContext.IntegracoesGoogleCalendar
            .FirstOrDefaultAsync(i => i.UserId == visita.VeterinarioId && i.SincronizacaoAtiva, cancellationToken);

        if (integracao is null)
        {
            return null;
        }

        var accessTokenResult = await ObterAccessTokenValidoAsync(integracao, cancellationToken);
        if (accessTokenResult.IsFailure)
        {
            return $"Visita atualizada localmente, mas não foi possível remover do Google Calendar: {accessTokenResult.Error.Message}";
        }

        var deleteResult = await _googleClient.ExcluirEventoAsync(
            accessTokenResult.Value,
            integracao.CalendarId,
            visita.GoogleEventId,
            cancellationToken);

        if (deleteResult.IsFailure)
        {
            return $"Visita atualizada localmente, mas não foi possível remover do Google Calendar: {deleteResult.Error.Message}";
        }

        visita.GoogleEventId = null;
        await _dbContext.SaveChangesAsync(cancellationToken);
        return null;
    }

    private async Task<Result<string>> ObterAccessTokenValidoAsync(
        IntegracaoGoogleCalendar integracao,
        CancellationToken cancellationToken)
    {
        var agora = _timeProvider.GetUtcNow();
        if (integracao.ExpiraEmUtc > agora.AddMinutes(1))
        {
            return _tokenCrypto.Unprotect(integracao.AccessTokenCriptografado);
        }

        if (string.IsNullOrWhiteSpace(integracao.RefreshTokenCriptografado))
        {
            return Result.Failure<string>(Error.Unauthorized(
                "Agenda.GoogleRefreshAusente",
                "Sua sessão do Google Calendar expirou. Reconecte sua conta do Google Calendar."));
        }

        var refreshResult = _tokenCrypto.Unprotect(integracao.RefreshTokenCriptografado);
        if (refreshResult.IsFailure)
        {
            return refreshResult;
        }

        var renovacao = await _googleClient.RenovarAccessTokenAsync(refreshResult.Value, cancellationToken);
        if (renovacao.IsFailure)
        {
            return Result.Failure<string>(renovacao.Error);
        }

        var novoAccessEnc = _tokenCrypto.Protect(renovacao.Value.AccessToken);
        if (novoAccessEnc.IsFailure)
        {
            return novoAccessEnc;
        }

        integracao.AccessTokenCriptografado = novoAccessEnc.Value;
        integracao.ExpiraEmUtc = renovacao.Value.ExpiraEmUtc;
        integracao.DataAtualizacaoUtc = agora;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(renovacao.Value.AccessToken);
    }

    private string AssinarStateOAuth(Guid userId)
    {
        var expUnix = _timeProvider.GetUtcNow().AddMinutes(15).ToUnixTimeSeconds();
        var payload = $"{userId:N}.{expUnix}";
        var sig = CalcularHmacHex(payload);
        return $"{payload}.{sig}";
    }

    private Result<Guid> ValidarStateOAuth(string? state)
    {
        if (string.IsNullOrWhiteSpace(state))
        {
            return Result.Failure<Guid>(Error.Validation("Agenda.StateInvalido", "Parâmetro state OAuth ausente."));
        }

        var partes = state.Split('.');
        if (partes.Length != 3
            || !Guid.TryParseExact(partes[0], "N", out var userId)
            || !long.TryParse(partes[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var expUnix))
        {
            return Result.Failure<Guid>(Error.Validation("Agenda.StateInvalido", "Parâmetro state OAuth malformado."));
        }

        var esperado = CalcularHmacHex($"{partes[0]}.{partes[1]}");
        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(esperado),
                Encoding.UTF8.GetBytes(partes[2])))
        {
            return Result.Failure<Guid>(Error.Unauthorized("Agenda.StateAssinaturaInvalida", "Assinatura do state OAuth inválida."));
        }

        if (_timeProvider.GetUtcNow().ToUnixTimeSeconds() > expUnix)
        {
            return Result.Failure<Guid>(Error.Validation("Agenda.StateExpirado", "A solicitação de conexão com o Google expirou. Tente novamente."));
        }

        return Result.Success(userId);
    }

    private string CalcularHmacHex(string payload)
    {
        var key = Encoding.UTF8.GetBytes(_googleSettings.TokenEncryptionKey ?? string.Empty);
        var hash = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash);
    }

    private async Task<Result> ValidarVinculoAnimalAsync(
        Guid veterinarioId,
        Guid proprietarioId,
        Guid? animalId,
        CancellationToken cancellationToken)
    {
        if (!animalId.HasValue)
        {
            return Result.Success();
        }

        var acessoResult = await _acessoModuleApi.VeterinarioPossuiAcessoAsync(
            veterinarioId,
            animalId.Value,
            cancellationToken);

        if (acessoResult.IsFailure || !acessoResult.Value)
        {
            return Result.Failure(Error.Forbidden(
                "Agenda.AnimalSemAcesso",
                "Você não possui autorização para agendar visita vinculada a este animal."));
        }

        var animalResult = await _animaisModuleApi.ObterResumoAnimalAsync(animalId.Value, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure(animalResult.Error);
        }

        if (animalResult.Value.ProprietarioId != proprietarioId)
        {
            return Result.Failure(Error.Validation(
                "Agenda.AnimalProprietarioIncompativel",
                "O animal informado não pertence ao proprietário selecionado para esta visita."));
        }

        return Result.Success();
    }

    private static DateTime NormalizarUtc(DateTime data) =>
        data.Kind == DateTimeKind.Local
            ? data.ToUniversalTime()
            : DateTime.SpecifyKind(data, DateTimeKind.Utc);

    private static bool UsuarioTemAcessoVisita(AgendamentoVisita visita, Guid userId, bool isVeterinario) =>
        isVeterinario ? visita.VeterinarioId == userId : visita.ProprietarioId == userId;

    private async Task<AgendamentoVisitaDto> MapearDtoAsync(
        AgendamentoVisita visita,
        string? avisoSync,
        CancellationToken cancellationToken)
    {
        var lista = await MapearListaDtosAsync([visita], cancellationToken);
        return avisoSync is null ? lista[0] : lista[0] with { AvisoSincronizacaoGoogle = avisoSync };
    }

    private async Task<List<AgendamentoVisitaDto>> MapearListaDtosAsync(
        IReadOnlyList<AgendamentoVisita> visitas,
        CancellationToken cancellationToken)
    {
        if (visitas.Count == 0)
        {
            return [];
        }

        var userIds = visitas
            .SelectMany(v => new[] { v.VeterinarioId, v.ProprietarioId })
            .Distinct()
            .ToArray();

        var usuariosResult = await _identidadeModuleApi.ObterResumosUsuariosAsync(userIds, cancellationToken);
        var usuarios = usuariosResult.IsSuccess
            ? usuariosResult.Value
            : new Dictionary<Guid, UsuarioResumoDto>();

        var nomesAnimais = new Dictionary<Guid, string>();
        var animalIds = visitas
            .Where(v => v.AnimalId.HasValue)
            .Select(v => v.AnimalId!.Value)
            .Distinct()
            .ToArray();

        if (animalIds.Length > 0)
        {
            var animaisRes = await _animaisModuleApi.ListarResumosAnimaisAsync(animalIds, cancellationToken);
            if (animaisRes.IsSuccess)
            {
                foreach (var animal in animaisRes.Value)
                {
                    nomesAnimais[animal.Id] = animal.Nome;
                }
            }
        }

        return visitas.Select(v => new AgendamentoVisitaDto(
            Id: v.Id,
            VeterinarioId: v.VeterinarioId,
            NomeVeterinario: usuarios.TryGetValue(v.VeterinarioId, out var vet) ? vet.NomeCompleto : "Veterinário",
            ProprietarioId: v.ProprietarioId,
            NomeProprietario: usuarios.TryGetValue(v.ProprietarioId, out var prop) ? prop.NomeCompleto : "Proprietário",
            AnimalId: v.AnimalId,
            NomeAnimal: v.AnimalId.HasValue && nomesAnimais.TryGetValue(v.AnimalId.Value, out var nomeAnimal) ? nomeAnimal : null,
            Titulo: v.Titulo,
            Descricao: v.Descricao,
            LocalPropriedade: v.LocalPropriedade,
            InicioUtc: v.InicioUtc,
            FimUtc: v.FimUtc,
            Status: v.Status,
            GoogleEventId: v.GoogleEventId,
            DataCriacaoUtc: v.DataCriacaoUtc)).ToList();
    }
}

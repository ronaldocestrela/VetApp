using System.ComponentModel.DataAnnotations;

namespace VetApp.Shared.Contracts.Agenda;

/// <summary>
/// Dados de entrada para criação de um agendamento de visita ou retorno veterinário.
/// </summary>
public sealed class CriarAgendamentoVisitaRequest
{
    /// <summary>
    /// Identificador do proprietário cuja propriedade será visitada.
    /// </summary>
    [Required(ErrorMessage = "O proprietário é obrigatório.")]
    public Guid ProprietarioId { get; set; }

    /// <summary>
    /// Identificador opcional do animal foco da visita ou retorno.
    /// </summary>
    public Guid? AnimalId { get; set; }

    /// <summary>
    /// Título resumido da visita (obrigatório, máximo 150 caracteres).
    /// </summary>
    [Required(ErrorMessage = "O título da visita é obrigatório.")]
    [StringLength(150, ErrorMessage = "O título deve ter no máximo 150 caracteres.")]
    public string Titulo { get; set; } = string.Empty;

    /// <summary>
    /// Descrição detalhada ou orientações para a visita (opcional, máximo 500 caracteres).
    /// </summary>
    [StringLength(500, ErrorMessage = "A descrição deve ter no máximo 500 caracteres.")]
    public string? Descricao { get; set; }

    /// <summary>
    /// Endereço ou nome da propriedade onde ocorrerá a visita (opcional, máximo 300 caracteres).
    /// </summary>
    [StringLength(300, ErrorMessage = "O local da propriedade deve ter no máximo 300 caracteres.")]
    public string? LocalPropriedade { get; set; }

    /// <summary>
    /// Data e hora UTC de início da visita.
    /// </summary>
    public DateTime InicioUtc { get; set; }

    /// <summary>
    /// Data e hora UTC de término da visita (deve ser posterior a <see cref="InicioUtc"/>).
    /// </summary>
    public DateTime FimUtc { get; set; }
}

/// <summary>
/// Dados de entrada para atualização de um agendamento de visita existente.
/// </summary>
public sealed class AtualizarAgendamentoVisitaRequest
{
    /// <summary>
    /// Identificador opcional do animal foco da visita.
    /// </summary>
    public Guid? AnimalId { get; set; }

    /// <summary>
    /// Título resumido da visita (obrigatório, máximo 150 caracteres).
    /// </summary>
    [Required(ErrorMessage = "O título da visita é obrigatório.")]
    [StringLength(150, ErrorMessage = "O título deve ter no máximo 150 caracteres.")]
    public string Titulo { get; set; } = string.Empty;

    /// <summary>
    /// Descrição detalhada da visita (opcional, máximo 500 caracteres).
    /// </summary>
    [StringLength(500, ErrorMessage = "A descrição deve ter no máximo 500 caracteres.")]
    public string? Descricao { get; set; }

    /// <summary>
    /// Local da propriedade (opcional, máximo 300 caracteres).
    /// </summary>
    [StringLength(300, ErrorMessage = "O local da propriedade deve ter no máximo 300 caracteres.")]
    public string? LocalPropriedade { get; set; }

    /// <summary>
    /// Data e hora UTC de início da visita.
    /// </summary>
    public DateTime InicioUtc { get; set; }

    /// <summary>
    /// Data e hora UTC de término da visita (deve ser posterior a <see cref="InicioUtc"/>).
    /// </summary>
    public DateTime FimUtc { get; set; }
}

/// <summary>
/// Dados de entrada para alteração do status de uma visita agendada.
/// </summary>
public sealed class AtualizarStatusVisitaRequest
{
    /// <summary>
    /// Novo status desejado para a visita.
    /// </summary>
    public StatusVisita Status { get; set; }
}

/// <summary>
/// Representação detalhada de uma visita ou retorno agendado.
/// </summary>
/// <param name="Id">Identificador único do agendamento.</param>
/// <param name="VeterinarioId">Identificador do médico veterinário responsável.</param>
/// <param name="NomeVeterinario">Nome completo do médico veterinário.</param>
/// <param name="ProprietarioId">Identificador do proprietário atendido.</param>
/// <param name="NomeProprietario">Nome completo do proprietário.</param>
/// <param name="AnimalId">Identificador opcional do animal associado.</param>
/// <param name="NomeAnimal">Nome do animal associado, quando informado.</param>
/// <param name="Titulo">Título da visita.</param>
/// <param name="Descricao">Descrição ou observações.</param>
/// <param name="LocalPropriedade">Local ou endereço da propriedade.</param>
/// <param name="InicioUtc">Data e hora UTC de início.</param>
/// <param name="FimUtc">Data e hora UTC de término.</param>
/// <param name="Status">Status atual da visita.</param>
/// <param name="GoogleEventId">Identificador do evento sincronizado no Google Calendar, quando existente.</param>
/// <param name="DataCriacaoUtc">Data e hora UTC de criação do agendamento.</param>
/// <param name="AvisoSincronizacaoGoogle">Aviso não bloqueante caso a sincronização com o Google Calendar tenha falhado.</param>
public sealed record AgendamentoVisitaDto(
    Guid Id,
    Guid VeterinarioId,
    string NomeVeterinario,
    Guid ProprietarioId,
    string NomeProprietario,
    Guid? AnimalId,
    string? NomeAnimal,
    string Titulo,
    string? Descricao,
    string? LocalPropriedade,
    DateTime InicioUtc,
    DateTime FimUtc,
    StatusVisita Status,
    string? GoogleEventId,
    DateTimeOffset DataCriacaoUtc,
    string? AvisoSincronizacaoGoogle = null);

/// <summary>
/// Estado atual da integração opcional com Google Calendar para o usuário autenticado.
/// </summary>
/// <param name="GoogleOAuthConfigurado">Indica se a API possui credenciais Google OAuth configuradas no ambiente.</param>
/// <param name="Conectado">Indica se o usuário possui tokens ativos vinculados ao Google Calendar.</param>
/// <param name="CalendarId">Identificador do calendário alvo (ex.: <c>primary</c>).</param>
/// <param name="ExpiraEmUtc">Instante UTC de expiração do access token atual, quando conectado.</param>
public sealed record StatusIntegracaoGoogleDto(
    bool GoogleOAuthConfigurado,
    bool Conectado,
    string? CalendarId = null,
    DateTimeOffset? ExpiraEmUtc = null);

/// <summary>
/// Resposta contendo a URL de autorização OAuth 2.0 do Google Calendar.
/// </summary>
/// <param name="AuthorizationUrl">URL completa do Google para consentimento OAuth 2.0.</param>
public sealed record GoogleConectarResponseDto(string AuthorizationUrl);

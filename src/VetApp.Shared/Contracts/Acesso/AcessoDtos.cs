using VetApp.Shared.Contracts.Animais;

namespace VetApp.Shared.Contracts.Acesso;

/// <summary>
/// Requisição do proprietário para gerar um código de convite temporário (24h) de acesso a um animal.
/// </summary>
/// <param name="AnimalId">Identificador único do animal a ser compartilhado.</param>
public sealed record GerarConviteAcessoRequest(Guid AnimalId);

/// <summary>
/// Representação de um convite de acesso gerado pelo proprietário para compartilhamento com um veterinário.
/// </summary>
/// <param name="Id">Identificador único do convite.</param>
/// <param name="AnimalId">Identificador único do animal vinculado ao convite.</param>
/// <param name="NomeAnimal">Nome do animal para exibição contextual na interface.</param>
/// <param name="CodigoAcesso">Código alfanumérico único de 8 caracteres em maiúsculo.</param>
/// <param name="DataCriacaoUtc">Data e hora UTC de geração do convite.</param>
/// <param name="ExpiraEmUtc">Data e hora UTC de expiração do convite (24h após a geração).</param>
/// <param name="Utilizado">Indica se o código já foi resgatado por um veterinário.</param>
public sealed record ConviteAcessoDto(
    Guid Id,
    Guid AnimalId,
    string NomeAnimal,
    string CodigoAcesso,
    DateTime DataCriacaoUtc,
    DateTime ExpiraEmUtc,
    bool Utilizado);

/// <summary>
/// Requisição do médico veterinário para resgatar um código de acesso gerado pelo proprietário.
/// </summary>
/// <param name="CodigoAcesso">Código alfanumérico de 8 caracteres informado pelo proprietário.</param>
public sealed record ResgatarConviteAcessoRequest(string CodigoAcesso);

/// <summary>
/// Representação de uma permissão de acesso (ativa ou revogada) concedida a um médico veterinário.
/// </summary>
/// <param name="Id">Identificador único do registro de acesso.</param>
/// <param name="AnimalId">Identificador único do animal autorizado.</param>
/// <param name="VeterinarioId">Identificador único do médico veterinário.</param>
/// <param name="NomeVeterinario">Nome completo do médico veterinário.</param>
/// <param name="EmailVeterinario">Endereço de e-mail do médico veterinário.</param>
/// <param name="Crmv">Número de registro no CRMV do médico veterinário.</param>
/// <param name="UfCrmv">UF de emissão do CRMV do médico veterinário.</param>
/// <param name="DataConcessaoUtc">Data e hora UTC da concessão do acesso.</param>
/// <param name="DataRevogacaoUtc">Data e hora UTC da revogação do acesso, quando revogado.</param>
/// <param name="Ativo">Indica se a permissão de acesso está ativa no momento.</param>
public sealed record AcessoVeterinarioDto(
    Guid Id,
    Guid AnimalId,
    Guid VeterinarioId,
    string NomeVeterinario,
    string EmailVeterinario,
    string? Crmv,
    string? UfCrmv,
    DateTime DataConcessaoUtc,
    DateTime? DataRevogacaoUtc,
    bool Ativo);

/// <summary>
/// Representação de um animal autorizado exibido na lista de pacientes do médico veterinário.
/// </summary>
/// <param name="AcessoId">Identificador único da permissão de acesso ativa.</param>
/// <param name="AnimalId">Identificador único do animal autorizado.</param>
/// <param name="NomeAnimal">Nome ou identificação do animal.</param>
/// <param name="Especie">Espécie do animal de grande porte.</param>
/// <param name="Raca">Raça do animal, quando informada.</param>
/// <param name="ProprietarioId">Identificador único do proprietário dono do animal.</param>
/// <param name="NomeProprietario">Nome completo do proprietário dono do animal.</param>
/// <param name="DataConcessaoUtc">Data e hora UTC em que o acesso foi concedido ao veterinário.</param>
/// <param name="ProprietarioCadastroPendente">Indica se o proprietário do animal ainda não ativou sua conta no VetApp.</param>
/// <param name="PodeEditarAnimal">Indica se o veterinário autenticado pode editar/inativar o animal (somente enquanto o proprietário estiver pendente e o animal tiver sido cadastrado por este veterinário).</param>
public sealed record PacienteAutorizadoDto(
    Guid AcessoId,
    Guid AnimalId,
    string NomeAnimal,
    EspecieAnimal Especie,
    string? Raca,
    Guid ProprietarioId,
    string NomeProprietario,
    DateTime DataConcessaoUtc,
    bool ProprietarioCadastroPendente = false,
    bool PodeEditarAnimal = false);

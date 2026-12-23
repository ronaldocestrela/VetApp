using VetApp.Shared.Contracts.Animais;

namespace VetApp.Shared.Contracts.Acesso;

/// <summary>
/// Nível de permissão concedido por um proprietário a um médico veterinário sobre um animal.
/// </summary>
public enum NivelPermissaoAcesso
{
    /// <summary>
    /// Permite visualizar ficha do animal, vacinas e histórico clínico, bloqueando criação ou alteração de registros.
    /// </summary>
    SomenteLeitura = 1,

    /// <summary>
    /// Permite visualizar e registrar novos atendimentos clínicos e aplicações sanitárias.
    /// </summary>
    EdicaoTotal = 2
}

/// <summary>
/// Estado do ciclo de vida de uma solicitação rápida de acesso aberta por um médico veterinário.
/// </summary>
public enum StatusSolicitacaoAcesso
{
    /// <summary>
    /// Solicitação aguardando decisão do proprietário.
    /// </summary>
    Pendente = 1,

    /// <summary>
    /// Solicitação aprovada pelo proprietário com liberação de acesso.
    /// </summary>
    Aprovada = 2,

    /// <summary>
    /// Solicitação recusada pelo proprietário.
    /// </summary>
    Recusada = 3
}

/// <summary>
/// Requisição do proprietário para gerar um código de convite temporário (24h) de acesso a um animal.
/// </summary>
/// <param name="AnimalId">Identificador único do animal a ser compartilhado.</param>
/// <param name="NivelPermissao">Nível de permissão que será concedido no resgate do convite (padrão: <see cref="NivelPermissaoAcesso.EdicaoTotal"/>).</param>
public sealed record GerarConviteAcessoRequest(
    Guid AnimalId,
    NivelPermissaoAcesso NivelPermissao = NivelPermissaoAcesso.EdicaoTotal);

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
/// <param name="NivelPermissao">Nível de permissão vinculado ao convite.</param>
public sealed record ConviteAcessoDto(
    Guid Id,
    Guid AnimalId,
    string NomeAnimal,
    string CodigoAcesso,
    DateTime DataCriacaoUtc,
    DateTime ExpiraEmUtc,
    bool Utilizado,
    NivelPermissaoAcesso NivelPermissao = NivelPermissaoAcesso.EdicaoTotal);

/// <summary>
/// Requisição do médico veterinário para resgatar um código de acesso gerado pelo proprietário.
/// </summary>
/// <param name="CodigoAcesso">Código alfanumérico de 8 caracteres informado pelo proprietário.</param>
public sealed record ResgatarConviteAcessoRequest(string CodigoAcesso);

/// <summary>
/// Requisição do proprietário para alterar o nível de permissão de um acesso ativo.
/// </summary>
/// <param name="NivelPermissao">Novo nível de permissão a ser aplicado.</param>
public sealed record AtualizarPermissaoAcessoRequest(NivelPermissaoAcesso NivelPermissao);

/// <summary>
/// Dados resumidos de um médico veterinário retornados na busca por e-mail ou CRMV/UF para concessão direta de acesso.
/// </summary>
/// <param name="VeterinarioId">Identificador único do médico veterinário.</param>
/// <param name="NomeCompleto">Nome completo do médico veterinário.</param>
/// <param name="Email">Endereço de e-mail cadastrado.</param>
/// <param name="Crmv">Número de registro no CRMV.</param>
/// <param name="UfCrmv">UF de emissão do CRMV.</param>
public sealed record VeterinarioBuscaDto(
    Guid VeterinarioId,
    string NomeCompleto,
    string Email,
    string? Crmv,
    string? UfCrmv);

/// <summary>
/// Requisição do proprietário para conceder acesso direto a um médico veterinário sem uso de código temporário.
/// </summary>
/// <param name="AnimalId">Identificador único do animal a ser compartilhado.</param>
/// <param name="VeterinarioId">Identificador único do médico veterinário que receberá o acesso.</param>
/// <param name="NivelPermissao">Nível de permissão concedido (padrão: <see cref="NivelPermissaoAcesso.EdicaoTotal"/>).</param>
public sealed record ConcederAcessoDiretoRequest(
    Guid AnimalId,
    Guid VeterinarioId,
    NivelPermissaoAcesso NivelPermissao = NivelPermissaoAcesso.EdicaoTotal);

/// <summary>
/// Requisição do médico veterinário para abrir uma solicitação rápida de acesso junto a um proprietário.
/// </summary>
/// <param name="IdentificadorProprietario">E-mail ou telefone do proprietário cadastrado no VetApp; opcional quando <paramref name="AnimalId"/> for informado (ex.: leitura de QR Code individual).</param>
/// <param name="AnimalId">Identificador opcional de um animal específico; quando nulo, o proprietário escolherá os animais na aprovação.</param>
/// <param name="NivelSolicitado">Nível de permissão solicitado pelo veterinário.</param>
public sealed record CriarSolicitacaoAcessoRequest(
    string? IdentificadorProprietario = null,
    Guid? AnimalId = null,
    NivelPermissaoAcesso NivelSolicitado = NivelPermissaoAcesso.EdicaoTotal);

/// <summary>
/// Requisição do proprietário para aprovar uma solicitação de acesso pendente.
/// </summary>
/// <param name="AnimalIds">Lista de animais selecionados pelo proprietário quando a solicitação não especifica um animal.</param>
/// <param name="LiberarTodosAnimais">Quando <c>true</c> e a solicitação não especifica um animal, libera todos os animais ativos do proprietário.</param>
/// <param name="NivelPermissaoAprovado">Nível de permissão efetivamente aprovado; quando nulo, mantém o nível solicitado pelo veterinário.</param>
public sealed record AprovarSolicitacaoAcessoRequest(
    IReadOnlyList<Guid>? AnimalIds = null,
    bool LiberarTodosAnimais = false,
    NivelPermissaoAcesso? NivelPermissaoAprovado = null);

/// <summary>
/// Representação de uma solicitação de acesso aberta por um médico veterinário para aprovação do proprietário.
/// </summary>
/// <param name="Id">Identificador único da solicitação.</param>
/// <param name="AnimalId">Identificador do animal específico, quando informado na solicitação.</param>
/// <param name="NomeAnimal">Nome do animal específico, quando aplicável.</param>
/// <param name="ProprietarioId">Identificador do proprietário destinatário da solicitação.</param>
/// <param name="VeterinarioId">Identificador do médico veterinário solicitante.</param>
/// <param name="NomeVeterinario">Nome completo do médico veterinário solicitante.</param>
/// <param name="EmailVeterinario">E-mail do médico veterinário solicitante.</param>
/// <param name="Crmv">CRMV do médico veterinário solicitante.</param>
/// <param name="UfCrmv">UF do CRMV do médico veterinário solicitante.</param>
/// <param name="NivelSolicitado">Nível de permissão solicitado pelo veterinário.</param>
/// <param name="Status">Status atual da solicitação.</param>
/// <param name="DataSolicitacaoUtc">Data e hora UTC de criação da solicitação.</param>
/// <param name="DataDecisaoUtc">Data e hora UTC da aprovação ou recusa, quando decidida.</param>
public sealed record SolicitacaoAcessoDto(
    Guid Id,
    Guid? AnimalId,
    string? NomeAnimal,
    Guid ProprietarioId,
    Guid VeterinarioId,
    string NomeVeterinario,
    string EmailVeterinario,
    string? Crmv,
    string? UfCrmv,
    NivelPermissaoAcesso NivelSolicitado,
    StatusSolicitacaoAcesso Status,
    DateTime DataSolicitacaoUtc,
    DateTime? DataDecisaoUtc);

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
/// <param name="NivelPermissao">Nível de permissão concedido ao médico veterinário.</param>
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
    bool Ativo,
    NivelPermissaoAcesso NivelPermissao = NivelPermissaoAcesso.EdicaoTotal);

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
/// <param name="NivelPermissao">Nível de permissão ativo concedido ao médico veterinário sobre este animal.</param>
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
    bool PodeEditarAnimal = false,
    NivelPermissaoAcesso NivelPermissao = NivelPermissaoAcesso.EdicaoTotal);

/// <summary>
/// Resumo de um animal autorizado exibido dentro de um agrupamento por propriedade no painel multi-propriedades do veterinário.
/// </summary>
/// <param name="AcessoId">Identificador único da permissão de acesso ativa.</param>
/// <param name="AnimalId">Identificador único do animal autorizado.</param>
/// <param name="NomeAnimal">Nome ou identificação do animal.</param>
/// <param name="Especie">Espécie do animal de grande porte.</param>
/// <param name="Raca">Raça do animal, quando informada.</param>
/// <param name="DataConcessaoUtc">Data e hora UTC em que o acesso foi concedido ao veterinário.</param>
/// <param name="NivelPermissao">Nível de permissão ativo concedido ao médico veterinário sobre este animal.</param>
/// <param name="PodeEditarAnimal">Indica se o veterinário autenticado pode editar/inativar o animal (proprietário pendente cadastrado por este veterinário).</param>
/// <param name="TotalVacinasVencidas">Quantidade de vacinas ou vermífugos vencidos do animal.</param>
/// <param name="TotalVacinasProximas">Quantidade de vacinas ou vermífugos próximos do vencimento (janela de 30 dias).</param>
/// <param name="TotalPendenciasSanitarias">Total de pendências sanitárias do animal (vencidas + próximas).</param>
/// <param name="UltimoAtendimentoUtc">Data e hora UTC do último atendimento clínico registrado para o animal, quando houver.</param>
public sealed record PacientePropriedadeResumoDto(
    Guid AcessoId,
    Guid AnimalId,
    string NomeAnimal,
    EspecieAnimal Especie,
    string? Raca,
    DateTime DataConcessaoUtc,
    NivelPermissaoAcesso NivelPermissao,
    bool PodeEditarAnimal,
    int TotalVacinasVencidas,
    int TotalVacinasProximas,
    int TotalPendenciasSanitarias,
    DateTime? UltimoAtendimentoUtc);

/// <summary>
/// Agrupamento de pacientes autorizados por propriedade/proprietário para o painel multi-propriedades do veterinário.
/// </summary>
/// <param name="ProprietarioId">Identificador único do proprietário responsável pela propriedade.</param>
/// <param name="NomeProprietario">Nome completo do proprietário.</param>
/// <param name="NomePropriedade">Nome da fazenda, sítio ou propriedade rural, quando cadastrado.</param>
/// <param name="Cidade">Cidade onde se localiza a propriedade, quando informada.</param>
/// <param name="Estado">Sigla da Unidade Federativa (UF) da propriedade, quando informada.</param>
/// <param name="ProprietarioCadastroPendente">Indica se o proprietário ainda não ativou sua conta no VetApp.</param>
/// <param name="TotalAnimais">Quantidade total de animais ativos autorizados nesta propriedade.</param>
/// <param name="TotalVacinasVencidas">Soma de vacinas/vermífugos vencidos entre os animais autorizados da propriedade.</param>
/// <param name="TotalVacinasProximas">Soma de vacinas/vermífugos próximos do vencimento entre os animais autorizados da propriedade.</param>
/// <param name="TotalPendenciasSanitarias">Total consolidado de pendências sanitárias (vencidas + próximas) na propriedade.</param>
/// <param name="UltimoAtendimentoUtc">Data e hora UTC do atendimento clínico mais recente realizado em qualquer animal autorizado da propriedade.</param>
/// <param name="Animais">Lista ordenada de animais autorizados pertencentes à propriedade.</param>
public sealed record PropriedadePacientesDto(
    Guid ProprietarioId,
    string NomeProprietario,
    string? NomePropriedade,
    string? Cidade,
    string? Estado,
    bool ProprietarioCadastroPendente,
    int TotalAnimais,
    int TotalVacinasVencidas,
    int TotalVacinasProximas,
    int TotalPendenciasSanitarias,
    DateTime? UltimoAtendimentoUtc,
    IReadOnlyList<PacientePropriedadeResumoDto> Animais);

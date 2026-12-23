using System.ComponentModel.DataAnnotations;

namespace VetApp.Shared.Contracts.Identidade;

/// <summary>
/// Dados necessários para registrar um novo usuário com perfil de proprietário.
/// </summary>
public sealed class RegistrarProprietarioRequest
{
    /// <summary>
    /// Nome completo do proprietário (obrigatório, máximo 150 caracteres).
    /// </summary>
    [Required(ErrorMessage = "O nome completo é obrigatório.")]
    [StringLength(150, ErrorMessage = "O nome completo deve ter no máximo 150 caracteres.")]
    public string NomeCompleto { get; set; } = string.Empty;

    /// <summary>
    /// Endereço de e-mail utilizado como credencial de acesso.
    /// </summary>
    [Required(ErrorMessage = "O e-mail é obrigatório.")]
    [EmailAddress(ErrorMessage = "Informe um endereço de e-mail válido.")]
    [StringLength(256, ErrorMessage = "O e-mail deve ter no máximo 256 caracteres.")]
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Telefone de contato do proprietário (obrigatório, máximo 20 caracteres).
    /// </summary>
    [Required(ErrorMessage = "O telefone é obrigatório.")]
    [StringLength(20, ErrorMessage = "O telefone deve ter no máximo 20 caracteres.")]
    public string Telefone { get; set; } = string.Empty;

    /// <summary>
    /// Senha de acesso do usuário.
    /// </summary>
    [Required(ErrorMessage = "A senha é obrigatória.")]
    [MinLength(8, ErrorMessage = "A senha deve ter no mínimo 8 caracteres.")]
    public string Senha { get; set; } = string.Empty;

    /// <summary>
    /// Nome da fazenda, sítio ou propriedade rural (opcional, máximo 150 caracteres).
    /// </summary>
    [StringLength(150, ErrorMessage = "O nome da propriedade deve ter no máximo 150 caracteres.")]
    public string? NomePropriedade { get; set; }

    /// <summary>
    /// Endereço da propriedade rural (opcional, máximo 300 caracteres).
    /// </summary>
    [StringLength(300, ErrorMessage = "O endereço da propriedade deve ter no máximo 300 caracteres.")]
    public string? EnderecoPropriedade { get; set; }

    /// <summary>
    /// Cidade onde se localiza a propriedade (opcional, máximo 100 caracteres).
    /// </summary>
    [StringLength(100, ErrorMessage = "A cidade deve ter no máximo 100 caracteres.")]
    public string? Cidade { get; set; }

    /// <summary>
    /// Sigla da Unidade Federativa (UF) da propriedade (opcional, 2 caracteres).
    /// </summary>
    [StringLength(2, MinimumLength = 2, ErrorMessage = "O estado (UF) deve conter exatamente 2 letras.")]
    public string? Estado { get; set; }
}

/// <summary>
/// Dados necessários para registrar um novo usuário com perfil de médico veterinário.
/// </summary>
public sealed class RegistrarVeterinarioRequest
{
    /// <summary>
    /// Nome completo do médico veterinário (obrigatório, máximo 150 caracteres).
    /// </summary>
    [Required(ErrorMessage = "O nome completo é obrigatório.")]
    [StringLength(150, ErrorMessage = "O nome completo deve ter no máximo 150 caracteres.")]
    public string NomeCompleto { get; set; } = string.Empty;

    /// <summary>
    /// Endereço de e-mail utilizado como credencial de acesso.
    /// </summary>
    [Required(ErrorMessage = "O e-mail é obrigatório.")]
    [EmailAddress(ErrorMessage = "Informe um endereço de e-mail válido.")]
    [StringLength(256, ErrorMessage = "O e-mail deve ter no máximo 256 caracteres.")]
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Telefone de contato do veterinário (obrigatório, máximo 20 caracteres).
    /// </summary>
    [Required(ErrorMessage = "O telefone é obrigatório.")]
    [StringLength(20, ErrorMessage = "O telefone deve ter no máximo 20 caracteres.")]
    public string Telefone { get; set; } = string.Empty;

    /// <summary>
    /// Senha de acesso do usuário.
    /// </summary>
    [Required(ErrorMessage = "A senha é obrigatória.")]
    [MinLength(8, ErrorMessage = "A senha deve ter no mínimo 8 caracteres.")]
    public string Senha { get; set; } = string.Empty;

    /// <summary>
    /// Número de registro no Conselho Regional de Medicina Veterinária (obrigatório, máximo 30 caracteres).
    /// </summary>
    [Required(ErrorMessage = "O número do CRMV é obrigatório.")]
    [StringLength(30, ErrorMessage = "O CRMV deve ter no máximo 30 caracteres.")]
    public string Crmv { get; set; } = string.Empty;

    /// <summary>
    /// Sigla da Unidade Federativa (UF) de emissão do CRMV (obrigatório, 2 caracteres).
    /// </summary>
    [Required(ErrorMessage = "A UF do CRMV é obrigatória.")]
    [StringLength(2, MinimumLength = 2, ErrorMessage = "A UF do CRMV deve conter exatamente 2 letras.")]
    public string UfCrmv { get; set; } = string.Empty;
}

/// <summary>
/// Credenciais enviadas para autenticação via e-mail e senha.
/// </summary>
public sealed class LoginRequest
{
    /// <summary>
    /// Endereço de e-mail cadastrado.
    /// </summary>
    [Required(ErrorMessage = "O e-mail é obrigatório.")]
    [EmailAddress(ErrorMessage = "Informe um endereço de e-mail válido.")]
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Senha cadastrada do usuário.
    /// </summary>
    [Required(ErrorMessage = "A senha é obrigatória.")]
    public string Senha { get; set; } = string.Empty;
}

/// <summary>
/// Resposta padronizada de autenticação contendo o token JWT e o resumo do usuário autenticado.
/// </summary>
/// <param name="AccessToken">Token JWT assinado com HMAC-SHA256.</param>
/// <param name="ExpiraEmUtc">Instante UTC de expiração do token JWT.</param>
/// <param name="Usuario">Dados básicos do usuário autenticado.</param>
/// <param name="CadastroPendenteReivindicado">Indica se o registro ativou automaticamente um pré-cadastro pendente feito por um veterinário.</param>
public sealed record AuthResponseDto(
    string AccessToken,
    DateTimeOffset ExpiraEmUtc,
    UsuarioResumoDto Usuario,
    bool CadastroPendenteReivindicado = false);

/// <summary>
/// Resumo dos dados de identificação de um usuário autenticado.
/// </summary>
/// <param name="Id">Identificador único do usuário.</param>
/// <param name="NomeCompleto">Nome completo do usuário.</param>
/// <param name="Email">E-mail do usuário.</param>
/// <param name="TipoPerfil">Tipo de perfil (<see cref="TipoPerfilUsuario"/>).</param>
/// <param name="Role">Role principal atribuída ao usuário.</param>
/// <param name="Crmv">Número do CRMV, quando aplicável ao perfil veterinário.</param>
/// <param name="UfCrmv">UF do CRMV, quando aplicável ao perfil veterinário.</param>
/// <param name="CadastroPendente">Indica se trata de um proprietário pré-cadastrado por veterinário que ainda não ativou sua conta.</param>
/// <param name="NomePropriedade">Nome da fazenda, sítio ou propriedade rural, quando aplicável ao perfil proprietário.</param>
/// <param name="Cidade">Cidade da propriedade, quando informada.</param>
/// <param name="Estado">Sigla da Unidade Federativa (UF) da propriedade, quando informada.</param>
/// <param name="StatusPlano">Status efetivo do plano ou período de teste gratuito do usuário.</param>
/// <param name="DataFimTrialUtc">Instante UTC de término do período de teste gratuito de 14 dias.</param>
/// <param name="DiasRestantesTrial">Quantidade de dias restantes no período de teste gratuito (0 quando expirado ou plano ativo).</param>
public sealed record UsuarioResumoDto(
    Guid Id,
    string NomeCompleto,
    string Email,
    TipoPerfilUsuario TipoPerfil,
    string Role,
    string? Crmv = null,
    string? UfCrmv = null,
    bool CadastroPendente = false,
    string? NomePropriedade = null,
    string? Cidade = null,
    string? Estado = null,
    StatusPlano StatusPlano = StatusPlano.Trial,
    DateTime? DataFimTrialUtc = null,
    int DiasRestantesTrial = 0);

/// <summary>
/// Dados informados pelo médico veterinário para pré-cadastrar um proprietário que ainda não possui conta no VetApp.
/// </summary>
/// <param name="NomeCompleto">Nome completo do proprietário (obrigatório, máximo de 150 caracteres).</param>
/// <param name="Telefone">Telefone/WhatsApp de contato do proprietário (obrigatório, 10 a 15 dígitos após normalização).</param>
/// <param name="Email">Endereço de e-mail do proprietário (opcional, máximo de 256 caracteres).</param>
/// <param name="NomePropriedade">Nome da fazenda, sítio ou propriedade rural (opcional, máximo de 150 caracteres).</param>
/// <param name="EnderecoPropriedade">Endereço da propriedade rural (opcional, máximo de 300 caracteres).</param>
/// <param name="Cidade">Cidade onde se localiza a propriedade (opcional, máximo de 100 caracteres).</param>
/// <param name="Estado">Sigla da Unidade Federativa (UF) da propriedade (opcional, 2 caracteres).</param>
public sealed record ProprietarioPendenteRequest(
    string NomeCompleto,
    string Telefone,
    string? Email = null,
    string? NomePropriedade = null,
    string? EnderecoPropriedade = null,
    string? Cidade = null,
    string? Estado = null);

/// <summary>
/// Representação de um proprietário pré-cadastrado por veterinário aguardando ativação de conta.
/// </summary>
/// <param name="Id">Identificador único do proprietário (mesmo <c>UserId</c> que será mantido após a ativação).</param>
/// <param name="NomeCompleto">Nome completo do proprietário.</param>
/// <param name="Telefone">Telefone de contato do proprietário.</param>
/// <param name="Email">E-mail do proprietário, quando informado.</param>
/// <param name="NomePropriedade">Nome da fazenda ou propriedade, quando informado.</param>
/// <param name="Cidade">Cidade da propriedade, quando informada.</param>
/// <param name="Estado">UF da propriedade, quando informada.</param>
/// <param name="CadastroPendente">Indica se a conta ainda aguarda ativação pelo proprietário.</param>
public sealed record ProprietarioPendenteDto(
    Guid Id,
    string NomeCompleto,
    string Telefone,
    string? Email,
    string? NomePropriedade,
    string? Cidade,
    string? Estado,
    bool CadastroPendente);

/// <summary>
/// Dados complementares do perfil de proprietário.
/// </summary>
/// <param name="NomePropriedade">Nome da fazenda ou propriedade.</param>
/// <param name="EnderecoPropriedade">Endereço completo da propriedade.</param>
/// <param name="Cidade">Cidade da propriedade.</param>
/// <param name="Estado">UF da propriedade.</param>
public sealed record ProprietarioPerfilDto(
    string? NomePropriedade,
    string? EnderecoPropriedade,
    string? Cidade,
    string? Estado);

/// <summary>
/// Dados complementares do perfil de médico veterinário.
/// </summary>
/// <param name="Crmv">Número de registro no CRMV.</param>
/// <param name="UfCrmv">Unidade Federativa do CRMV.</param>
/// <param name="PossuiAssinaturaVisual">Indica se o veterinário já possui uma assinatura visual (rubrica PNG) cadastrada.</param>
/// <param name="ChavePix">Chave Pix opcional cadastrada para recebimento no resumo financeiro em PDF.</param>
/// <param name="NomeBeneficiarioPix">Nome do beneficiário Pix exibido no comprovante/BR Code.</param>
/// <param name="CidadePix">Cidade do beneficiário Pix utilizada no BR Code EMVCo.</param>
public sealed record VeterinarioPerfilDto(
    string Crmv,
    string UfCrmv,
    bool PossuiAssinaturaVisual = false,
    string? ChavePix = null,
    string? NomeBeneficiarioPix = null,
    string? CidadePix = null);

/// <summary>
/// Dados enviados pelo médico veterinário para cadastrar ou atualizar suas informações de recebimento via Pix.
/// </summary>
public sealed class AtualizarDadosPixVeterinarioRequest
{
    /// <summary>
    /// Chave Pix do veterinário (CPF, CNPJ, e-mail, telefone ou chave aleatória; máximo 150 caracteres). Deixe vazio para remover.
    /// </summary>
    [StringLength(150, ErrorMessage = "A chave Pix deve ter no máximo 150 caracteres.")]
    public string? ChavePix { get; set; }

    /// <summary>
    /// Nome do beneficiário Pix exibido no comprovante e BR Code (máximo 150 caracteres).
    /// </summary>
    [StringLength(150, ErrorMessage = "O nome do beneficiário Pix deve ter no máximo 150 caracteres.")]
    public string? NomeBeneficiarioPix { get; set; }

    /// <summary>
    /// Cidade do beneficiário Pix para o padrão EMVCo (opcional, máximo 60 caracteres; fallback <c>BRASIL</c>).
    /// </summary>
    [StringLength(60, ErrorMessage = "A cidade Pix deve ter no máximo 60 caracteres.")]
    public string? CidadePix { get; set; }
}

/// <summary>
/// Estado atualizado da assinatura visual (rubrica) do médico veterinário após envio ou consulta.
/// </summary>
/// <param name="PossuiAssinaturaVisual">Indica se há uma assinatura visual ativa armazenada.</param>
/// <param name="TamanhoBytes">Tamanho em bytes da imagem PNG armazenada.</param>
/// <param name="ContentType">Tipo MIME do arquivo armazenado (sempre <c>image/png</c>).</param>
public sealed record VeterinarioAssinaturaStatusDto(
    bool PossuiAssinaturaVisual,
    long TamanhoBytes,
    string ContentType);

/// <summary>
/// Representa o perfil completo do usuário autenticado retornado pelo endpoint <c>GET /api/v1/auth/me</c>.
/// </summary>
/// <param name="Id">Identificador único do usuário.</param>
/// <param name="NomeCompleto">Nome completo do usuário.</param>
/// <param name="Email">Endereço de e-mail do usuário.</param>
/// <param name="Telefone">Telefone de contato do usuário.</param>
/// <param name="TipoPerfil">Tipo de perfil do usuário.</param>
/// <param name="Role">Role principal do usuário.</param>
/// <param name="Ativo">Indica se a conta está ativa.</param>
/// <param name="DataCriacaoUtc">Data e hora UTC de criação da conta.</param>
/// <param name="Proprietario">Dados complementares de proprietário, quando aplicável.</param>
/// <param name="Veterinario">Dados complementares de veterinário, quando aplicável.</param>
/// <param name="StatusPlano">Status efetivo do plano ou período de teste gratuito do usuário.</param>
/// <param name="DataInicioTrialUtc">Instante UTC de início do período de teste gratuito.</param>
/// <param name="DataFimTrialUtc">Instante UTC de término do período de teste gratuito de 14 dias.</param>
/// <param name="DiasRestantesTrial">Quantidade de dias restantes no período de teste gratuito.</param>
public sealed record UsuarioMeDto(
    Guid Id,
    string NomeCompleto,
    string Email,
    string Telefone,
    TipoPerfilUsuario TipoPerfil,
    string Role,
    bool Ativo,
    DateTimeOffset DataCriacaoUtc,
    ProprietarioPerfilDto? Proprietario = null,
    VeterinarioPerfilDto? Veterinario = null,
    StatusPlano StatusPlano = StatusPlano.Trial,
    DateTime? DataInicioTrialUtc = null,
    DateTime? DataFimTrialUtc = null,
    int DiasRestantesTrial = 0);

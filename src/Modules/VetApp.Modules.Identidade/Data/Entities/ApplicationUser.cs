using Microsoft.AspNetCore.Identity;
using VetApp.Shared.Contracts.Identidade;

namespace VetApp.Modules.Identidade.Data.Entities;

/// <summary>
/// Entidade de usuário do ASP.NET Core Identity estendida com os atributos de domínio do VetApp.
/// </summary>
public sealed class ApplicationUser : IdentityUser<Guid>
{
    /// <summary>
    /// Nome completo do usuário (obrigatório, máximo 150 caracteres).
    /// </summary>
    public string NomeCompleto { get; set; } = string.Empty;

    /// <summary>
    /// Telefone de contato do usuário (obrigatório, máximo 20 caracteres).
    /// </summary>
    public string Telefone { get; set; } = string.Empty;

    /// <summary>
    /// Telefone normalizado contendo apenas dígitos (usado para correspondência de pré-cadastros pendentes).
    /// </summary>
    public string TelefoneNormalizado { get; set; } = string.Empty;

    /// <summary>
    /// Tipo de perfil do usuário (<see cref="TipoPerfilUsuario.Proprietario"/> ou <see cref="TipoPerfilUsuario.Veterinario"/>).
    /// </summary>
    public TipoPerfilUsuario TipoPerfil { get; set; }

    /// <summary>
    /// Data e hora UTC de criação da conta.
    /// </summary>
    public DateTimeOffset DataCriacaoUtc { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Indica se a conta do usuário está ativa para autenticação.
    /// </summary>
    public bool Ativo { get; set; } = true;

    /// <summary>
    /// Indica se trata de um proprietário pré-cadastrado por um médico veterinário que ainda não ativou sua conta.
    /// </summary>
    public bool CadastroPendente { get; set; }

    /// <summary>
    /// Identificador do médico veterinário que criou o pré-cadastro pendente, quando aplicável.
    /// </summary>
    public Guid? CadastradoPorVeterinarioId { get; set; }

    /// <summary>
    /// Estado do plano ou período de teste gratuito da conta (<see cref="StatusPlano.Trial"/> por padrão).
    /// </summary>
    public StatusPlano StatusPlano { get; set; } = StatusPlano.Trial;

    /// <summary>
    /// Data e hora UTC de início do período de teste gratuito de 14 dias.
    /// </summary>
    public DateTime DataInicioTrialUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Data e hora UTC de término do período de teste gratuito (14 dias após o início).
    /// </summary>
    public DateTime DataFimTrialUtc { get; set; } = DateTime.UtcNow.AddDays(14);

    /// <summary>
    /// Calcula o status efetivo do plano no instante UTC informado, transitando <c>Trial</c> vencido para <c>Expirado</c>.
    /// </summary>
    /// <param name="utcNow">Instante UTC atual.</param>
    /// <returns>O <see cref="StatusPlano"/> efetivo.</returns>
    public StatusPlano ObterStatusPlanoEfetivo(DateTime utcNow)
    {
        if (StatusPlano == StatusPlano.Ativo)
        {
            return StatusPlano.Ativo;
        }

        if (StatusPlano == StatusPlano.Expirado || utcNow > DataFimTrialUtc)
        {
            return StatusPlano.Expirado;
        }

        return StatusPlano.Trial;
    }

    /// <summary>
    /// Calcula a quantidade de dias restantes no período de teste gratuito no instante UTC informado.
    /// </summary>
    /// <param name="utcNow">Instante UTC atual.</param>
    /// <returns>Número inteiro de dias restantes (0 quando expirado ou quando o plano já está ativo).</returns>
    public int ObterDiasRestantesTrial(DateTime utcNow)
    {
        if (ObterStatusPlanoEfetivo(utcNow) != StatusPlano.Trial)
        {
            return 0;
        }

        var restante = DataFimTrialUtc - utcNow;
        return restante <= TimeSpan.Zero ? 0 : (int)Math.Ceiling(restante.TotalDays);
    }

    /// <summary>
    /// Perfil complementar quando o usuário é proprietário.
    /// </summary>
    public ProprietarioPerfil? ProprietarioPerfil { get; set; }

    /// <summary>
    /// Perfil complementar quando o usuário é médico veterinário.
    /// </summary>
    public VeterinarioPerfil? VeterinarioPerfil { get; set; }
}

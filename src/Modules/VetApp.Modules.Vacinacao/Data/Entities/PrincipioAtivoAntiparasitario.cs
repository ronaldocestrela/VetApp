using VetApp.Shared.Contracts.Vacinacao;

namespace VetApp.Modules.Vacinacao.Data.Entities;

/// <summary>
/// Entidade do catálogo configurável de princípios ativos antiparasitários vinculados ao seu grupo químico
/// para autocomplete na interface e inferência automática no motor de rodízio.
/// </summary>
public sealed class PrincipioAtivoAntiparasitario
{
    /// <summary>
    /// Identificador único do princípio ativo no catálogo.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Nome canônico de exibição do princípio ativo (ex.: Ivermectina, Albendazol, Amitraz).
    /// </summary>
    public string Nome { get; set; } = string.Empty;

    /// <summary>
    /// Nome normalizado (sem acentos e em maiúsculas) utilizado para busca tolerante e unicidade.
    /// </summary>
    public string NomeNormalizado { get; set; } = string.Empty;

    /// <summary>
    /// Grupo químico antiparasitário ao qual o princípio ativo pertence.
    /// </summary>
    public GrupoQuimicoAntiparasitario GrupoQuimico { get; set; }

    /// <summary>
    /// Indicação principal (<see cref="TipoAplicacaoSanitaria.Vermifugo"/>, <see cref="TipoAplicacaoSanitaria.Carrapaticida"/>
    /// ou <see langword="null"/> quando endectocida/ambos).
    /// </summary>
    public TipoAplicacaoSanitaria? TipoPrincipal { get; set; }

    /// <summary>
    /// Descrição técnica resumida ou espectro de ação do princípio ativo.
    /// </summary>
    public string? Descricao { get; set; }

    /// <summary>
    /// Indica se o princípio ativo está ativo para exibição no catálogo e inferência automática.
    /// </summary>
    public bool Ativo { get; set; } = true;
}

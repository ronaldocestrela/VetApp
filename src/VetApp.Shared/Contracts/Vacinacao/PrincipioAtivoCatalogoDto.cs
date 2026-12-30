namespace VetApp.Shared.Contracts.Vacinacao;

/// <summary>
/// Representa um princípio ativo antiparasitário do catálogo de referência vinculado ao seu grupo químico.
/// </summary>
/// <param name="Id">Identificador único determinístico do princípio ativo no catálogo.</param>
/// <param name="Nome">Nome canônico do princípio ativo (ex.: Ivermectina, Albendazol, Amitraz).</param>
/// <param name="GrupoQuimico">Grupo químico antiparasitário ao qual o princípio ativo pertence.</param>
/// <param name="GrupoQuimicoRotulo">Rótulo amigável do grupo químico para exibição na interface.</param>
/// <param name="TipoPrincipal">Indicação principal (<c>Vermifugo</c>, <c>Carrapaticida</c> ou <see langword="null"/> quando endectocida/ambos).</param>
/// <param name="Descricao">Descrição técnica resumida ou espectro de ação do princípio ativo.</param>
public sealed record PrincipioAtivoCatalogoDto(
    Guid Id,
    string Nome,
    GrupoQuimicoAntiparasitario GrupoQuimico,
    string GrupoQuimicoRotulo,
    TipoAplicacaoSanitaria? TipoPrincipal,
    string? Descricao);

/// <summary>
/// Representa uma opção de grupo químico antiparasitário para componentes de seleção na interface.
/// </summary>
/// <param name="Valor">Valor enumerado de <see cref="GrupoQuimicoAntiparasitario"/>.</param>
/// <param name="Rotulo">Texto amigável de exibição do grupo químico.</param>
public sealed record GrupoQuimicoOpcaoDto(
    GrupoQuimicoAntiparasitario Valor,
    string Rotulo);

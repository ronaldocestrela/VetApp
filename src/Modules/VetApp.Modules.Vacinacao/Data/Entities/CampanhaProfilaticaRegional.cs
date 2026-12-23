using VetApp.Shared.Contracts.Animais;

namespace VetApp.Modules.Vacinacao.Data.Entities;

/// <summary>
/// Entidade persistida no schema <c>vacinacao</c> representando uma campanha profilática oficial ou recomendada por UF/região.
/// </summary>
public sealed class CampanhaProfilaticaRegional
{
    /// <summary>
    /// Identificador único da campanha profilática.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Nome oficial ou descritivo da campanha (obrigatório, máximo de 150 caracteres).
    /// </summary>
    public string NomeCampanha { get; set; } = string.Empty;

    /// <summary>
    /// Doença alvo da imunização (ex.: Brucelose, Raiva, Febre Aftosa; máximo de 100 caracteres).
    /// </summary>
    public string DoencaAlvo { get; set; } = string.Empty;

    /// <summary>
    /// Sigla da Unidade Federativa (2 letras) ou <c>BR</c> para campanhas nacionais.
    /// </summary>
    public string Uf { get; set; } = "BR";

    /// <summary>
    /// Espécie animal contemplada pela campanha.
    /// </summary>
    public EspecieAnimal EspecieAlvo { get; set; }

    /// <summary>
    /// Mês inicial da janela da campanha (1 a 12).
    /// </summary>
    public int MesInicio { get; set; }

    /// <summary>
    /// Mês final da janela da campanha (1 a 12).
    /// </summary>
    public int MesFim { get; set; }

    /// <summary>
    /// Idade mínima em meses para elegibilidade do animal (opcional).
    /// </summary>
    public int? FaixaEtariaMinMeses { get; set; }

    /// <summary>
    /// Idade máxima em meses para elegibilidade do animal (opcional).
    /// </summary>
    public int? FaixaEtariaMaxMeses { get; set; }

    /// <summary>
    /// Indica se a campanha é obrigatória conforme diretrizes sanitárias oficiais.
    /// </summary>
    public bool Obrigatoria { get; set; }

    /// <summary>
    /// Orientações técnicas adicionais sobre a campanha (opcional, máximo de 500 caracteres).
    /// </summary>
    public string? Observacoes { get; set; }

    /// <summary>
    /// Indica se a campanha está ativa no catálogo sanitário.
    /// </summary>
    public bool Ativa { get; set; } = true;
}

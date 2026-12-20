using VetApp.Shared.Contracts.AtendimentoClinico;

namespace VetApp.Modules.AtendimentoClinico.Data.Entities;

/// <summary>
/// Entidade principal que representa uma Ficha de Atendimento Clínico de Grandes Animais
/// persistida no schema isolado <c>clinico</c>.
/// </summary>
public sealed class AtendimentoClinico
{
    /// <summary>
    /// Identificador único do atendimento clínico.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador do animal atendido (referência lógica ao módulo <c>Animais</c>).
    /// </summary>
    public Guid AnimalId { get; set; }

    /// <summary>
    /// Identificador do médico veterinário responsável (referência lógica ao módulo <c>Identidade</c>).
    /// </summary>
    public Guid VeterinarioId { get; set; }

    /// <summary>
    /// Data e hora UTC em que o atendimento clínico foi realizado.
    /// </summary>
    public DateTime DataAtendimentoUtc { get; set; }

    /// <summary>
    /// Data e hora UTC em que a ficha foi persistida no sistema.
    /// </summary>
    public DateTime DataCadastroUtc { get; set; }

    // --- Anamnese Geral ---

    /// <summary>
    /// Queixa principal relatada pelo proprietário ou responsável.
    /// </summary>
    public string QueixaPrincipal { get; set; } = string.Empty;

    /// <summary>
    /// Histórico médico pregresso relevante do animal.
    /// </summary>
    public string? HistoricoMedicoPregresso { get; set; }

    /// <summary>
    /// Forma de contenção empregada durante o atendimento.
    /// </summary>
    public string? FormaContencao { get; set; }

    // --- Avaliação Geral ---

    /// <summary>
    /// Temperamento observado durante a avaliação geral.
    /// </summary>
    public Temperamento? Temperamento { get; set; }

    /// <summary>
    /// Nível de consciência observado.
    /// </summary>
    public NivelConsciencia? NivelConsciencia { get; set; }

    /// <summary>
    /// Postura corporal apresentada pelo animal.
    /// </summary>
    public Postura? Postura { get; set; }

    /// <summary>
    /// Estado nutricional / escore corporal do animal.
    /// </summary>
    public EstadoNutricional? EstadoNutricional { get; set; }

    // --- Funções Vitais ---

    /// <summary>
    /// Frequência cardíaca aferida em batimentos por minuto (bpm).
    /// </summary>
    public int? FrequenciaCardiacaBpm { get; set; }

    /// <summary>
    /// Classificação clínica da frequência cardíaca.
    /// </summary>
    public ClassificacaoFrequenciaCardiaca? ClassificacaoFC { get; set; }

    /// <summary>
    /// Frequência respiratória aferida em movimentos por minuto (mpm).
    /// </summary>
    public int? FrequenciaRespiratoriaMpm { get; set; }

    /// <summary>
    /// Classificação clínica da frequência respiratória.
    /// </summary>
    public ClassificacaoFrequenciaRespiratoria? ClassificacaoFR { get; set; }

    /// <summary>
    /// Temperatura corporal aferida em graus Celsius.
    /// </summary>
    public decimal? TemperaturaCelsius { get; set; }

    /// <summary>
    /// Classificação clínica da temperatura corporal.
    /// </summary>
    public ClassificacaoTemperatura? ClassificacaoTemp { get; set; }

    /// <summary>
    /// Avaliação do grau de hidratação.
    /// </summary>
    public string? Hidratacao { get; set; }

    /// <summary>
    /// Avaliação de coloração e umidade das mucosas.
    /// </summary>
    public string? Mucosa { get; set; }

    /// <summary>
    /// Avaliação do globo ocular.
    /// </summary>
    public string? GloboOcular { get; set; }

    /// <summary>
    /// Observações complementares de comportamento durante as funções vitais.
    /// </summary>
    public string? Comportamento { get; set; }

    /// <summary>
    /// Tempo de preenchimento capilar (TPC).
    /// </summary>
    public string? TempoPreenchimentoCapilar { get; set; }

    /// <summary>
    /// Características do pulso periférico.
    /// </summary>
    public string? Pulso { get; set; }

    // --- Exame Físico por Sistemas ---

    /// <summary>
    /// Coleção de exames físicos realizados por sistema corporal.
    /// </summary>
    public ICollection<ExameSistema> ExamesSistemas { get; set; } = new List<ExameSistema>();

    // --- Conclusão ---

    /// <summary>
    /// Suspeita clínica ou diagnóstico presuntivo.
    /// </summary>
    public string? SuspeitaClinica { get; set; }

    /// <summary>
    /// Exames complementares solicitados ou realizados.
    /// </summary>
    public string? ExamesComplementares { get; set; }

    /// <summary>
    /// Prognóstico clínico do paciente.
    /// </summary>
    public string? Prognostico { get; set; }

    /// <summary>
    /// Prescrição terapêutica e tratamentos recomendados.
    /// </summary>
    public string? PrescricaoTratamentos { get; set; }
}

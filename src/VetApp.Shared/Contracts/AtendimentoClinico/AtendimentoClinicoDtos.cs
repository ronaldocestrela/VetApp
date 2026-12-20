using VetApp.Shared.Contracts.Animais;

namespace VetApp.Shared.Contracts.AtendimentoClinico;

/// <summary>
/// Dados de avaliação de um sistema corporal específico no exame físico.
/// </summary>
/// <param name="Sistema">Sistema corporal avaliado.</param>
/// <param name="Inspecao">Achados da inspeção visual (opcional, máximo de 1000 caracteres).</param>
/// <param name="Ausculta">Achados da ausculta (opcional, máximo de 1000 caracteres).</param>
/// <param name="Palpacao">Achados da palpação (opcional, máximo de 1000 caracteres).</param>
/// <param name="Percussao">Achados da percussão (opcional, máximo de 1000 caracteres).</param>
public sealed record ExameSistemaRequest(
    SistemaCorporal Sistema,
    string? Inspecao,
    string? Ausculta,
    string? Palpacao,
    string? Percussao);

/// <summary>
/// Representação persistida de um exame físico por sistema corporal.
/// </summary>
/// <param name="Id">Identificador único do exame do sistema.</param>
/// <param name="Sistema">Sistema corporal avaliado.</param>
/// <param name="Inspecao">Achados da inspeção visual.</param>
/// <param name="Ausculta">Achados da ausculta.</param>
/// <param name="Palpacao">Achados da palpação.</param>
/// <param name="Percussao">Achados da percussão.</param>
public sealed record ExameSistemaDto(
    Guid Id,
    SistemaCorporal Sistema,
    string? Inspecao,
    string? Ausculta,
    string? Palpacao,
    string? Percussao);

/// <summary>
/// Requisição para criação de uma nova Ficha de Atendimento Clínico de Grandes Animais.
/// </summary>
/// <param name="AnimalId">Identificador único do animal atendido.</param>
/// <param name="DataAtendimentoUtc">Data e hora UTC do atendimento (opcional; assume o instante atual se omitida).</param>
/// <param name="QueixaPrincipal">Queixa principal relatada (obrigatório, máximo de 1000 caracteres).</param>
/// <param name="HistoricoMedicoPregresso">Histórico médico pregresso do animal (opcional, máximo de 2000 caracteres).</param>
/// <param name="FormaContencao">Forma de contenção utilizada durante o atendimento (opcional, máximo de 300 caracteres).</param>
/// <param name="Temperamento">Temperamento observado na avaliação geral.</param>
/// <param name="NivelConsciencia">Nível de consciência observado na avaliação geral.</param>
/// <param name="Postura">Postura corporal observada na avaliação geral.</param>
/// <param name="EstadoNutricional">Estado nutricional / escore corporal observado.</param>
/// <param name="FrequenciaCardiacaBpm">Frequência cardíaca em batimentos por minuto (1 a 300).</param>
/// <param name="ClassificacaoFC">Classificação clínica da frequência cardíaca.</param>
/// <param name="FrequenciaRespiratoriaMpm">Frequência respiratória em movimentos por minuto (1 a 200).</param>
/// <param name="ClassificacaoFR">Classificação clínica da frequência respiratória.</param>
/// <param name="TemperaturaCelsius">Temperatura corporal em graus Celsius (25,0 a 46,0).</param>
/// <param name="ClassificacaoTemp">Classificação clínica da temperatura corporal.</param>
/// <param name="Hidratacao">Avaliação do grau de hidratação (opcional, máximo de 200 caracteres).</param>
/// <param name="Mucosa">Coloração e aspecto das mucosas (opcional, máximo de 200 caracteres).</param>
/// <param name="GloboOcular">Avaliação do globo ocular (opcional, máximo de 200 caracteres).</param>
/// <param name="Comportamento">Observações de comportamento durante as funções vitais (opcional, máximo de 200 caracteres).</param>
/// <param name="TempoPreenchimentoCapilar">Tempo de preenchimento capilar - TPC (opcional, máximo de 100 caracteres).</param>
/// <param name="Pulso">Características do pulso periférico (opcional, máximo de 200 caracteres).</param>
/// <param name="ExamesSistemas">Lista de sistemas corporais avaliados no exame físico.</param>
/// <param name="SuspeitaClinica">Suspeita clínica ou diagnóstico presuntivo (opcional, máximo de 2000 caracteres).</param>
/// <param name="ExamesComplementares">Exames complementares solicitados ou realizados (opcional, máximo de 2000 caracteres).</param>
/// <param name="Prognostico">Prognóstico clínico do paciente (opcional, máximo de 1000 caracteres).</param>
/// <param name="PrescricaoTratamentos">Prescrição terapêutica e orientações de tratamento (opcional, máximo de 3000 caracteres).</param>
public sealed record CriarAtendimentoClinicoRequest(
    Guid AnimalId,
    DateTime? DataAtendimentoUtc,
    string QueixaPrincipal,
    string? HistoricoMedicoPregresso,
    string? FormaContencao,
    Temperamento? Temperamento,
    NivelConsciencia? NivelConsciencia,
    Postura? Postura,
    EstadoNutricional? EstadoNutricional,
    int? FrequenciaCardiacaBpm,
    ClassificacaoFrequenciaCardiaca? ClassificacaoFC,
    int? FrequenciaRespiratoriaMpm,
    ClassificacaoFrequenciaRespiratoria? ClassificacaoFR,
    decimal? TemperaturaCelsius,
    ClassificacaoTemperatura? ClassificacaoTemp,
    string? Hidratacao,
    string? Mucosa,
    string? GloboOcular,
    string? Comportamento,
    string? TempoPreenchimentoCapilar,
    string? Pulso,
    IReadOnlyList<ExameSistemaRequest>? ExamesSistemas,
    string? SuspeitaClinica,
    string? ExamesComplementares,
    string? Prognostico,
    string? PrescricaoTratamentos);

/// <summary>
/// Resumo de um atendimento clínico para exibição em listagens cronológicas do histórico do animal.
/// </summary>
/// <param name="Id">Identificador único da ficha de atendimento.</param>
/// <param name="AnimalId">Identificador único do animal atendido.</param>
/// <param name="NomeAnimal">Nome do animal atendido.</param>
/// <param name="VeterinarioId">Identificador único do médico veterinário responsável.</param>
/// <param name="NomeVeterinario">Nome completo do médico veterinário responsável.</param>
/// <param name="CrmvVeterinario">Número de CRMV do médico veterinário responsável.</param>
/// <param name="UfCrmvVeterinario">UF do CRMV do médico veterinário responsável.</param>
/// <param name="DataAtendimentoUtc">Data e hora UTC da realização do atendimento.</param>
/// <param name="QueixaPrincipal">Queixa principal registrada na anamnese.</param>
/// <param name="SuspeitaClinica">Suspeita clínica registrada na conclusão.</param>
/// <param name="Prognostico">Prognóstico registrado na conclusão.</param>
/// <param name="QuantidadeSistemasAvaliados">Quantidade de sistemas corporais avaliados no exame físico.</param>
public sealed record AtendimentoClinicoResumoDto(
    Guid Id,
    Guid AnimalId,
    string NomeAnimal,
    Guid VeterinarioId,
    string NomeVeterinario,
    string? CrmvVeterinario,
    string? UfCrmvVeterinario,
    DateTime DataAtendimentoUtc,
    string QueixaPrincipal,
    string? SuspeitaClinica,
    string? Prognostico,
    int QuantidadeSistemasAvaliados);

/// <summary>
/// Representação completa da Ficha de Atendimento Clínico de Grandes Animais.
/// </summary>
/// <param name="Id">Identificador único da ficha de atendimento.</param>
/// <param name="AnimalId">Identificador único do animal atendido.</param>
/// <param name="NomeAnimal">Nome do animal atendido.</param>
/// <param name="EspecieAnimal">Espécie do animal atendido.</param>
/// <param name="RacaAnimal">Raça do animal atendido.</param>
/// <param name="NomeProprietario">Nome completo do proprietário do animal.</param>
/// <param name="VeterinarioId">Identificador único do médico veterinário responsável.</param>
/// <param name="NomeVeterinario">Nome completo do médico veterinário responsável.</param>
/// <param name="CrmvVeterinario">Número do CRMV do veterinário responsável.</param>
/// <param name="UfCrmvVeterinario">UF do CRMV do veterinário responsável.</param>
/// <param name="DataAtendimentoUtc">Data e hora UTC da realização do atendimento.</param>
/// <param name="DataCadastroUtc">Data e hora UTC do registro da ficha no sistema.</param>
/// <param name="QueixaPrincipal">Queixa principal relatada na anamnese.</param>
/// <param name="HistoricoMedicoPregresso">Histórico médico pregresso do animal.</param>
/// <param name="FormaContencao">Forma de contenção utilizada.</param>
/// <param name="Temperamento">Temperamento observado.</param>
/// <param name="NivelConsciencia">Nível de consciência observado.</param>
/// <param name="Postura">Postura corporal observada.</param>
/// <param name="EstadoNutricional">Estado nutricional observado.</param>
/// <param name="FrequenciaCardiacaBpm">Frequência cardíaca aferida em bpm.</param>
/// <param name="ClassificacaoFC">Classificação clínica da frequência cardíaca.</param>
/// <param name="FrequenciaRespiratoriaMpm">Frequência respiratória aferida em mpm.</param>
/// <param name="ClassificacaoFR">Classificação clínica da frequência respiratória.</param>
/// <param name="TemperaturaCelsius">Temperatura corporal em graus Celsius.</param>
/// <param name="ClassificacaoTemp">Classificação clínica da temperatura.</param>
/// <param name="Hidratacao">Avaliação da hidratação.</param>
/// <param name="Mucosa">Avaliação das mucosas.</param>
/// <param name="GloboOcular">Avaliação do globo ocular.</param>
/// <param name="Comportamento">Observações de comportamento.</param>
/// <param name="TempoPreenchimentoCapilar">Tempo de preenchimento capilar (TPC).</param>
/// <param name="Pulso">Características do pulso.</param>
/// <param name="ExamesSistemas">Lista dos exames físicos realizados por sistema corporal.</param>
/// <param name="SuspeitaClinica">Suspeita clínica.</param>
/// <param name="ExamesComplementares">Exames complementares.</param>
/// <param name="Prognostico">Prognóstico.</param>
/// <param name="PrescricaoTratamentos">Prescrição e tratamentos recomendados.</param>
public sealed record AtendimentoClinicoDetalheDto(
    Guid Id,
    Guid AnimalId,
    string NomeAnimal,
    EspecieAnimal EspecieAnimal,
    string? RacaAnimal,
    string NomeProprietario,
    Guid VeterinarioId,
    string NomeVeterinario,
    string? CrmvVeterinario,
    string? UfCrmvVeterinario,
    DateTime DataAtendimentoUtc,
    DateTime DataCadastroUtc,
    string QueixaPrincipal,
    string? HistoricoMedicoPregresso,
    string? FormaContencao,
    Temperamento? Temperamento,
    NivelConsciencia? NivelConsciencia,
    Postura? Postura,
    EstadoNutricional? EstadoNutricional,
    int? FrequenciaCardiacaBpm,
    ClassificacaoFrequenciaCardiaca? ClassificacaoFC,
    int? FrequenciaRespiratoriaMpm,
    ClassificacaoFrequenciaRespiratoria? ClassificacaoFR,
    decimal? TemperaturaCelsius,
    ClassificacaoTemperatura? ClassificacaoTemp,
    string? Hidratacao,
    string? Mucosa,
    string? GloboOcular,
    string? Comportamento,
    string? TempoPreenchimentoCapilar,
    string? Pulso,
    IReadOnlyList<ExameSistemaDto> ExamesSistemas,
    string? SuspeitaClinica,
    string? ExamesComplementares,
    string? Prognostico,
    string? PrescricaoTratamentos);

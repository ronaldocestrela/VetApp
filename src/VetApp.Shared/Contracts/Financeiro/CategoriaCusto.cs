namespace VetApp.Shared.Contracts.Financeiro;

/// <summary>
/// Categorias padronizadas de custos operacionais da propriedade rural e atendimentos veterinários.
/// </summary>
public enum CategoriaCusto
{
    /// <summary>
    /// Medicamentos, vacinas, vermífugos e fármacos em geral.
    /// </summary>
    Medicamento = 1,

    /// <summary>
    /// Ração, suplementação mineral, silagem e alimentação animal.
    /// </summary>
    RacaoAlimentacao = 2,

    /// <summary>
    /// Insumos operacionais, materiais descartáveis e utensílios de manejo.
    /// </summary>
    Insumo = 3,

    /// <summary>
    /// Honorários de consulta, procedimentos e assistência médico-veterinária.
    /// </summary>
    HonorarioVeterinario = 4,

    /// <summary>
    /// Despesas de deslocamento, frete ou visita a campo.
    /// </summary>
    Deslocamento = 5,

    /// <summary>
    /// Exames laboratoriais, diagnóstico por imagem e exames sanitários oficiais.
    /// </summary>
    Exame = 6,

    /// <summary>
    /// Outras despesas não enquadradas nas categorias anteriores.
    /// </summary>
    Outro = 99
}

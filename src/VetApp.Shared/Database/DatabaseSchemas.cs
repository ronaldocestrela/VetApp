namespace VetApp.Shared.Database;

/// <summary>
/// Centraliza os nomes dos schemas isolados por módulo no banco de dados SQL Server 2025 do Monólito Modular.
/// </summary>
public static class DatabaseSchemas
{
    /// <summary>
    /// Schema dedicado ao módulo de Identidade, autenticação e perfis de usuários.
    /// </summary>
    public const string Identity = "identity";

    /// <summary>
    /// Schema dedicado ao módulo de cadastro de animais de grande porte.
    /// </summary>
    public const string Animais = "animais";

    /// <summary>
    /// Schema dedicado ao módulo de controle sanitário (vacinação e vermifugação).
    /// </summary>
    public const string Vacinacao = "vacinacao";

    /// <summary>
    /// Schema dedicado ao módulo de convites e permissões Proprietário ↔ Veterinário.
    /// </summary>
    public const string Acesso = "acesso";

    /// <summary>
    /// Schema dedicado ao módulo de atendimento clínico e exames físicos por sistemas.
    /// </summary>
    public const string Clinico = "clinico";

    /// <summary>
    /// Schema dedicado ao módulo de manejo em lotes, piquetes e histórico de pesagens/GMD.
    /// </summary>
    public const string Manejo = "manejo";

    /// <summary>
    /// Schema dedicado ao módulo de histórico reprodutivo, inseminação artificial, diagnóstico de gestação e previsão de parto.
    /// </summary>
    public const string Reproducao = "reproducao";

    /// <summary>
    /// Schema dedicado ao módulo financeiro (custos por animal/lote e resumo financeiro da visita).
    /// </summary>
    public const string Financeiro = "financeiro";

    /// <summary>
    /// Schema dedicado ao módulo de agenda de visitas, exportação <c>.ics</c> e integração Google Calendar.
    /// </summary>
    public const string Agenda = "agenda";

    /// <summary>
    /// Lista somente leitura contendo todos os schemas registrados para os módulos do VetApp.
    /// </summary>
    public static IReadOnlyList<string> All { get; } =
    [
        Identity,
        Animais,
        Vacinacao,
        Acesso,
        Clinico,
        Manejo,
        Reproducao,
        Financeiro,
        Agenda
    ];
}

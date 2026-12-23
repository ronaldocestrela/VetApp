using VetApp.Shared.Contracts.Reproducao;

namespace VetApp.Modules.Reproducao.Data.Entities;

/// <summary>
/// Entidade persistida no schema <c>reproducao</c> representando um evento do ciclo reprodutivo de uma fêmea.
/// </summary>
public sealed class EventoReprodutivo
{
    /// <summary>
    /// Identificador único do evento reprodutivo.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador da fêmea (referência lógica ao módulo de Animais).
    /// </summary>
    public Guid AnimalFemeaId { get; set; }

    /// <summary>
    /// Identificador opcional do reprodutor cadastrado no sistema (referência lógica ao módulo de Animais).
    /// </summary>
    public Guid? AnimalReprodutorId { get; set; }

    /// <summary>
    /// Nome ou identificação do sêmen ou reprodutor externo (opcional, máximo de 150 caracteres).
    /// </summary>
    public string? NomeSemenOuReprodutorExterno { get; set; }

    /// <summary>
    /// Tipo do evento reprodutivo (Cobertura Natural, IA, Diagnóstico de Gestação, Parto ou Aborto).
    /// </summary>
    public TipoEventoReprodutivo Tipo { get; set; }

    /// <summary>
    /// Data de ocorrência do evento reprodutivo.
    /// </summary>
    public DateOnly DataEvento { get; set; }

    /// <summary>
    /// Método diagnóstico empregado (ex.: Ultrassom, Palpação; opcional, máximo de 100 caracteres).
    /// </summary>
    public string? MetodoDiagnostico { get; set; }

    /// <summary>
    /// Resultado do diagnóstico de gestação, quando aplicável.
    /// </summary>
    public ResultadoGestacao? ResultadoGestacao { get; set; }

    /// <summary>
    /// Data prevista para o parto (calculada automaticamente pela espécie em cobertura/IA ou ajustada manualmente).
    /// </summary>
    public DateOnly? DataPrevistaParto { get; set; }

    /// <summary>
    /// Identificador opcional da cria cadastrada vinculada a um evento de parto.
    /// </summary>
    public Guid? AnimalCriaId { get; set; }

    /// <summary>
    /// Observações clínicas ou de manejo reprodutivo (opcional, máximo de 500 caracteres).
    /// </summary>
    public string? Observacoes { get; set; }

    /// <summary>
    /// Identificador do usuário (proprietário ou veterinário) que registrou o evento.
    /// </summary>
    public Guid RegistradoPorUserId { get; set; }

    /// <summary>
    /// Data e hora UTC de criação do registro.
    /// </summary>
    public DateTime DataCriacaoUtc { get; set; }
}

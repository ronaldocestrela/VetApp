using VetApp.Shared.Contracts.Animais;

namespace VetApp.Shared.Contracts.Reproducao;

/// <summary>
/// Requisição para registro de um evento do ciclo reprodutivo de uma fêmea.
/// </summary>
/// <param name="AnimalFemeaId">Identificador único da fêmea.</param>
/// <param name="Tipo">Tipo de evento reprodutivo.</param>
/// <param name="DataEvento">Data em que o evento ocorreu.</param>
/// <param name="AnimalReprodutorId">Identificador opcional do reprodutor cadastrado no sistema.</param>
/// <param name="NomeSemenOuReprodutorExterno">Identificação de sêmen/botijão ou nome do reprodutor externo (máximo de 150 caracteres).</param>
/// <param name="MetodoDiagnostico">Método utilizado no diagnóstico de gestação (ex.: Ultrassom, Palpação; máximo de 100 caracteres).</param>
/// <param name="ResultadoGestacao">Resultado do diagnóstico de gestação, obrigatório quando <paramref name="Tipo"/> for <see cref="TipoEventoReprodutivo.DiagnosticoGestacao"/>.</param>
/// <param name="DataPrevistaParto">Previsão de parto informada ou ajustada manualmente; se omitida em cobertura/IA, é calculada automaticamente conforme a espécie.</param>
/// <param name="AnimalCriaId">Identificador opcional da cria cadastrada a vincular quando <paramref name="Tipo"/> for <see cref="TipoEventoReprodutivo.Parto"/>.</param>
/// <param name="Observacoes">Observações clínicas ou de manejo reprodutivo (máximo de 500 caracteres).</param>
public sealed record CriarEventoReprodutivoRequest(
    Guid AnimalFemeaId,
    TipoEventoReprodutivo Tipo,
    DateOnly DataEvento,
    Guid? AnimalReprodutorId = null,
    string? NomeSemenOuReprodutorExterno = null,
    string? MetodoDiagnostico = null,
    ResultadoGestacao? ResultadoGestacao = null,
    DateOnly? DataPrevistaParto = null,
    Guid? AnimalCriaId = null,
    string? Observacoes = null);

/// <summary>
/// Representação de um evento reprodutivo na linha do tempo de uma fêmea.
/// </summary>
/// <param name="Id">Identificador único do evento.</param>
/// <param name="AnimalFemeaId">Identificador único da fêmea.</param>
/// <param name="AnimalReprodutorId">Identificador do reprodutor cadastrado, quando informado.</param>
/// <param name="NomeReprodutor">Nome do reprodutor cadastrado ou do sêmen/reprodutor externo.</param>
/// <param name="NomeSemenOuReprodutorExterno">Texto de sêmen ou reprodutor externo informado.</param>
/// <param name="Tipo">Tipo do evento reprodutivo.</param>
/// <param name="DataEvento">Data de ocorrência do evento.</param>
/// <param name="MetodoDiagnostico">Método diagnóstico utilizado, quando aplicável.</param>
/// <param name="ResultadoGestacao">Resultado do diagnóstico de gestação, quando aplicável.</param>
/// <param name="DataPrevistaParto">Data prevista para o parto, quando aplicável.</param>
/// <param name="AnimalCriaId">Identificador da cria vinculada ao parto, quando aplicável.</param>
/// <param name="Observacoes">Observações registradas.</param>
/// <param name="RegistradoPorUserId">Identificador do usuário que registrou o evento.</param>
/// <param name="DataCriacaoUtc">Data e hora UTC de criação do registro.</param>
public sealed record EventoReprodutivoDto(
    Guid Id,
    Guid AnimalFemeaId,
    Guid? AnimalReprodutorId,
    string? NomeReprodutor,
    string? NomeSemenOuReprodutorExterno,
    TipoEventoReprodutivo Tipo,
    DateOnly DataEvento,
    string? MetodoDiagnostico,
    ResultadoGestacao? ResultadoGestacao,
    DateOnly? DataPrevistaParto,
    Guid? AnimalCriaId,
    string? Observacoes,
    Guid RegistradoPorUserId,
    DateTime DataCriacaoUtc);

/// <summary>
/// Item da agenda de partos previstos próximos para acompanhamento do rebanho.
/// </summary>
/// <param name="EventoId">Identificador do evento reprodutivo que originou a previsão.</param>
/// <param name="AnimalFemeaId">Identificador único da fêmea gestante.</param>
/// <param name="NomeFemea">Nome da fêmea.</param>
/// <param name="Especie">Espécie da fêmea.</param>
/// <param name="Raca">Raça da fêmea.</param>
/// <param name="TipoEventoOrigem">Tipo de evento que definiu a previsão (Cobertura, IA ou Diagnóstico).</param>
/// <param name="DataEventoOrigem">Data do evento de origem.</param>
/// <param name="DataPrevistaParto">Data prevista para o parto.</param>
/// <param name="DiasParaParto">Dias restantes até a data prevista (negativo se em atraso).</param>
/// <param name="NomeReprodutor">Nome do reprodutor ou sêmen utilizado, quando informado.</param>
public sealed record PartoPrevistoDto(
    Guid EventoId,
    Guid AnimalFemeaId,
    string NomeFemea,
    EspecieAnimal Especie,
    string? Raca,
    TipoEventoReprodutivo TipoEventoOrigem,
    DateOnly DataEventoOrigem,
    DateOnly DataPrevistaParto,
    int DiasParaParto,
    string? NomeReprodutor);

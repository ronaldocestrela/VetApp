using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Vacinacao;

namespace VetApp.Shared.Contracts.Manejo;

/// <summary>
/// Requisição para criação de um lote ou piquete na propriedade.
/// </summary>
/// <param name="Nome">Nome identificador do lote (obrigatório, máximo de 120 caracteres).</param>
/// <param name="PiqueteLocalizacao">Descrição do piquete, pasto ou localização física (opcional, máximo de 150 caracteres).</param>
/// <param name="EspeciePredominante">Espécie predominante no lote (opcional).</param>
/// <param name="Observacoes">Observações gerais de manejo do lote (opcional, máximo de 500 caracteres).</param>
public sealed record CriarLoteRequest(
    string Nome,
    string? PiqueteLocalizacao = null,
    EspecieAnimal? EspeciePredominante = null,
    string? Observacoes = null);

/// <summary>
/// Requisição para atualização dos metadados de um lote ou piquete existente.
/// </summary>
/// <param name="Nome">Nome identificador do lote (obrigatório, máximo de 120 caracteres).</param>
/// <param name="PiqueteLocalizacao">Descrição do piquete, pasto ou localização física (opcional, máximo de 150 caracteres).</param>
/// <param name="EspeciePredominante">Espécie predominante no lote (opcional).</param>
/// <param name="Observacoes">Observações gerais de manejo do lote (opcional, máximo de 500 caracteres).</param>
public sealed record AtualizarLoteRequest(
    string Nome,
    string? PiqueteLocalizacao = null,
    EspecieAnimal? EspeciePredominante = null,
    string? Observacoes = null);

/// <summary>
/// Representação resumida de um lote ou piquete com contagem de animais ativos.
/// </summary>
/// <param name="Id">Identificador único do lote.</param>
/// <param name="ProprietarioId">Identificador do proprietário dono do lote.</param>
/// <param name="Nome">Nome do lote.</param>
/// <param name="PiqueteLocalizacao">Localização ou piquete associado.</param>
/// <param name="EspeciePredominante">Espécie predominante no lote, quando informada.</param>
/// <param name="Observacoes">Observações adicionais.</param>
/// <param name="Ativo">Indica se o lote está ativo.</param>
/// <param name="DataCriacaoUtc">Data/hora UTC de criação do lote.</param>
/// <param name="TotalAnimaisAtivos">Quantidade de animais atualmente vinculados ao lote.</param>
public sealed record LoteDto(
    Guid Id,
    Guid ProprietarioId,
    string Nome,
    string? PiqueteLocalizacao,
    EspecieAnimal? EspeciePredominante,
    string? Observacoes,
    bool Ativo,
    DateTime DataCriacaoUtc,
    int TotalAnimaisAtivos);

/// <summary>
/// Representação de um animal atualmente vinculado a um lote.
/// </summary>
/// <param name="AnimalId">Identificador único do animal.</param>
/// <param name="NomeAnimal">Nome ou identificação do animal.</param>
/// <param name="Especie">Espécie do animal.</param>
/// <param name="Raca">Raça do animal, quando informada.</param>
/// <param name="PesoAtualKg">Último peso conhecido do animal em quilogramas.</param>
/// <param name="DataEntradaUtc">Data/hora UTC de entrada do animal no lote atual.</param>
public sealed record LoteAnimalItemDto(
    Guid AnimalId,
    string NomeAnimal,
    EspecieAnimal Especie,
    string? Raca,
    decimal? PesoAtualKg,
    DateTime DataEntradaUtc);

/// <summary>
/// Visão detalhada de um lote contendo seus animais ativos e as últimas operações de manejo coletivo executadas.
/// </summary>
/// <param name="Lote">Metadados do lote.</param>
/// <param name="Animais">Animais atualmente ativos no lote (filtrados pelos autorizados quando consultado por veterinário).</param>
/// <param name="UltimasOperacoes">Últimas operações coletivas registradas no lote.</param>
public sealed record LoteDetalheDto(
    LoteDto Lote,
    IReadOnlyList<LoteAnimalItemDto> Animais,
    IReadOnlyList<OperacaoManejoLoteDto> UltimasOperacoes);

/// <summary>
/// Requisição para adicionar um ou mais animais em massa a um lote.
/// </summary>
/// <param name="AnimalIds">Identificadores dos animais a vincular ao lote.</param>
public sealed record GerenciarAnimaisLoteRequest(IReadOnlyList<Guid> AnimalIds);

/// <summary>
/// Requisição para transferir um ou mais animais do lote de origem para um lote de destino.
/// </summary>
/// <param name="LoteDestinoId">Identificador do lote de destino ativo.</param>
/// <param name="AnimalIds">Identificadores dos animais a transferir.</param>
public sealed record TransferirAnimaisLoteRequest(
    Guid LoteDestinoId,
    IReadOnlyList<Guid> AnimalIds);

/// <summary>
/// Resultado consolidado de uma movimentação (adição ou transferência) de animais em lote.
/// </summary>
/// <param name="LoteId">Identificador do lote onde os animais passaram a ficar ativos.</param>
/// <param name="TotalMovimentados">Quantidade de animais vinculados ao lote.</param>
/// <param name="TotalEncerradosEmOutrosLotes">Quantidade de vínculos anteriores encerrados automaticamente.</param>
public sealed record ResultadoMovimentacaoLoteDto(
    Guid LoteId,
    int TotalMovimentados,
    int TotalEncerradosEmOutrosLotes);

/// <summary>
/// Requisição para execução de vacinação, vermifugação ou carrapaticida coletiva em um lote.
/// </summary>
/// <param name="Tipo">Tipo de aplicação sanitária (<see cref="TipoAplicacaoSanitaria"/>).</param>
/// <param name="NomeProduto">Nome comercial do produto aplicado (obrigatório, máximo de 150 caracteres).</param>
/// <param name="DataAplicacao">Data em que a aplicação ocorreu (não pode ser futura).</param>
/// <param name="ProximaDose">Data prevista para a próxima dose (opcional).</param>
/// <param name="PrincipioAtivo">Princípio ativo do produto (opcional, máximo de 150 caracteres).</param>
/// <param name="GrupoQuimico">Grupo químico antiparasitário para rodízio (opcional).</param>
/// <param name="CarenciaCarneDias">Período de carência para abate/carne em dias (opcional).</param>
/// <param name="CarenciaLeiteDias">Período de carência para ordenha/leite em dias (opcional).</param>
/// <param name="CampanhaProfilaticaId">Identificador opcional da campanha profilática regional atendida.</param>
/// <param name="Observacoes">Observações complementares da operação (opcional, máximo de 500 caracteres).</param>
/// <param name="AnimalIds">Subconjunto opcional de animais do lote; quando omitido, aplica a todos os animais ativos elegíveis no lote.</param>
public sealed record AplicarSanitarioLoteRequest(
    TipoAplicacaoSanitaria Tipo,
    string NomeProduto,
    DateOnly DataAplicacao,
    DateOnly? ProximaDose = null,
    string? PrincipioAtivo = null,
    GrupoQuimicoAntiparasitario? GrupoQuimico = null,
    int? CarenciaCarneDias = null,
    int? CarenciaLeiteDias = null,
    Guid? CampanhaProfilaticaId = null,
    string? Observacoes = null,
    IReadOnlyList<Guid>? AnimalIds = null);

/// <summary>
/// Item individual de pesagem dentro de uma operação de pesagem em lote.
/// </summary>
/// <param name="AnimalId">Identificador único do animal.</param>
/// <param name="PesoKg">Peso aferido em quilogramas (maior que zero).</param>
/// <param name="Observacoes">Observações individuais opcionais.</param>
public sealed record PesagemAnimalLoteItemRequest(
    Guid AnimalId,
    decimal PesoKg,
    string? Observacoes = null);

/// <summary>
/// Requisição para registro coletivo de pesagens em um lote (via grade individual ou peso médio estimado).
/// </summary>
/// <param name="DataPesagem">Data das pesagens (não pode ser futura).</param>
/// <param name="PesoMedioEstimadoKg">Peso médio estimado aplicado a todos os animais ativos do lote quando <paramref name="PesagensIndividuais"/> não for informado.</param>
/// <param name="PesagensIndividuais">Lista opcional de pesagens individuais por animal.</param>
/// <param name="Observacoes">Observações gerais da operação de pesagem (opcional, máximo de 500 caracteres).</param>
public sealed record RegistrarPesagensLoteRequest(
    DateOnly DataPesagem,
    decimal? PesoMedioEstimadoKg = null,
    IReadOnlyList<PesagemAnimalLoteItemRequest>? PesagensIndividuais = null,
    string? Observacoes = null);

/// <summary>
/// Registro histórico de uma operação coletiva de manejo executada em um lote.
/// </summary>
/// <param name="Id">Identificador único da operação.</param>
/// <param name="LoteId">Identificador do lote alvo.</param>
/// <param name="TipoOperacao">Tipo da operação coletiva executada.</param>
/// <param name="ExecutadoPorUserId">Identificador do usuário que executou a operação.</param>
/// <param name="DataOperacao">Data da operação.</param>
/// <param name="TotalAnimaisAfetados">Quantidade de animais contemplados.</param>
/// <param name="ResumoObservacoes">Resumo descritivo da operação.</param>
/// <param name="RegistradoEmUtc">Data/hora UTC em que o registro foi persistido.</param>
public sealed record OperacaoManejoLoteDto(
    Guid Id,
    Guid LoteId,
    TipoOperacaoManejo TipoOperacao,
    Guid ExecutadoPorUserId,
    DateOnly DataOperacao,
    int TotalAnimaisAfetados,
    string? ResumoObservacoes,
    DateTime RegistradoEmUtc);

/// <summary>
/// Requisição para registro individual de pesagem de um animal (com suporte a idempotência offline).
/// </summary>
/// <param name="PesoKg">Peso aferido em quilogramas (maior que zero).</param>
/// <param name="DataPesagem">Data da pesagem (não pode ser futura).</param>
/// <param name="Observacoes">Observações opcionais (máximo de 500 caracteres).</param>
/// <param name="LoteId">Identificador opcional do lote associado no momento da pesagem.</param>
/// <param name="ClientRequestId">Identificador idempotente opcional gerado no cliente offline.</param>
public sealed record RegistrarPesagemRequest(
    decimal PesoKg,
    DateOnly DataPesagem,
    string? Observacoes = null,
    Guid? LoteId = null,
    Guid? ClientRequestId = null);

/// <summary>
/// Requisição para edição de um registro de pesagem existente de um animal.
/// </summary>
/// <param name="PesoKg">Novo peso aferido em quilogramas (maior que zero).</param>
/// <param name="DataPesagem">Nova data da pesagem (não pode ser futura nem conflitar com outra pesagem do animal).</param>
/// <param name="Observacoes">Observações opcionais atualizadas (máximo de 500 caracteres).</param>
public sealed record AtualizarPesagemRequest(
    decimal PesoKg,
    DateOnly DataPesagem,
    string? Observacoes = null);

/// <summary>
/// Representação de um registro persistido de pesagem de um animal.
/// </summary>
/// <param name="Id">Identificador único da pesagem.</param>
/// <param name="AnimalId">Identificador do animal.</param>
/// <param name="LoteId">Identificador do lote associado, quando aplicável.</param>
/// <param name="PesoKg">Peso registrado em quilogramas.</param>
/// <param name="DataPesagem">Data da pesagem.</param>
/// <param name="Observacoes">Observações adicionais.</param>
/// <param name="RegistradoPorUserId">Identificador do usuário que registrou a pesagem.</param>
public sealed record RegistroPesagemDto(
    Guid Id,
    Guid AnimalId,
    Guid? LoteId,
    decimal PesoKg,
    DateOnly DataPesagem,
    string? Observacoes,
    Guid RegistradoPorUserId);

/// <summary>
/// Ponto da curva histórica de pesagens e Ganho de Peso Médio Diário (GMD) de um animal.
/// </summary>
/// <param name="PesagemId">Identificador único da pesagem.</param>
/// <param name="DataPesagem">Data da pesagem.</param>
/// <param name="PesoKg">Peso registrado em quilogramas.</param>
/// <param name="DiasDesdeAnterior">Quantidade de dias decorridos desde a pesagem anterior (<see langword="null"/> no primeiro ponto).</param>
/// <param name="VariacaoKg">Variação absoluta em kg em relação à pesagem anterior.</param>
/// <param name="VariacaoPercentual">Variação percentual em relação à pesagem anterior.</param>
/// <param name="GmdKgPorDia">Ganho de Peso Médio Diário em kg/dia no intervalo.</param>
/// <param name="AlertaPerdaPeso">Indica se houve perda de peso (GMD negativo ou queda percentual atípica).</param>
/// <param name="MotivoAlerta">Descrição do motivo do alerta de perda de peso, quando aplicável.</param>
/// <param name="Observacoes">Observações registradas nesta pesagem, quando informadas.</param>
/// <param name="LoteId">Identificador do lote associado à pesagem, quando aplicável.</param>
public sealed record PontoCurvaGmdDto(
    Guid PesagemId,
    DateOnly DataPesagem,
    decimal PesoKg,
    int? DiasDesdeAnterior,
    decimal? VariacaoKg,
    decimal? VariacaoPercentual,
    decimal? GmdKgPorDia,
    bool AlertaPerdaPeso,
    string? MotivoAlerta,
    string? Observacoes = null,
    Guid? LoteId = null);

/// <summary>
/// Resposta consolidada da curva de pesagens e GMD de um animal no período consultado.
/// </summary>
/// <param name="AnimalId">Identificador único do animal.</param>
/// <param name="NomeAnimal">Nome do animal.</param>
/// <param name="PesoInicialKg">Primeiro peso da série no período.</param>
/// <param name="PesoAtualKg">Último peso da série no período.</param>
/// <param name="GanhoTotalKg">Diferença total de peso no período (kg).</param>
/// <param name="DiasTotais">Total de dias entre a primeira e a última pesagem do período.</param>
/// <param name="GmdMedioPeriodoKgPorDia">GMD acumulado do período em kg/dia.</param>
/// <param name="LimiarPerdaPercentual">Limiar percentual utilizado para sinalizar perda atípica.</param>
/// <param name="PossuiAlertaPerdaAtiva">Indica se a pesagem mais recente do período disparou alerta de perda de peso.</param>
/// <param name="Pontos">Série histórica ordenada por <c>DataPesagem</c> ascendente.</param>
public sealed record CurvaGmdResponseDto(
    Guid AnimalId,
    string NomeAnimal,
    decimal? PesoInicialKg,
    decimal? PesoAtualKg,
    decimal? GanhoTotalKg,
    int DiasTotais,
    decimal? GmdMedioPeriodoKgPorDia,
    decimal LimiarPerdaPercentual,
    bool PossuiAlertaPerdaAtiva,
    IReadOnlyList<PontoCurvaGmdDto> Pontos);

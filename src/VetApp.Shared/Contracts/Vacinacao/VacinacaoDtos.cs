using VetApp.Shared.Contracts.Animais;

namespace VetApp.Shared.Contracts.Vacinacao;

/// <summary>
/// Requisição para criação de um registro de vacina, vermífugo ou carrapaticida para um animal.
/// </summary>
/// <param name="Tipo">Tipo de aplicação sanitária (Vacina, Vermífugo ou Carrapaticida).</param>
/// <param name="NomeProduto">Nome comercial ou descrição do produto (obrigatório, máximo de 150 caracteres).</param>
/// <param name="DataAplicacao">Data em que a dose foi aplicada (não pode ser futura).</param>
/// <param name="ProximaDose">Data prevista para a próxima dose ou reforço (opcional, maior ou igual à data de aplicação).</param>
/// <param name="Observacoes">Observações adicionais sobre lote, dose ou reação (opcional, máximo de 500 caracteres).</param>
/// <param name="ClientRequestId">Identificador opcional gerado no cliente para garantir idempotência na sincronização offline.</param>
/// <param name="PrincipioAtivo">Princípio ativo do produto aplicado (opcional, máximo de 150 caracteres).</param>
/// <param name="GrupoQuimico">Grupo químico do antiparasitário para controle de rodízio (opcional).</param>
/// <param name="CarenciaCarneDias">Período de carência para abate/carne em dias (opcional, maior ou igual a zero).</param>
/// <param name="CarenciaLeiteDias">Período de carência para ordenha/leite em dias (opcional, maior ou igual a zero).</param>
/// <param name="CampanhaProfilaticaId">Identificador opcional da campanha profilática regional atendida por esta aplicação.</param>
public sealed record CriarRegistroVacinaRequest(
    TipoAplicacaoSanitaria Tipo,
    string NomeProduto,
    DateOnly DataAplicacao,
    DateOnly? ProximaDose,
    string? Observacoes,
    Guid? ClientRequestId = null,
    string? PrincipioAtivo = null,
    GrupoQuimicoAntiparasitario? GrupoQuimico = null,
    int? CarenciaCarneDias = null,
    int? CarenciaLeiteDias = null,
    Guid? CampanhaProfilaticaId = null);

/// <summary>
/// Requisição para atualização de um registro de vacina, vermífugo ou carrapaticida existente.
/// </summary>
/// <param name="Tipo">Tipo de aplicação sanitária (Vacina, Vermífugo ou Carrapaticida).</param>
/// <param name="NomeProduto">Nome comercial ou descrição do produto (obrigatório, máximo de 150 caracteres).</param>
/// <param name="DataAplicacao">Data em que a dose foi aplicada (não pode ser futura).</param>
/// <param name="ProximaDose">Data prevista para a próxima dose ou reforço (opcional, maior ou igual à data de aplicação).</param>
/// <param name="Observacoes">Observações adicionais sobre lote, dose ou reação (opcional, máximo de 500 caracteres).</param>
/// <param name="PrincipioAtivo">Princípio ativo do produto aplicado (opcional, máximo de 150 caracteres).</param>
/// <param name="GrupoQuimico">Grupo químico do antiparasitário para controle de rodízio (opcional).</param>
/// <param name="CarenciaCarneDias">Período de carência para abate/carne em dias (opcional, maior ou igual a zero).</param>
/// <param name="CarenciaLeiteDias">Período de carência para ordenha/leite em dias (opcional, maior ou igual a zero).</param>
/// <param name="CampanhaProfilaticaId">Identificador opcional da campanha profilática regional atendida por esta aplicação.</param>
public sealed record AtualizarRegistroVacinaRequest(
    TipoAplicacaoSanitaria Tipo,
    string NomeProduto,
    DateOnly DataAplicacao,
    DateOnly? ProximaDose,
    string? Observacoes,
    string? PrincipioAtivo = null,
    GrupoQuimicoAntiparasitario? GrupoQuimico = null,
    int? CarenciaCarneDias = null,
    int? CarenciaLeiteDias = null,
    Guid? CampanhaProfilaticaId = null);

/// <summary>
/// Representação de um registro do cartão de vacinação e vermifugação com status sanitário e carências calculadas.
/// </summary>
/// <param name="Id">Identificador único do registro sanitário.</param>
/// <param name="AnimalId">Identificador do animal ao qual o registro pertence.</param>
/// <param name="Tipo">Tipo de aplicação (Vacina, Vermífugo ou Carrapaticida).</param>
/// <param name="NomeProduto">Nome do produto aplicado.</param>
/// <param name="DataAplicacao">Data da aplicação.</param>
/// <param name="ProximaDose">Data prevista para próxima dose, quando informada.</param>
/// <param name="Observacoes">Observações adicionais.</param>
/// <param name="RegistradoPorUserId">Identificador do usuário (proprietário ou veterinário) que registrou a aplicação.</param>
/// <param name="Vencida">Indica se a próxima dose está atrasada em relação à data atual.</param>
/// <param name="ProximaDoVencimento">Indica se a próxima dose vence dentro da janela de alerta (até 30 dias).</param>
/// <param name="Status">Status consolidado do registro sanitário.</param>
/// <param name="PrincipioAtivo">Princípio ativo do produto, quando informado.</param>
/// <param name="GrupoQuimico">Grupo químico do antiparasitário, quando informado.</param>
/// <param name="CarenciaCarneDias">Período de carência para abate/carne em dias, quando informado.</param>
/// <param name="CarenciaLeiteDias">Período de carência para ordenha/leite em dias, quando informado.</param>
/// <param name="DataLiberacaoCarne">Data calculada de liberação para abate/carne.</param>
/// <param name="DataLiberacaoLeite">Data calculada de liberação para ordenha/leite.</param>
/// <param name="CarenciaCarneAtiva">Indica se a carência para carne ainda está vigente na data atual.</param>
/// <param name="CarenciaLeiteAtiva">Indica se a carência para leite ainda está vigente na data atual.</param>
/// <param name="CampanhaProfilaticaId">Identificador da campanha profilática regional vinculada, quando aplicável.</param>
public sealed record RegistroVacinaDto(
    Guid Id,
    Guid AnimalId,
    TipoAplicacaoSanitaria Tipo,
    string NomeProduto,
    DateOnly DataAplicacao,
    DateOnly? ProximaDose,
    string? Observacoes,
    Guid RegistradoPorUserId,
    bool Vencida,
    bool ProximaDoVencimento,
    StatusSanitario Status,
    string? PrincipioAtivo = null,
    GrupoQuimicoAntiparasitario? GrupoQuimico = null,
    int? CarenciaCarneDias = null,
    int? CarenciaLeiteDias = null,
    DateOnly? DataLiberacaoCarne = null,
    DateOnly? DataLiberacaoLeite = null,
    bool CarenciaCarneAtiva = false,
    bool CarenciaLeiteAtiva = false,
    Guid? CampanhaProfilaticaId = null);

/// <summary>
/// Requisição para registro de aplicação de medicamento (antibiótico, anti-inflamatório ou antiparasitário) com controle de carência.
/// </summary>
/// <param name="NomeProduto">Nome comercial do medicamento (obrigatório, máximo de 150 caracteres).</param>
/// <param name="PrincipioAtivo">Princípio ativo do medicamento (opcional, máximo de 150 caracteres).</param>
/// <param name="GrupoQuimico">Grupo químico antiparasitário, quando aplicável.</param>
/// <param name="DataAplicacao">Data em que o medicamento foi aplicado (não pode ser futura).</param>
/// <param name="DosagemAplicada">Descrição da dose ou volume aplicado (opcional, máximo de 100 caracteres).</param>
/// <param name="CarenciaCarneDias">Período de carência para carne/abate em dias (opcional, maior ou igual a zero).</param>
/// <param name="CarenciaLeiteDias">Período de carência para leite/ordenha em dias (opcional, maior ou igual a zero).</param>
/// <param name="Observacoes">Observações adicionais sobre via de administração ou tratamento (opcional, máximo de 500 caracteres).</param>
public sealed record CriarAplicacaoMedicamentoRequest(
    string NomeProduto,
    string? PrincipioAtivo,
    GrupoQuimicoAntiparasitario? GrupoQuimico,
    DateOnly DataAplicacao,
    string? DosagemAplicada,
    int? CarenciaCarneDias,
    int? CarenciaLeiteDias,
    string? Observacoes);

/// <summary>
/// Representação de uma aplicação de medicamento registrada no histórico sanitário do animal.
/// </summary>
/// <param name="Id">Identificador único do registro de medicamento.</param>
/// <param name="AnimalId">Identificador do animal.</param>
/// <param name="NomeProduto">Nome comercial do medicamento.</param>
/// <param name="PrincipioAtivo">Princípio ativo do medicamento.</param>
/// <param name="GrupoQuimico">Grupo químico antiparasitário, quando aplicável.</param>
/// <param name="DataAplicacao">Data da aplicação.</param>
/// <param name="DosagemAplicada">Dose ou volume aplicado.</param>
/// <param name="CarenciaCarneDias">Carência de carne em dias.</param>
/// <param name="CarenciaLeiteDias">Carência de leite em dias.</param>
/// <param name="DataLiberacaoCarne">Data de liberação para abate/carne.</param>
/// <param name="DataLiberacaoLeite">Data de liberação para ordenha/leite.</param>
/// <param name="CarenciaCarneAtiva">Indica se a carência para carne está ativa na data atual.</param>
/// <param name="CarenciaLeiteAtiva">Indica se a carência para leite está ativa na data atual.</param>
/// <param name="Observacoes">Observações adicionais.</param>
/// <param name="RegistradoPorUserId">Identificador do usuário que realizou o lançamento.</param>
public sealed record RegistroAplicacaoMedicamentoDto(
    Guid Id,
    Guid AnimalId,
    string NomeProduto,
    string? PrincipioAtivo,
    GrupoQuimicoAntiparasitario? GrupoQuimico,
    DateOnly DataAplicacao,
    string? DosagemAplicada,
    int? CarenciaCarneDias,
    int? CarenciaLeiteDias,
    DateOnly? DataLiberacaoCarne,
    DateOnly? DataLiberacaoLeite,
    bool CarenciaCarneAtiva,
    bool CarenciaLeiteAtiva,
    string? Observacoes,
    Guid RegistradoPorUserId);

/// <summary>
/// Representa um período de carência (withdrawal period) vigente para abate (carne) ou ordenha (leite) de um animal.
/// </summary>
/// <param name="Origem">Origem do lançamento (<c>VacinaVermifugo</c> ou <c>Medicamento</c>).</param>
/// <param name="RegistroId">Identificador do registro sanitário ou medicamentoso de origem.</param>
/// <param name="AnimalId">Identificador do animal.</param>
/// <param name="NomeProduto">Nome do produto aplicado.</param>
/// <param name="PrincipioAtivo">Princípio ativo do produto, quando informado.</param>
/// <param name="DataAplicacao">Data em que a aplicação foi realizada.</param>
/// <param name="CarenciaCarneDias">Período total de carência para carne em dias, quando aplicável.</param>
/// <param name="DataLiberacaoCarne">Data prevista para liberação de abate/carne, quando aplicável.</param>
/// <param name="DiasRestantesCarne">Quantidade de dias restantes para liberação de carne (0 quando já liberado ou sem carência).</param>
/// <param name="CarenciaLeiteDias">Período total de carência para leite em dias, quando aplicável.</param>
/// <param name="DataLiberacaoLeite">Data prevista para liberação de ordenha/leite, quando aplicável.</param>
/// <param name="DiasRestantesLeite">Quantidade de dias restantes para liberação de leite (0 quando já liberado ou sem carência).</param>
public sealed record CarenciaAtivaDto(
    string Origem,
    Guid RegistroId,
    Guid AnimalId,
    string NomeProduto,
    string? PrincipioAtivo,
    DateOnly DataAplicacao,
    int? CarenciaCarneDias,
    DateOnly? DataLiberacaoCarne,
    int DiasRestantesCarne,
    int? CarenciaLeiteDias,
    DateOnly? DataLiberacaoLeite,
    int DiasRestantesLeite);

/// <summary>
/// Resumo consolidado de carências vigentes de um animal para exibição rápida em cards e consultas em lote.
/// </summary>
/// <param name="AnimalId">Identificador único do animal.</param>
/// <param name="TotalCarenciasAtivas">Quantidade de produtos com carência ativa.</param>
/// <param name="MaiorDataLiberacaoCarne">Maior data de liberação vigente para carne/abate, quando houver.</param>
/// <param name="MaiorDataLiberacaoLeite">Maior data de liberação vigente para leite/ordenha, quando houver.</param>
public sealed record ResumoCarenciasAnimalDto(
    Guid AnimalId,
    int TotalCarenciasAtivas,
    DateOnly? MaiorDataLiberacaoCarne,
    DateOnly? MaiorDataLiberacaoLeite);

/// <summary>
/// Item do histórico recente de aplicações antiparasitárias de um animal analisado pelo motor de rodízio.
/// </summary>
/// <param name="Origem">Origem do lançamento (<c>VacinaVermifugo</c> ou <c>Medicamento</c>).</param>
/// <param name="RegistroId">Identificador do registro.</param>
/// <param name="NomeProduto">Nome do produto antiparasitário aplicado.</param>
/// <param name="PrincipioAtivo">Princípio ativo informado.</param>
/// <param name="GrupoQuimico">Grupo químico utilizado.</param>
/// <param name="DataAplicacao">Data da aplicação.</param>
public sealed record HistoricoAntiparasitarioItemDto(
    string Origem,
    Guid RegistroId,
    string NomeProduto,
    string? PrincipioAtivo,
    GrupoQuimicoAntiparasitario GrupoQuimico,
    DateOnly DataAplicacao);

/// <summary>
/// Resultado da análise de rodízio de antiparasitários para detecção de risco de resistência parasitária.
/// </summary>
/// <param name="AnimalId">Identificador do animal analisado.</param>
/// <param name="AlertaResistencia">Indica se houve uso consecutivo repetido do mesmo grupo químico (risco de resistência).</param>
/// <param name="GrupoQuimicoRepetido">Grupo químico usado consecutivamente, quando houver alerta.</param>
/// <param name="AplicacoesConsecutivasMesmoGrupo">Quantidade de aplicações consecutivas mais recentes com o mesmo grupo químico.</param>
/// <param name="MensagemAlerta">Orientação textual explicando o alerta ou a conformidade do rodízio.</param>
/// <param name="GruposSugeridos">Lista ordenada de grupos químicos alternativos sugeridos para a próxima aplicação.</param>
/// <param name="UltimasAplicacoes">Histórico das últimas aplicações antiparasitárias consideradas na análise.</param>
public sealed record RodizioAntiparasitarioDto(
    Guid AnimalId,
    bool AlertaResistencia,
    GrupoQuimicoAntiparasitario? GrupoQuimicoRepetido,
    int AplicacoesConsecutivasMesmoGrupo,
    string MensagemAlerta,
    IReadOnlyList<GrupoQuimicoAntiparasitario> GruposSugeridos,
    IReadOnlyList<HistoricoAntiparasitarioItemDto> UltimasAplicacoes);

/// <summary>
/// Dados de uma campanha profilática regional do catálogo sanitário.
/// </summary>
/// <param name="Id">Identificador único da campanha.</param>
/// <param name="NomeCampanha">Nome oficial ou descritivo da campanha.</param>
/// <param name="DoencaAlvo">Doença alvo da imunização (ex.: Febre Aftosa, Brucelose, Raiva).</param>
/// <param name="Uf">Sigla da Unidade Federativa (2 letras) ou <c>BR</c> para abrangência nacional.</param>
/// <param name="EspecieAlvo">Espécie animal contemplada pela campanha.</param>
/// <param name="MesInicio">Mês inicial da janela da campanha (1 a 12).</param>
/// <param name="MesFim">Mês final da janela da campanha (1 a 12).</param>
/// <param name="FaixaEtariaMinMeses">Idade mínima em meses para elegibilidade (opcional).</param>
/// <param name="FaixaEtariaMaxMeses">Idade máxima em meses para elegibilidade (opcional).</param>
/// <param name="Obrigatoria">Indica se a campanha é obrigatória pela legislação sanitária.</param>
/// <param name="Observacoes">Orientações técnicas complementares da campanha.</param>
public sealed record CampanhaProfilaticaDto(
    Guid Id,
    string NomeCampanha,
    string DoencaAlvo,
    string Uf,
    EspecieAnimal EspecieAlvo,
    int MesInicio,
    int MesFim,
    int? FaixaEtariaMinMeses,
    int? FaixaEtariaMaxMeses,
    bool Obrigatoria,
    string? Observacoes);

/// <summary>
/// Resumo de um animal elegível pendente em uma campanha profilática regional.
/// </summary>
/// <param name="AnimalId">Identificador único do animal.</param>
/// <param name="Nome">Nome ou identificação do animal.</param>
/// <param name="Especie">Espécie do animal.</param>
/// <param name="IdadeMeses">Idade em meses, quando cadastrada.</param>
public sealed record AnimalPendenteCampanhaDto(
    Guid AnimalId,
    string Nome,
    EspecieAnimal Especie,
    int? IdadeMeses);

/// <summary>
/// Resultado do cruzamento de uma campanha profilática regional com os animais elegíveis da propriedade.
/// </summary>
/// <param name="Campanha">Metadados da campanha profilática.</param>
/// <param name="Status">Situação consolidada (<c>Pendente</c>, <c>EmAndamento</c> ou <c>Cumprida</c>).</param>
/// <param name="TotalAnimaisElegiveis">Quantidade de animais do rebanho enquadrados na espécie e faixa etária da campanha.</param>
/// <param name="TotalAnimaisVacinados">Quantidade de animais elegíveis com vacinação compatível registrada no período.</param>
/// <param name="TotalAnimaisPendentes">Quantidade de animais elegíveis ainda sem registro compatível.</param>
/// <param name="AnimaisPendentes">Lista dos animais elegíveis pendentes para atalho rápido de registro.</param>
public sealed record ItemCalendarioRegionalDto(
    CampanhaProfilaticaDto Campanha,
    StatusCampanhaProfilatica Status,
    int TotalAnimaisElegiveis,
    int TotalAnimaisVacinados,
    int TotalAnimaisPendentes,
    IReadOnlyList<AnimalPendenteCampanhaDto> AnimaisPendentes);

/// <summary>
/// Resposta consolidada do calendário profilático regional para a propriedade ou filtro selecionado.
/// </summary>
/// <param name="UfReferencia">UF considerada no cruzamento (ou <c>BR</c> quando não há UF definida).</param>
/// <param name="AnoReferencia">Ano de referência utilizado na verificação das janelas de campanha.</param>
/// <param name="Campanhas">Lista de campanhas aplicáveis com status de cumprimento e animais pendentes.</param>
public sealed record CalendarioRegionalResponseDto(
    string UfReferencia,
    int AnoReferencia,
    IReadOnlyList<ItemCalendarioRegionalDto> Campanhas);

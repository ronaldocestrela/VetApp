using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Contracts.Vacinacao;

namespace VetApp.Shared.Contracts.Offline;

/// <summary>
/// Estado de sincronização de um rascunho de ficha de atendimento clínico armazenado localmente em SQLite WASM.
/// </summary>
public enum StatusSincronizacao
{
    /// <summary>
    /// Rascunho ainda em edição pelo veterinário; não entra na fila automática de envio.
    /// </summary>
    Rascunho = 1,

    /// <summary>
    /// Ficha concluída em campo aguardando envio ao servidor assim que houver conectividade.
    /// </summary>
    PendenteEnvio = 2,

    /// <summary>
    /// Ficha ou cadastro enviado e confirmado pela API com sucesso.
    /// </summary>
    Sincronizado = 3,

    /// <summary>
    /// Item pausado por conflito de negócio no servidor (ex.: proprietário já possui conta ativa), aguardando revisão do veterinário sem perda de dados.
    /// </summary>
    Conflito = 4,

    /// <summary>
    /// Item que falhou ao sincronizar por erro de validação ou regra de negócio no servidor, aguardando correção ou nova tentativa.
    /// </summary>
    Erro = 5
}

/// <summary>
/// Representa um cadastro de animal (e seu proprietário pendente) realizado offline pelo médico veterinário,
/// aguardando sincronização com a API e remapeamento de eventuais fichas clínicas vinculadas.
/// </summary>
/// <param name="LocalAnimalId">Identificador temporário local gerado no dispositivo (também usado como chave nos rascunhos locais até o sync).</param>
/// <param name="VeterinarioId">Identificador do médico veterinário autor do cadastro.</param>
/// <param name="DadosAnimal">Payload completo de cadastro do animal e do proprietário pendente.</param>
/// <param name="NomeProprietarioExibicao">Nome do proprietário para exibição imediata em tela e no cache offline.</param>
/// <param name="Status">Status atual na fila de sincronização (<see cref="StatusSincronizacao.PendenteEnvio"/>, <see cref="StatusSincronizacao.Conflito"/> ou <see cref="StatusSincronizacao.Sincronizado"/>).</param>
/// <param name="AtualizadoEmUtc">Data/hora UTC da última atualização local.</param>
/// <param name="UltimoErroSincronizacao">Mensagem de erro ou conflito retornada na última tentativa de sincronização.</param>
/// <param name="AnimalRemotoId">Identificador definitivo do animal retornado pela API após sincronização bem-sucedida.</param>
/// <param name="ProprietarioRemotoId">Identificador definitivo do proprietário retornado pela API após sincronização bem-sucedida.</param>
public sealed record AnimalPendenteOfflineDto(
    Guid LocalAnimalId,
    Guid VeterinarioId,
    CriarAnimalPeloVeterinarioRequest DadosAnimal,
    string NomeProprietarioExibicao,
    StatusSincronizacao Status,
    DateTime AtualizadoEmUtc,
    string? UltimoErroSincronizacao = null,
    Guid? AnimalRemotoId = null,
    Guid? ProprietarioRemotoId = null);

/// <summary>
/// Representa um rascunho ou ficha pendente de sincronização armazenado no banco SQLite WASM do cliente.
/// </summary>
/// <param name="LocalId">Identificador único local do rascunho.</param>
/// <param name="VeterinarioId">Identificador do médico veterinário proprietário do rascunho.</param>
/// <param name="AnimalId">Identificador do animal atendido.</param>
/// <param name="NomeAnimal">Nome do animal para exibição offline na fila de rascunhos.</param>
/// <param name="EspecieAnimal">Espécie do animal atendido.</param>
/// <param name="NomeProprietario">Nome do proprietário em cache, quando disponível.</param>
/// <param name="DadosFicha">Payload completo da ficha clínica pronto para envio à API.</param>
/// <param name="Status">Status atual na fila de sincronização offline.</param>
/// <param name="AtualizadoEmUtc">Data/hora UTC da última alteração local do rascunho.</param>
/// <param name="UltimoErroSincronizacao">Mensagem do último erro de sincronização, caso tenha ocorrido falha.</param>
/// <param name="AtendimentoRemotoId">Identificador gerado pelo servidor após sincronização bem-sucedida.</param>
public sealed record RascunhoAtendimentoOfflineDto(
    Guid LocalId,
    Guid VeterinarioId,
    Guid AnimalId,
    string NomeAnimal,
    EspecieAnimal EspecieAnimal,
    string? NomeProprietario,
    CriarAtendimentoClinicoRequest DadosFicha,
    StatusSincronizacao Status,
    DateTime AtualizadoEmUtc,
    string? UltimoErroSincronizacao = null,
    Guid? AtendimentoRemotoId = null);

/// <summary>
/// Representa o cache offline de um paciente autorizado armazenado no SQLite WASM para consulta em campo sem sinal.
/// </summary>
/// <param name="AnimalId">Identificador único do animal.</param>
/// <param name="NomeAnimal">Nome do animal.</param>
/// <param name="Especie">Espécie do animal.</param>
/// <param name="Raca">Raça do animal, quando informada.</param>
/// <param name="NomeProprietario">Nome completo do proprietário.</param>
/// <param name="DataConcessaoUtc">Data/hora UTC em que o acesso foi concedido ao veterinário.</param>
/// <param name="PesoKg">Último peso conhecido em quilogramas, quando disponível.</param>
/// <param name="TamanhoCm">Última altura/porte conhecida em centímetros, quando disponível.</param>
/// <param name="IdadeMeses">Idade aproximada em meses, quando disponível.</param>
/// <param name="SincronizadoEmUtc">Data/hora UTC em que o registro foi salvo no cache local.</param>
/// <param name="ProprietarioCadastroPendente">Indica se o proprietário do animal ainda não ativou a conta.</param>
/// <param name="PodeEditarAnimal">Indica se o veterinário pode editar/inativar o animal enquanto o proprietário estiver pendente.</param>
/// <param name="PendenteSincronizacao">Indica se o animal foi cadastrado offline e ainda aguarda envio ao servidor.</param>
public sealed record PacienteCacheOfflineDto(
    Guid AnimalId,
    string NomeAnimal,
    EspecieAnimal Especie,
    string? Raca,
    string NomeProprietario,
    DateTime DataConcessaoUtc,
    decimal? PesoKg = null,
    decimal? TamanhoCm = null,
    int? IdadeMeses = null,
    DateTime? SincronizadoEmUtc = null,
    bool ProprietarioCadastroPendente = false,
    bool PodeEditarAnimal = false,
    bool PendenteSincronizacao = false);

/// <summary>
/// Resultado consolidado da execução de um ciclo de sincronização da fila de cadastros e rascunhos pendentes.
/// </summary>
/// <param name="TotalProcessados">Quantidade total de itens pendentes avaliados no ciclo.</param>
/// <param name="Sincronizados">Quantidade de itens enviados com sucesso à API.</param>
/// <param name="Falhas">Quantidade de itens que falharam e permanecem pendentes ou em conflito.</param>
/// <param name="RequerReautenticacao">Indica se a sincronização foi interrompida por expiração do token JWT (HTTP 401).</param>
/// <param name="MensagensErro">Lista de mensagens descritivas de erros ocorridos durante o ciclo.</param>
/// <param name="Conflitos">Quantidade de itens pausados por conflito de negócio no servidor.</param>
/// <param name="TrialExpirado">Indica se a sincronização foi interrompida por expiração do período de teste gratuito de 14 dias (HTTP 402 / <c>TRIAL_EXPIRED</c>).</param>
public sealed record ResultadoSincronizacaoDto(
    int TotalProcessados,
    int Sincronizados,
    int Falhas,
    bool RequerReautenticacao,
    IReadOnlyList<string> MensagensErro,
    int Conflitos = 0,
    bool TrialExpirado = false);

/// <summary>
/// Representa um registro de vacina ou vermífugo salvo offline em SQLite WASM aguardando sincronização idempotente via <c>ClientRequestId</c>.
/// </summary>
/// <param name="LocalId">Identificador único local do registro na fila offline.</param>
/// <param name="ClientRequestId">Identificador idempotente enviado à API para evitar duplicidade em retentativas.</param>
/// <param name="UsuarioId">Identificador do usuário (veterinário ou proprietário) autor do registro.</param>
/// <param name="AnimalId">Identificador do animal (pode ser um <c>LocalAnimalId</c> temporário remapeado após sync).</param>
/// <param name="NomeAnimal">Nome do animal para exibição contextual na fila offline.</param>
/// <param name="DadosVacina">Payload completo do registro sanitário a enviar para a API.</param>
/// <param name="Status">Status atual na fila de sincronização (<see cref="StatusSincronizacao.PendenteEnvio"/>, <see cref="StatusSincronizacao.Sincronizado"/> ou <see cref="StatusSincronizacao.Erro"/>).</param>
/// <param name="AtualizadoEmUtc">Data/hora UTC da última alteração local.</param>
/// <param name="UltimoErroSincronizacao">Mensagem de erro retornada na última tentativa de envio, quando houver.</param>
/// <param name="VacinaRemotaId">Identificador definitivo retornado pela API após sincronização bem-sucedida.</param>
public sealed record VacinaPendenteOfflineDto(
    Guid LocalId,
    Guid ClientRequestId,
    Guid UsuarioId,
    Guid AnimalId,
    string NomeAnimal,
    CriarRegistroVacinaRequest DadosVacina,
    StatusSincronizacao Status,
    DateTime AtualizadoEmUtc,
    string? UltimoErroSincronizacao = null,
    Guid? VacinaRemotaId = null);

/// <summary>
/// Representa um registro de pesagem salvo offline em SQLite WASM aguardando sincronização idempotente via <c>ClientRequestId</c>.
/// </summary>
/// <param name="LocalId">Identificador único local da pesagem na fila offline.</param>
/// <param name="ClientRequestId">Identificador idempotente enviado à API para evitar duplicidade em retentativas.</param>
/// <param name="UsuarioId">Identificador do usuário (veterinário ou proprietário) autor do registro.</param>
/// <param name="AnimalId">Identificador do animal (pode ser um <c>LocalAnimalId</c> temporário remapeado após sync).</param>
/// <param name="NomeAnimal">Nome do animal para exibição contextual na fila offline.</param>
/// <param name="PesoKg">Peso aferido em quilogramas (maior que zero).</param>
/// <param name="DataPesagem">Data da pesagem.</param>
/// <param name="Observacoes">Observações opcionais da pesagem.</param>
/// <param name="Status">Status atual na fila de sincronização (<see cref="StatusSincronizacao.PendenteEnvio"/>, <see cref="StatusSincronizacao.Sincronizado"/> ou <see cref="StatusSincronizacao.Erro"/>).</param>
/// <param name="AtualizadoEmUtc">Data/hora UTC da última alteração local.</param>
/// <param name="UltimoErroSincronizacao">Mensagem de erro retornada na última tentativa de envio, quando houver.</param>
/// <param name="PesagemRemotaId">Identificador definitivo retornado pela API após sincronização bem-sucedida.</param>
public sealed record PesagemPendenteOfflineDto(
    Guid LocalId,
    Guid ClientRequestId,
    Guid UsuarioId,
    Guid AnimalId,
    string NomeAnimal,
    decimal PesoKg,
    DateOnly DataPesagem,
    string? Observacoes,
    StatusSincronizacao Status,
    DateTime AtualizadoEmUtc,
    string? UltimoErroSincronizacao = null,
    Guid? PesagemRemotaId = null);

/// <summary>
/// Preferências leves e metadados de sessão armazenados no <c>LocalStorage</c> do navegador.
/// </summary>
/// <param name="Tema">Identificador do tema de interface selecionado pelo usuário.</param>
/// <param name="UltimaSincronizacaoUtc">Data/hora UTC da última sincronização offline concluída com sucesso.</param>
public sealed record PreferenciasUsuarioDto(
    string Tema = "material",
    DateTime? UltimaSincronizacaoUtc = null);

using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.AtendimentoClinico;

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
    /// Ficha enviada e confirmada pela API com sucesso.
    /// </summary>
    Sincronizado = 3
}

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
    DateTime? SincronizadoEmUtc = null);

/// <summary>
/// Resultado consolidado da execução de um ciclo de sincronização da fila de rascunhos pendentes.
/// </summary>
/// <param name="TotalProcessados">Quantidade total de rascunhos pendentes avaliados no ciclo.</param>
/// <param name="Sincronizados">Quantidade de rascunhos enviados com sucesso à API.</param>
/// <param name="Falhas">Quantidade de rascunhos que falharam e permanecem pendentes.</param>
/// <param name="RequerReautenticacao">Indica se a sincronização foi interrompida por expiração do token JWT (HTTP 401).</param>
/// <param name="MensagensErro">Lista de mensagens descritivas de erros ocorridos durante o ciclo.</param>
public sealed record ResultadoSincronizacaoDto(
    int TotalProcessados,
    int Sincronizados,
    int Falhas,
    bool RequerReautenticacao,
    IReadOnlyList<string> MensagensErro);

/// <summary>
/// Preferências leves e metadados de sessão armazenados no <c>LocalStorage</c> do navegador.
/// </summary>
/// <param name="Tema">Identificador do tema de interface selecionado pelo usuário.</param>
/// <param name="UltimaSincronizacaoUtc">Data/hora UTC da última sincronização offline concluída com sucesso.</param>
public sealed record PreferenciasUsuarioDto(
    string Tema = "material",
    DateTime? UltimaSincronizacaoUtc = null);

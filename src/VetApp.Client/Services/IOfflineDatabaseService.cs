using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Offline;

namespace VetApp.Client.Services;

/// <summary>
/// Contrato da camada de persistência offline em <c>SQLite WASM</c> (<c>sql.js</c> + <c>IndexedDB</c>)
/// responsável por rascunhos de fichas clínicas e cache de pacientes autorizados.
/// </summary>
public interface IOfflineDatabaseService
{
    /// <summary>
    /// Substitui o cache local de pacientes autorizados do veterinário informado.
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário.</param>
    /// <param name="pacientes">Lista atualizada de pacientes autorizados.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    Task SalvarCachePacientesAsync(
        Guid veterinarioId,
        IReadOnlyList<PacienteCacheOfflineDto> pacientes,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os pacientes autorizados armazenados em cache local para consulta offline.
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Lista de pacientes em cache.</returns>
    Task<IReadOnlyList<PacienteCacheOfflineDto>> ListarCachePacientesAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Recupera do cache local os dados básicos de um paciente específico.
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário.</param>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Registro em cache ou <c>null</c> se não encontrado.</returns>
    Task<PacienteCacheOfflineDto?> ObterPacienteCacheAsync(
        Guid veterinarioId,
        Guid animalId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Insere ou atualiza um rascunho de ficha de atendimento clínico no SQLite WASM.
    /// </summary>
    /// <param name="rascunho">Dados do rascunho a persistir.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    Task SalvarRascunhoAsync(
        RascunhoAtendimentoOfflineDto rascunho,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém um rascunho salvo pelo seu identificador local.
    /// </summary>
    /// <param name="localId">Identificador local do rascunho.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O rascunho encontrado ou <c>null</c>.</returns>
    Task<RascunhoAtendimentoOfflineDto?> ObterRascunhoPorIdAsync(
        Guid localId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os rascunhos de um veterinário, opcionalmente filtrados por <see cref="StatusSincronizacao"/>.
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário.</param>
    /// <param name="filtroStatus">Status opcional para filtragem.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Lista de rascunhos correspondentes.</returns>
    Task<IReadOnlyList<RascunhoAtendimentoOfflineDto>> ListarRascunhosAsync(
        Guid veterinarioId,
        StatusSincronizacao? filtroStatus = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove definitivamente um rascunho local pelo seu identificador.
    /// </summary>
    /// <param name="localId">Identificador local do rascunho.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    Task RemoverRascunhoAsync(Guid localId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Conta quantos rascunhos de um veterinário estão em um determinado status.
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário.</param>
    /// <param name="status">Status desejado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Quantidade de rascunhos no status informado.</returns>
    Task<int> ContarRascunhosPorStatusAsync(
        Guid veterinarioId,
        StatusSincronizacao status,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Insere ou atualiza um cadastro de animal pendente de sincronização no SQLite WASM.
    /// </summary>
    /// <param name="animal">Dados do animal pendente a persistir.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    Task SalvarAnimalPendenteAsync(
        AnimalPendenteOfflineDto animal,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém um cadastro de animal pendente pelo seu identificador local temporário.
    /// </summary>
    /// <param name="localAnimalId">Identificador local do animal pendente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>O registro encontrado ou <c>null</c>.</returns>
    Task<AnimalPendenteOfflineDto?> ObterAnimalPendentePorIdAsync(
        Guid localAnimalId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os cadastros de animais offline de um veterinário, opcionalmente filtrados por status.
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário.</param>
    /// <param name="filtroStatus">Status opcional para filtragem.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Lista de animais pendentes.</returns>
    Task<IReadOnlyList<AnimalPendenteOfflineDto>> ListarAnimaisPendentesAsync(
        Guid veterinarioId,
        StatusSincronizacao? filtroStatus = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove definitivamente um cadastro de animal pendente pelo seu identificador local.
    /// </summary>
    /// <param name="localAnimalId">Identificador local do animal pendente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    Task RemoverAnimalPendenteAsync(
        Guid localAnimalId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Substitui o cache local de proprietários pendentes pré-cadastrados pelo veterinário.
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário.</param>
    /// <param name="proprietarios">Lista de proprietários pendentes.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    Task SalvarCacheProprietariosPendentesAsync(
        Guid veterinarioId,
        IReadOnlyList<ProprietarioPendenteDto> proprietarios,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os proprietários pendentes salvos em cache local para seleção offline.
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Lista de proprietários pendentes em cache.</returns>
    Task<IReadOnlyList<ProprietarioPendenteDto>> ListarCacheProprietariosPendentesAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Insere ou atualiza um registro de vacina ou vermífugo pendente de sincronização no SQLite WASM.
    /// </summary>
    /// <param name="vacina">Dados da vacina/vermífugo pendente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    Task SalvarVacinaPendenteAsync(
        VacinaPendenteOfflineDto vacina,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os registros de vacinas/vermífugos offline de um usuário, opcionalmente filtrados por status.
    /// </summary>
    /// <param name="usuarioId">Identificador do usuário.</param>
    /// <param name="filtroStatus">Status opcional para filtragem.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Lista de registros sanitários offline.</returns>
    Task<IReadOnlyList<VacinaPendenteOfflineDto>> ListarVacinasPendentesAsync(
        Guid usuarioId,
        StatusSincronizacao? filtroStatus = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove definitivamente um registro sanitário offline pelo seu identificador local.
    /// </summary>
    /// <param name="localId">Identificador local do registro.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    Task RemoverVacinaPendenteAsync(
        Guid localId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Conta quantos registros de vacinas/vermífugos offline de um usuário estão em um determinado status.
    /// </summary>
    /// <param name="usuarioId">Identificador do usuário.</param>
    /// <param name="status">Status desejado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Quantidade de registros no status informado.</returns>
    Task<int> ContarVacinasPorStatusAsync(
        Guid usuarioId,
        StatusSincronizacao status,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Insere ou atualiza um registro de pesagem pendente de sincronização no SQLite WASM.
    /// </summary>
    /// <param name="pesagem">Dados da pesagem pendente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    Task SalvarPesagemPendenteAsync(
        PesagemPendenteOfflineDto pesagem,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os registros de pesagens offline de um usuário, opcionalmente filtrados por status.
    /// </summary>
    /// <param name="usuarioId">Identificador do usuário.</param>
    /// <param name="filtroStatus">Status opcional para filtragem.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Lista de pesagens offline.</returns>
    Task<IReadOnlyList<PesagemPendenteOfflineDto>> ListarPesagensPendentesAsync(
        Guid usuarioId,
        StatusSincronizacao? filtroStatus = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove definitivamente um registro de pesagem offline pelo seu identificador local.
    /// </summary>
    /// <param name="localId">Identificador local da pesagem.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    Task RemoverPesagemPendenteAsync(
        Guid localId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Conta quantos registros de pesagens offline de um usuário estão em um determinado status.
    /// </summary>
    /// <param name="usuarioId">Identificador do usuário.</param>
    /// <param name="status">Status desejado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Quantidade de registros no status informado.</returns>
    Task<int> ContarPesagensPorStatusAsync(
        Guid usuarioId,
        StatusSincronizacao status,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Limpa o cache de pacientes do veterinário e, opcionalmente, também os rascunhos não sincronizados (uso no logout).
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário.</param>
    /// <param name="incluirRascunhosNaoSincronizados">Quando <c>true</c>, remove também rascunhos e pendentes; quando <c>false</c>, remove apenas sincronizados.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    Task LimparDadosVeterinarioAsync(
        Guid veterinarioId,
        bool incluirRascunhosNaoSincronizados,
        CancellationToken cancellationToken = default);
}

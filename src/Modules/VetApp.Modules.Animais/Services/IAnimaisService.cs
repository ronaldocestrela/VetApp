using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Results;

namespace VetApp.Modules.Animais.Services;

/// <summary>
/// Serviço de aplicação responsável pelo gerenciamento de animais de grande porte.
/// </summary>
public interface IAnimaisService
{
    /// <summary>
    /// Cadastra um novo animal vinculado ao proprietário autenticado.
    /// </summary>
    /// <param name="proprietarioId">Identificador do proprietário dono do animal.</param>
    /// <param name="request">Dados cadastrais do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="AnimalDto"/> criado.</returns>
    Task<Result<AnimalDto>> CriarAnimalAsync(
        Guid proprietarioId,
        CriarAnimalRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Cadastra um novo animal em nome de um proprietário pré-cadastrado (pendente), concedendo acesso automático ao veterinário autor.
    /// </summary>
    /// <param name="veterinarioId">Identificador do médico veterinário autenticado.</param>
    /// <param name="request">Dados do animal e do proprietário pendente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="AnimalDto"/> criado.</returns>
    Task<Result<AnimalDto>> CriarAnimalPeloVeterinarioAsync(
        Guid veterinarioId,
        CriarAnimalPeloVeterinarioRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atualiza os dados cadastrais de um animal ativo pelo proprietário dono ou, enquanto o proprietário estiver pendente, pelo veterinário autor do cadastro.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="request">Novos dados cadastrais do animal.</param>
    /// <param name="role">Role do usuário autenticado (<c>Proprietario</c> ou <c>Veterinario</c>).</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="AnimalDto"/> atualizado.</returns>
    Task<Result<AnimalDto>> AtualizarAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        AtualizarAnimalRequest request,
        string role = VetAppRoles.Proprietario,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Executa a inativação lógica (soft delete) de um animal pelo proprietário dono ou, enquanto o proprietário estiver pendente, pelo veterinário autor do cadastro.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado (<c>Proprietario</c> ou <c>Veterinario</c>).</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha tipada.</returns>
    Task<Result> InativarAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        string role = VetAppRoles.Proprietario,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém os detalhes de um animal ativo para o proprietário dono ou para um veterinário autorizado.
    /// </summary>
    /// <param name="animalId">Identificador do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado (<c>Proprietario</c> ou <c>Veterinario</c>).</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="AnimalDto"/>.</returns>
    Task<Result<AnimalDto>> ObterPorIdAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os animais ativos do proprietário com suporte a filtro por espécie e busca por nome ou identificador físico.
    /// </summary>
    /// <param name="proprietarioId">Identificador do proprietário.</param>
    /// <param name="especie">Filtro opcional por espécie.</param>
    /// <param name="busca">Texto opcional para busca parcial por nome ou código de brinco/chip RFID.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista ordenada de <see cref="AnimalDto"/>.</returns>
    Task<Result<IReadOnlyList<AnimalDto>>> ListarPorProprietarioAsync(
        Guid proprietarioId,
        EspecieAnimal? especie = null,
        string? busca = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtém a árvore genealógica (pedigree multi-geracional) e a lista de prole com desempenho nascimento → desmama.
    /// </summary>
    /// <param name="animalId">Identificador único do animal raiz.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado (<c>Proprietario</c> ou <c>Veterinario</c>).</param>
    /// <param name="profundidade">Profundidade de gerações ancestrais (entre 1 e 5; padrão 3).</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="PedigreeAnimalDto"/>.</returns>
    Task<Result<PedigreeAnimalDto>> ObterPedigreeAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        int profundidade = 3,
        CancellationToken cancellationToken = default);
}

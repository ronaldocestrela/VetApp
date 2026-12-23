using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Results;

namespace VetApp.Modules.Animais.Services;

/// <summary>
/// Serviço responsável pela rastreabilidade física de animais (identificadores como brincos/RFID)
/// e pelo fluxo seguro de QR Code individual (etiqueta imprimível e verificação de acesso na rota <c>/a/{animalId}</c>).
/// </summary>
public interface IRastreabilidadeService
{
    /// <summary>
    /// Vincula um novo identificador físico ativo ao animal informado.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado (<c>Proprietario</c> ou <c>Veterinario</c>).</param>
    /// <param name="request">Tipo e código do identificador físico.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="IdentificadorAnimalDto"/> criado.</returns>
    Task<Result<IdentificadorAnimalDto>> AdicionarIdentificadorAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CriarIdentificadorAnimalRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Lista os identificadores físicos ativos de um animal autorizado.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de identificadores ativos.</returns>
    Task<Result<IReadOnlyList<IdentificadorAnimalDto>>> ListarIdentificadoresAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Inativa logicamente um identificador físico vinculado a um animal.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="identificadorId">Identificador único do vínculo físico.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou erro tipado.</returns>
    Task<Result> InativarIdentificadorAsync(
        Guid animalId,
        Guid identificadorId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Busca animais acessíveis ao usuário autenticado a partir do número/código do brinco, chip RFID ou outro identificador físico.
    /// </summary>
    /// <param name="codigo">Termo parcial ou completo do código identificador.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com os animais correspondentes respeitando o isolamento de acesso.</returns>
    Task<Result<IReadOnlyList<BuscaAnimalPorIdentificadorDto>>> BuscarPorIdentificadorAsync(
        string codigo,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Avalia o estado de acesso de um usuário autenticado ao ler o QR Code individual de um animal (<c>/a/{animalId}</c>),
    /// sem vazar dados sensíveis quando o acesso não está autorizado.
    /// </summary>
    /// <param name="animalId">Identificador único do animal codificado no QR Code.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="QrCodeAcessoAnimalDto"/> ou erro <c>Forbidden</c>/<c>NotFound</c>.</returns>
    Task<Result<QrCodeAcessoAnimalDto>> VerificarAcessoQrCodeAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gera a etiqueta imprimível do QR Code individual do animal em formato PDF (QuestPDF) ou SVG vetorial.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="usuarioId">Identificador do usuário autenticado.</param>
    /// <param name="role">Role do usuário autenticado.</param>
    /// <param name="baseUrl">URL base pública da aplicação para compor o link <c>{baseUrl}/a/{animalId}</c>.</param>
    /// <param name="formato">Formato desejado (<c>pdf</c> ou <c>svg</c>; padrão <c>pdf</c>).</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com os bytes e metadados do arquivo gerado.</returns>
    Task<Result<EtiquetaQrCodeArquivoDto>> GerarEtiquetaQrCodeAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        string baseUrl,
        string? formato = "pdf",
        CancellationToken cancellationToken = default);
}

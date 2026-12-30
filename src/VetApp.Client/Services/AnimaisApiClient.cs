using System.Net.Http.Json;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Cliente HTTP tipado para consumir os endpoints do módulo <c>Animais</c> (<c>/api/v1/animais</c>).
/// </summary>
public sealed class AnimaisApiClient : IAnimaisApiClient
{
    private readonly HttpClient _httpClient;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AnimaisApiClient"/>.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP autenticado com JWT Bearer.</param>
    public AnimaisApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <summary>
    /// Lista os animais ativos do proprietário autenticado com filtros opcionais de espécie e busca por nome.
    /// </summary>
    /// <param name="especie">Filtro opcional por espécie.</param>
    /// <param name="busca">Filtro opcional por nome.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="AnimalDto"/>.</returns>
    public async Task<Result<IReadOnlyList<AnimalDto>>> ListarAsync(
        EspecieAnimal? especie = null,
        string? busca = null,
        CancellationToken cancellationToken = default)
    {
        var queryParams = new List<string>();
        if (especie.HasValue)
        {
            queryParams.Add($"especie={especie.Value}");
        }

        if (!string.IsNullOrWhiteSpace(busca))
        {
            queryParams.Add($"busca={Uri.EscapeDataString(busca.Trim())}");
        }

        var url = queryParams.Count > 0
            ? $"api/v1/animais?{string.Join('&', queryParams)}"
            : "api/v1/animais";

        var response = await _httpClient.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<AnimalDto>>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<AnimalDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<AnimalDto>>(lista);
    }

    /// <summary>
    /// Obtém os detalhes de um animal pelo seu identificador.
    /// </summary>
    /// <param name="id">Identificador único do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> contendo <see cref="AnimalDto"/>.</returns>
    public async Task<Result<AnimalDto>> ObterPorIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/animais/{id}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<AnimalDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<AnimalDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<AnimalDto>(Error.Failure("Animais.RespostaVazia", "Não foi possível ler os dados do animal."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Cadastra um novo animal para o proprietário autenticado.
    /// </summary>
    /// <param name="request">Dados do novo animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="AnimalDto"/> criado.</returns>
    public async Task<Result<AnimalDto>> CriarAsync(
        CriarAnimalRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync("api/v1/animais", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<AnimalDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<AnimalDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<AnimalDto>(Error.Failure("Animais.RespostaVazia", "Resposta inválida ao cadastrar animal."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Atualiza os dados cadastrais de um animal existente.
    /// </summary>
    /// <param name="id">Identificador do animal.</param>
    /// <param name="request">Novos dados do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="AnimalDto"/> atualizado.</returns>
    public async Task<Result<AnimalDto>> AtualizarAsync(
        Guid id,
        AtualizarAnimalRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PutAsJsonAsync($"api/v1/animais/{id}", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<AnimalDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<AnimalDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<AnimalDto>(Error.Failure("Animais.RespostaVazia", "Resposta inválida ao atualizar animal."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Inativa logicamente (soft delete) um animal do proprietário ou do veterinário autor enquanto pendente.
    /// </summary>
    /// <param name="id">Identificador do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha.</returns>
    public async Task<Result> InativarAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"api/v1/animais/{id}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<AnimalDto>> CriarPeloVeterinarioAsync(
        CriarAnimalPeloVeterinarioRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.PostAsJsonAsync("api/v1/animais/veterinario", request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<AnimalDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
            }

            var dto = await response.Content.ReadFromJsonAsync<AnimalDto>(cancellationToken: cancellationToken);
            return dto is null
                ? Result.Failure<AnimalDto>(Error.Failure("Animais.RespostaVazia", "Resposta inválida ao cadastrar animal."))
                : Result.Success(dto);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<AnimalDto>(Error.Failure(
                AtendimentoClinicoApiClient.CodigoErroRedeOffline,
                "Sem conexão com a internet no momento."));
        }
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ProprietarioPendenteDto>>> ListarProprietariosPendentesAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await _httpClient.GetAsync("api/v1/animais/proprietarios-pendentes", cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<IReadOnlyList<ProprietarioPendenteDto>>(
                    await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
            }

            var lista = await response.Content.ReadFromJsonAsync<List<ProprietarioPendenteDto>>(cancellationToken: cancellationToken) ?? [];
            return Result.Success<IReadOnlyList<ProprietarioPendenteDto>>(lista);
        }
        catch (HttpRequestException)
        {
            return Result.Failure<IReadOnlyList<ProprietarioPendenteDto>>(Error.Failure(
                AtendimentoClinicoApiClient.CodigoErroRedeOffline,
                "Sem conexão com a internet no momento."));
        }
    }

    /// <summary>
    /// Lista os identificadores físicos ativos vinculados a um animal.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de identificadores.</returns>
    public async Task<Result<IReadOnlyList<IdentificadorAnimalDto>>> ListarIdentificadoresAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/animais/{animalId}/identificadores", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<IdentificadorAnimalDto>>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<IdentificadorAnimalDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<IdentificadorAnimalDto>>(lista);
    }

    /// <summary>
    /// Vincula um novo identificador físico ao animal.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="request">Tipo e código do identificador.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o identificador criado.</returns>
    public async Task<Result<IdentificadorAnimalDto>> AdicionarIdentificadorAsync(
        Guid animalId,
        CriarIdentificadorAnimalRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync($"api/v1/animais/{animalId}/identificadores", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IdentificadorAnimalDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<IdentificadorAnimalDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<IdentificadorAnimalDto>(Error.Failure("Animais.RespostaVazia", "Resposta inválida ao cadastrar identificador."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Inativa um identificador físico vinculado ao animal.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="identificadorId">Identificador do registro a inativar.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou erro.</returns>
    public async Task<Result> InativarIdentificadorAsync(
        Guid animalId,
        Guid identificadorId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"api/v1/animais/{animalId}/identificadores/{identificadorId}", cancellationToken);
        return response.IsSuccessStatusCode
            ? Result.Success()
            : Result.Failure(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
    }

    /// <summary>
    /// Verifica o estado de acesso ao abrir o QR Code individual de um animal (<c>/a/{animalId}</c>).
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="QrCodeAcessoAnimalDto"/> ou erro HTTP tipado.</returns>
    public async Task<Result<QrCodeAcessoAnimalDto>> VerificarAcessoQrCodeAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/animais/{animalId}/qr-status", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<QrCodeAcessoAnimalDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<QrCodeAcessoAnimalDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<QrCodeAcessoAnimalDto>(Error.Failure("Animais.RespostaVazia", "Resposta inválida ao verificar QR Code."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Baixa a etiqueta imprimível do QR Code individual do animal em PDF ou SVG.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="baseUrl">Origem pública do cliente Blazor para compor o link <c>/a/{animalId}</c>.</param>
    /// <param name="formato">Formato desejado (<c>pdf</c> ou <c>svg</c>).</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com os bytes e nome do arquivo.</returns>
    public async Task<Result<(byte[] Conteudo, string NomeArquivo)>> BaixarEtiquetaQrCodeAsync(
        Guid animalId,
        string baseUrl,
        string formato = "pdf",
        CancellationToken cancellationToken = default)
    {
        var url = $"api/v1/animais/{animalId}/qrcode?formato={Uri.EscapeDataString(formato)}&baseUrl={Uri.EscapeDataString(baseUrl)}";
        var response = await _httpClient.GetAsync(url, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<(byte[], string)>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var nomeArquivo = response.Content.Headers.ContentDisposition?.FileNameStar
            ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
            ?? $"etiqueta-qrcode-{animalId:N}.{formato}";
        return Result.Success((bytes, nomeArquivo));
    }

    /// <summary>
    /// Lista os documentos sanitários oficiais anexados a um animal.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de documentos oficiais.</returns>
    public async Task<Result<IReadOnlyList<DocumentoSanitarioOficialDto>>> ListarDocumentosOficiaisAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/animais/{animalId}/documentos-oficiais", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<DocumentoSanitarioOficialDto>>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<DocumentoSanitarioOficialDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<DocumentoSanitarioOficialDto>>(lista);
    }

    /// <summary>
    /// Envia um documento sanitário oficial (PDF ou imagem) para armazenamento no MinIO.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="metadata">Metadados do exame ou guia.</param>
    /// <param name="conteudoArquivo">Bytes do arquivo.</param>
    /// <param name="nomeArquivo">Nome original do arquivo.</param>
    /// <param name="contentType">Tipo MIME do arquivo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="DocumentoSanitarioOficialDto"/> criado.</returns>
    public async Task<Result<DocumentoSanitarioOficialDto>> AnexarDocumentoOficialAsync(
        Guid animalId,
        CriarDocumentoSanitarioOficialRequest metadata,
        byte[] conteudoArquivo,
        string nomeArquivo,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(metadata.Tipo.ToString()), "tipo");
        form.Add(new StringContent(metadata.NumeroDocumento), "numeroDocumento");
        form.Add(new StringContent(metadata.LaboratorioOrgaoEmissor), "laboratorioOrgaoEmissor");
        form.Add(new StringContent(metadata.DataEmissao.ToString("yyyy-MM-dd")), "dataEmissao");
        if (metadata.DataValidade.HasValue)
        {
            form.Add(new StringContent(metadata.DataValidade.Value.ToString("yyyy-MM-dd")), "dataValidade");
        }

        form.Add(new StringContent(metadata.Resultado.ToString()), "resultado");

        var arquivoContent = new ByteArrayContent(conteudoArquivo);
        arquivoContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        form.Add(arquivoContent, "arquivo", nomeArquivo);

        var response = await _httpClient.PostAsync($"api/v1/animais/{animalId}/documentos-oficiais", form, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<DocumentoSanitarioOficialDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<DocumentoSanitarioOficialDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<DocumentoSanitarioOficialDto>(Error.Failure("Animais.RespostaVazia", "Resposta inválida ao anexar documento oficial."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Realiza download autenticado de um documento sanitário oficial preservando o tipo MIME original.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="documentoId">Identificador único do documento.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com os bytes, nome original e tipo MIME (<c>Content-Type</c>) do arquivo.</returns>
    public async Task<Result<(byte[] Conteudo, string NomeArquivo, string ContentType)>> BaixarDocumentoOficialAsync(
        Guid animalId,
        Guid documentoId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/animais/{animalId}/documentos-oficiais/{documentoId}/download", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<(byte[], string, string)>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var contentType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
        var nomeArquivo = response.Content.Headers.ContentDisposition?.FileNameStar
            ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
            ?? $"documento-{documentoId:N}";
        return Result.Success((bytes, nomeArquivo, contentType));
    }

    /// <summary>
    /// Exclui um documento sanitário oficial do animal.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="documentoId">Identificador único do documento.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou erro.</returns>
    public async Task<Result> ExcluirDocumentoOficialAsync(
        Guid animalId,
        Guid documentoId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"api/v1/animais/{animalId}/documentos-oficiais/{documentoId}", cancellationToken);
        return response.IsSuccessStatusCode
            ? Result.Success()
            : Result.Failure(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
    }

    /// <summary>
    /// Obtém o resumo consolidado para conferência e emissão da Guia de Trânsito Animal (GTA).
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="ResumoGtaAnimalDto"/>.</returns>
    public async Task<Result<ResumoGtaAnimalDto>> ObterResumoGtaAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/animais/{animalId}/resumo-gta", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<ResumoGtaAnimalDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<ResumoGtaAnimalDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<ResumoGtaAnimalDto>(Error.Failure("Animais.RespostaVazia", "Não foi possível carregar o resumo de GTA."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Baixa o documento PDF consolidado do resumo para emissão de GTA.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com os bytes do PDF e o nome sugerido do arquivo.</returns>
    public async Task<Result<(byte[] Conteudo, string NomeArquivo)>> BaixarResumoGtaPdfAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/animais/{animalId}/resumo-gta/pdf", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<(byte[], string)>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var nomeArquivo = response.Content.Headers.ContentDisposition?.FileNameStar
            ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
            ?? $"resumo-gta-{animalId:N}.pdf";
        return Result.Success((bytes, nomeArquivo));
    }

    /// <summary>
    /// Obtém a árvore genealógica multi-geracional (pedigree) e desempenho da prole de um animal.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="profundidade">Profundidade de gerações (1 a 5; padrão 3).</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="PedigreeAnimalDto"/>.</returns>
    public async Task<Result<PedigreeAnimalDto>> ObterPedigreeAsync(
        Guid animalId,
        int profundidade = 3,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/animais/{animalId}/pedigree?profundidade={profundidade}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<PedigreeAnimalDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<PedigreeAnimalDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<PedigreeAnimalDto>(Error.Failure("Animais.RespostaVazia", "Não foi possível carregar o pedigree do animal."))
            : Result.Success(dto);
    }
}

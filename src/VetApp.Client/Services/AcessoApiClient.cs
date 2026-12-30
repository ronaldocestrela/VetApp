using System.Net.Http.Json;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Results;

namespace VetApp.Client.Services;

/// <summary>
/// Cliente HTTP tipado para consumir os endpoints do módulo <c>Acesso</c> (<c>/api/v1/acessos</c>).
/// </summary>
public sealed class AcessoApiClient
{
    private readonly HttpClient _httpClient;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AcessoApiClient"/>.
    /// </summary>
    /// <param name="httpClient">Cliente HTTP autenticado com JWT Bearer.</param>
    public AcessoApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    /// <summary>
    /// Gera um novo código de acesso temporário (24h) para um animal do proprietário autenticado.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="nivelPermissao">Nível de permissão concedido no resgate do convite.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="ConviteAcessoDto"/> gerado.</returns>
    public async Task<Result<ConviteAcessoDto>> GerarConviteAsync(
        Guid animalId,
        NivelPermissaoAcesso nivelPermissao = NivelPermissaoAcesso.EdicaoTotal,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync(
            "api/v1/acessos/convites",
            new GerarConviteAcessoRequest(animalId, nivelPermissao),
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<ConviteAcessoDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<ConviteAcessoDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<ConviteAcessoDto>(Error.Failure("Acesso.RespostaVazia", "Não foi possível ler o convite gerado."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Resgata um código de acesso para vincular o animal ao médico veterinário autenticado.
    /// </summary>
    /// <param name="codigoAcesso">Código alfanumérico de 8 caracteres.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="AcessoVeterinarioDto"/> criado.</returns>
    public async Task<Result<AcessoVeterinarioDto>> ResgatarConviteAsync(
        string codigoAcesso,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync(
            "api/v1/acessos/resgatar",
            new ResgatarConviteAcessoRequest(codigoAcesso),
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<AcessoVeterinarioDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<AcessoVeterinarioDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<AcessoVeterinarioDto>(Error.Failure("Acesso.RespostaVazia", "Resposta inválida ao resgatar código."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Revoga imediatamente a permissão de acesso de um médico veterinário.
    /// </summary>
    /// <param name="acessoId">Identificador único da permissão de acesso.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha.</returns>
    public async Task<Result> RevogarAcessoAsync(
        Guid acessoId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.DeleteAsync($"api/v1/acessos/{acessoId}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        return Result.Success();
    }

    /// <summary>
    /// Lista os médicos veterinários com acesso ativo ou revogado para um animal do proprietário.
    /// </summary>
    /// <param name="animalId">Identificador único do animal.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="AcessoVeterinarioDto"/>.</returns>
    public async Task<Result<IReadOnlyList<AcessoVeterinarioDto>>> ListarAcessosPorAnimalAsync(
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"api/v1/acessos/animal/{animalId}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<AcessoVeterinarioDto>>(
                await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<AcessoVeterinarioDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<AcessoVeterinarioDto>>(lista);
    }

    /// <summary>
    /// Lista todos os animais ativos para os quais o médico veterinário autenticado possui acesso vigente.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="PacienteAutorizadoDto"/>.</returns>
    public async Task<Result<IReadOnlyList<PacienteAutorizadoDto>>> ListarMeusPacientesAsync(
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync("api/v1/acessos/meus-pacientes", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<PacienteAutorizadoDto>>(
                await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<PacienteAutorizadoDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<PacienteAutorizadoDto>>(lista);
    }

    /// <summary>
    /// Lista os pacientes autorizados do médico veterinário agrupados por propriedade rural/proprietário,
    /// com contadores de animais, pendências sanitárias e data do último atendimento clínico.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de <see cref="PropriedadePacientesDto"/>.</returns>
    public async Task<Result<IReadOnlyList<PropriedadePacientesDto>>> ListarMeusPacientesPorPropriedadeAsync(
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync("api/v1/acessos/meus-pacientes/por-propriedade", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<PropriedadePacientesDto>>(
                await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<PropriedadePacientesDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<PropriedadePacientesDto>>(lista);
    }

    /// <summary>
    /// Atualiza o nível de permissão de um acesso ativo.
    /// </summary>
    /// <param name="acessoId">Identificador único do acesso.</param>
    /// <param name="nivelPermissao">Novo nível de permissão.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="AcessoVeterinarioDto"/> atualizado.</returns>
    public async Task<Result<AcessoVeterinarioDto>> AtualizarPermissaoAsync(
        Guid acessoId,
        NivelPermissaoAcesso nivelPermissao,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PatchAsJsonAsync(
            $"api/v1/acessos/{acessoId}/permissao",
            new AtualizarPermissaoAcessoRequest(nivelPermissao),
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<AcessoVeterinarioDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<AcessoVeterinarioDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<AcessoVeterinarioDto>(Error.Failure("Acesso.RespostaVazia", "Não foi possível ler a permissão atualizada."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Busca médicos veterinários ativos por e-mail ou CRMV/UF.
    /// </summary>
    /// <param name="termo">Termo de busca (e-mail, CRMV ou CRMV/UF).</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de médicos veterinários encontrados.</returns>
    public async Task<Result<IReadOnlyList<VeterinarioBuscaDto>>> BuscarVeterinariosAsync(
        string termo,
        CancellationToken cancellationToken = default)
    {
        var encoded = Uri.EscapeDataString(termo ?? string.Empty);
        var response = await _httpClient.GetAsync($"api/v1/acessos/buscar-veterinario?termo={encoded}", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<VeterinarioBuscaDto>>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<VeterinarioBuscaDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<VeterinarioBuscaDto>>(lista);
    }

    /// <summary>
    /// Concede acesso direto a um médico veterinário selecionado sem código temporário.
    /// </summary>
    /// <param name="request">Dados de concessão direta.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com o <see cref="AcessoVeterinarioDto"/> criado.</returns>
    public async Task<Result<AcessoVeterinarioDto>> ConcederAcessoDiretoAsync(
        ConcederAcessoDiretoRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync("api/v1/acessos/conceder-direto", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<AcessoVeterinarioDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<AcessoVeterinarioDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<AcessoVeterinarioDto>(Error.Failure("Acesso.RespostaVazia", "Não foi possível ler o acesso concedido."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Abre uma solicitação rápida de acesso de um médico veterinário junto a um proprietário.
    /// </summary>
    /// <param name="request">Requisição contendo e-mail ou telefone do proprietário, animal opcional e nível solicitado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a <see cref="SolicitacaoAcessoDto"/> criada.</returns>
    public async Task<Result<SolicitacaoAcessoDto>> CriarSolicitacaoAsync(
        CriarSolicitacaoAcessoRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync("api/v1/acessos/solicitacoes", request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<SolicitacaoAcessoDto>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var dto = await response.Content.ReadFromJsonAsync<SolicitacaoAcessoDto>(cancellationToken: cancellationToken);
        return dto is null
            ? Result.Failure<SolicitacaoAcessoDto>(Error.Failure("Acesso.RespostaVazia", "Não foi possível ler a solicitação criada."))
            : Result.Success(dto);
    }

    /// <summary>
    /// Lista as solicitações de acesso pendentes recebidas pelo proprietário autenticado.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de solicitações pendentes.</returns>
    public async Task<Result<IReadOnlyList<SolicitacaoAcessoDto>>> ListarSolicitacoesPendentesAsync(
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync("api/v1/acessos/solicitacoes/pendentes", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<SolicitacaoAcessoDto>>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<SolicitacaoAcessoDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<SolicitacaoAcessoDto>>(lista);
    }

    /// <summary>
    /// Aprova uma solicitação de acesso pendente liberando os animais selecionados.
    /// </summary>
    /// <param name="solicitacaoId">Identificador único da solicitação.</param>
    /// <param name="request">Seleção de animais e nível de permissão aprovado.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result{T}"/> com a lista de acessos ativados.</returns>
    public async Task<Result<IReadOnlyList<AcessoVeterinarioDto>>> AprovarSolicitacaoAsync(
        Guid solicitacaoId,
        AprovarSolicitacaoAcessoRequest request,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsJsonAsync(
            $"api/v1/acessos/solicitacoes/{solicitacaoId}/aprovar",
            request,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure<IReadOnlyList<AcessoVeterinarioDto>>(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        var lista = await response.Content.ReadFromJsonAsync<List<AcessoVeterinarioDto>>(cancellationToken: cancellationToken) ?? [];
        return Result.Success<IReadOnlyList<AcessoVeterinarioDto>>(lista);
    }

    /// <summary>
    /// Recusa uma solicitação de acesso pendente.
    /// </summary>
    /// <param name="solicitacaoId">Identificador único da solicitação.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou falha.</returns>
    public async Task<Result> RecusarSolicitacaoAsync(
        Guid solicitacaoId,
        CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.PostAsync($"api/v1/acessos/solicitacoes/{solicitacaoId}/recusar", null, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return Result.Failure(await ApiErrorReader.LerErroHttpAsync(response, cancellationToken));
        }

        return Result.Success();
    }
}

using System.Text.Json;
using VetApp.Shared.Contracts.Offline;

namespace VetApp.Client.Services;

/// <summary>
/// Gerencia preferências de interface e metadados leves de sessão no <c>LocalStorage</c> do navegador,
/// conforme separação de responsabilidades definida no ADR-0003.
/// </summary>
public sealed class PreferenciasLocalStorageService
{
    /// <summary>
    /// Chave utilizada no <c>localStorage</c> para armazenar as preferências locais do usuário.
    /// </summary>
    public const string StorageKey = "vetapp.prefs.v1";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly ILocalStorageService _localStorage;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="PreferenciasLocalStorageService"/>.
    /// </summary>
    /// <param name="localStorage">Serviço de acesso ao <c>localStorage</c>.</param>
    public PreferenciasLocalStorageService(ILocalStorageService localStorage)
    {
        _localStorage = localStorage;
    }

    /// <summary>
    /// Recupera as preferências persistidas ou retorna os valores padrão quando ausentes/corrompidas.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <returns>Preferências atuais do usuário.</returns>
    public async Task<PreferenciasUsuarioDto> ObterAsync(CancellationToken cancellationToken = default)
    {
        var json = await _localStorage.GetItemAsync(StorageKey, cancellationToken);
        if (string.IsNullOrWhiteSpace(json))
        {
            return new PreferenciasUsuarioDto();
        }

        try
        {
            return JsonSerializer.Deserialize<PreferenciasUsuarioDto>(json, JsonOptions) ?? new PreferenciasUsuarioDto();
        }
        catch (JsonException)
        {
            return new PreferenciasUsuarioDto();
        }
    }

    /// <summary>
    /// Persiste as preferências atualizadas no <c>LocalStorage</c>.
    /// </summary>
    /// <param name="preferencias">Preferências a salvar.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    public async Task SalvarAsync(PreferenciasUsuarioDto preferencias, CancellationToken cancellationToken = default)
    {
        var json = JsonSerializer.Serialize(preferencias, JsonOptions);
        await _localStorage.SetItemAsync(StorageKey, json, cancellationToken);
    }

    /// <summary>
    /// Atualiza o carimbo de data/hora UTC da última sincronização offline bem-sucedida.
    /// </summary>
    /// <param name="dataUtc">Data/hora UTC da sincronização.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    public async Task RegistrarUltimaSincronizacaoAsync(DateTime dataUtc, CancellationToken cancellationToken = default)
    {
        var atual = await ObterAsync(cancellationToken);
        await SalvarAsync(atual with { UltimaSincronizacaoUtc = dataUtc }, cancellationToken);
    }

    /// <summary>
    /// Remove as preferências locais do <c>LocalStorage</c> ao encerrar a sessão.
    /// </summary>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    public Task LimparAsync(CancellationToken cancellationToken = default)
        => _localStorage.RemoveItemAsync(StorageKey, cancellationToken).AsTask();
}

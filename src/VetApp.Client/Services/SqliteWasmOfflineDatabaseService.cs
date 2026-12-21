using System.Text.Json;
using Microsoft.JSInterop;
using VetApp.Shared.Contracts.Offline;

namespace VetApp.Client.Services;

/// <summary>
/// Implementação de <see cref="IOfflineDatabaseService"/> via JS Interop sobre <c>sql.js</c> (SQLite WASM)
/// com persistência binária automática em <c>IndexedDB</c>.
/// </summary>
public sealed class SqliteWasmOfflineDatabaseService : IOfflineDatabaseService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IJSRuntime _jsRuntime;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="SqliteWasmOfflineDatabaseService"/>.
    /// </summary>
    /// <param name="jsRuntime">Runtime de interoperabilidade JavaScript do Blazor.</param>
    public SqliteWasmOfflineDatabaseService(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    /// <inheritdoc />
    public async Task SalvarCachePacientesAsync(
        Guid veterinarioId,
        IReadOnlyList<PacienteCacheOfflineDto> pacientes,
        CancellationToken cancellationToken = default)
    {
        var agoraIso = DateTime.UtcNow.ToString("O");
        var itensJs = pacientes.Select(p => new
        {
            animalId = p.AnimalId.ToString(),
            payloadJson = JsonSerializer.Serialize(p with { SincronizadoEmUtc = p.SincronizadoEmUtc ?? DateTime.UtcNow }, JsonOptions),
            atualizadoEmUtc = agoraIso
        }).ToArray();

        await _jsRuntime.InvokeVoidAsync(
            "vetAppOffline.salvarCachePacientes",
            cancellationToken,
            veterinarioId.ToString(),
            itensJs);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PacienteCacheOfflineDto>> ListarCachePacientesAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default)
    {
        var payloads = await _jsRuntime.InvokeAsync<string[]>(
            "vetAppOffline.listarCachePacientes",
            cancellationToken,
            veterinarioId.ToString());

        var lista = new List<PacienteCacheOfflineDto>(payloads.Length);
        foreach (var json in payloads)
        {
            var dto = JsonSerializer.Deserialize<PacienteCacheOfflineDto>(json, JsonOptions);
            if (dto is not null)
            {
                lista.Add(dto);
            }
        }

        return lista;
    }

    /// <inheritdoc />
    public async Task<PacienteCacheOfflineDto?> ObterPacienteCacheAsync(
        Guid veterinarioId,
        Guid animalId,
        CancellationToken cancellationToken = default)
    {
        var json = await _jsRuntime.InvokeAsync<string?>(
            "vetAppOffline.obterPacienteCache",
            cancellationToken,
            veterinarioId.ToString(),
            animalId.ToString());

        return string.IsNullOrWhiteSpace(json)
            ? null
            : JsonSerializer.Deserialize<PacienteCacheOfflineDto>(json, JsonOptions);
    }

    /// <inheritdoc />
    public async Task SalvarRascunhoAsync(
        RascunhoAtendimentoOfflineDto rascunho,
        CancellationToken cancellationToken = default)
    {
        var payloadJson = JsonSerializer.Serialize(rascunho, JsonOptions);
        var registro = new
        {
            localId = rascunho.LocalId.ToString(),
            veterinarioId = rascunho.VeterinarioId.ToString(),
            animalId = rascunho.AnimalId.ToString(),
            status = (int)rascunho.Status,
            payloadJson,
            atualizadoEmUtc = rascunho.AtualizadoEmUtc.ToString("O"),
            ultimoErro = rascunho.UltimoErroSincronizacao,
            atendimentoRemotoId = rascunho.AtendimentoRemotoId?.ToString()
        };

        await _jsRuntime.InvokeVoidAsync("vetAppOffline.salvarRascunho", cancellationToken, registro);
    }

    /// <inheritdoc />
    public async Task<RascunhoAtendimentoOfflineDto?> ObterRascunhoPorIdAsync(
        Guid localId,
        CancellationToken cancellationToken = default)
    {
        var json = await _jsRuntime.InvokeAsync<string?>(
            "vetAppOffline.obterRascunhoPorId",
            cancellationToken,
            localId.ToString());

        return string.IsNullOrWhiteSpace(json)
            ? null
            : JsonSerializer.Deserialize<RascunhoAtendimentoOfflineDto>(json, JsonOptions);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<RascunhoAtendimentoOfflineDto>> ListarRascunhosAsync(
        Guid veterinarioId,
        StatusSincronizacao? filtroStatus = null,
        CancellationToken cancellationToken = default)
    {
        object? statusArg = filtroStatus.HasValue ? (int)filtroStatus.Value : null;
        var payloads = await _jsRuntime.InvokeAsync<string[]>(
            "vetAppOffline.listarRascunhos",
            cancellationToken,
            veterinarioId.ToString(),
            statusArg);

        var lista = new List<RascunhoAtendimentoOfflineDto>(payloads.Length);
        foreach (var json in payloads)
        {
            var dto = JsonSerializer.Deserialize<RascunhoAtendimentoOfflineDto>(json, JsonOptions);
            if (dto is not null)
            {
                lista.Add(dto);
            }
        }

        return lista;
    }

    /// <inheritdoc />
    public async Task RemoverRascunhoAsync(Guid localId, CancellationToken cancellationToken = default)
    {
        await _jsRuntime.InvokeVoidAsync(
            "vetAppOffline.removerRascunho",
            cancellationToken,
            localId.ToString());
    }

    /// <inheritdoc />
    public async Task<int> ContarRascunhosPorStatusAsync(
        Guid veterinarioId,
        StatusSincronizacao status,
        CancellationToken cancellationToken = default)
    {
        return await _jsRuntime.InvokeAsync<int>(
            "vetAppOffline.contarRascunhosPorStatus",
            cancellationToken,
            veterinarioId.ToString(),
            (int)status);
    }

    /// <inheritdoc />
    public async Task LimparDadosVeterinarioAsync(
        Guid veterinarioId,
        bool incluirRascunhosNaoSincronizados,
        CancellationToken cancellationToken = default)
    {
        await _jsRuntime.InvokeVoidAsync(
            "vetAppOffline.limparDadosVeterinario",
            cancellationToken,
            veterinarioId.ToString(),
            incluirRascunhosNaoSincronizados);
    }
}

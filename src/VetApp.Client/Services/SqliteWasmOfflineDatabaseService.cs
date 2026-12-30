using System.Text.Json;
using Microsoft.JSInterop;
using VetApp.Shared.Contracts.Identidade;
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
    public async Task SalvarAnimalPendenteAsync(
        AnimalPendenteOfflineDto animal,
        CancellationToken cancellationToken = default)
    {
        var payloadJson = JsonSerializer.Serialize(animal, JsonOptions);
        var registro = new
        {
            localAnimalId = animal.LocalAnimalId.ToString(),
            veterinarioId = animal.VeterinarioId.ToString(),
            status = (int)animal.Status,
            payloadJson,
            atualizadoEmUtc = animal.AtualizadoEmUtc.ToString("O"),
            ultimoErro = animal.UltimoErroSincronizacao,
            animalRemotoId = animal.AnimalRemotoId?.ToString()
        };

        await _jsRuntime.InvokeVoidAsync("vetAppOffline.salvarAnimalPendente", cancellationToken, registro);
    }

    /// <inheritdoc />
    public async Task<AnimalPendenteOfflineDto?> ObterAnimalPendentePorIdAsync(
        Guid localAnimalId,
        CancellationToken cancellationToken = default)
    {
        var json = await _jsRuntime.InvokeAsync<string?>(
            "vetAppOffline.obterAnimalPendentePorId",
            cancellationToken,
            localAnimalId.ToString());

        return string.IsNullOrWhiteSpace(json)
            ? null
            : JsonSerializer.Deserialize<AnimalPendenteOfflineDto>(json, JsonOptions);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AnimalPendenteOfflineDto>> ListarAnimaisPendentesAsync(
        Guid veterinarioId,
        StatusSincronizacao? filtroStatus = null,
        CancellationToken cancellationToken = default)
    {
        object? statusArg = filtroStatus.HasValue ? (int)filtroStatus.Value : null;
        var payloads = await _jsRuntime.InvokeAsync<string[]>(
            "vetAppOffline.listarAnimaisPendentes",
            cancellationToken,
            veterinarioId.ToString(),
            statusArg);

        var lista = new List<AnimalPendenteOfflineDto>(payloads.Length);
        foreach (var json in payloads)
        {
            var dto = JsonSerializer.Deserialize<AnimalPendenteOfflineDto>(json, JsonOptions);
            if (dto is not null)
            {
                lista.Add(dto);
            }
        }

        return lista;
    }

    /// <inheritdoc />
    public async Task RemoverAnimalPendenteAsync(
        Guid localAnimalId,
        CancellationToken cancellationToken = default)
    {
        await _jsRuntime.InvokeVoidAsync(
            "vetAppOffline.removerAnimalPendente",
            cancellationToken,
            localAnimalId.ToString());
    }

    /// <inheritdoc />
    public async Task SalvarCacheProprietariosPendentesAsync(
        Guid veterinarioId,
        IReadOnlyList<ProprietarioPendenteDto> proprietarios,
        CancellationToken cancellationToken = default)
    {
        var agoraIso = DateTime.UtcNow.ToString("O");
        var itensJs = proprietarios.Select(p => new
        {
            proprietarioId = p.Id.ToString(),
            payloadJson = JsonSerializer.Serialize(p, JsonOptions),
            atualizadoEmUtc = agoraIso
        }).ToArray();

        await _jsRuntime.InvokeVoidAsync(
            "vetAppOffline.salvarCacheProprietariosPendentes",
            cancellationToken,
            veterinarioId.ToString(),
            itensJs);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ProprietarioPendenteDto>> ListarCacheProprietariosPendentesAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default)
    {
        var payloads = await _jsRuntime.InvokeAsync<string[]>(
            "vetAppOffline.listarCacheProprietariosPendentes",
            cancellationToken,
            veterinarioId.ToString());

        var lista = new List<ProprietarioPendenteDto>(payloads.Length);
        foreach (var json in payloads)
        {
            var dto = JsonSerializer.Deserialize<ProprietarioPendenteDto>(json, JsonOptions);
            if (dto is not null)
            {
                lista.Add(dto);
            }
        }

        return lista;
    }

    /// <inheritdoc />
    public async Task SalvarVacinaPendenteAsync(
        VacinaPendenteOfflineDto vacina,
        CancellationToken cancellationToken = default)
    {
        var payloadJson = JsonSerializer.Serialize(vacina, JsonOptions);
        var registro = new
        {
            localId = vacina.LocalId.ToString(),
            clientRequestId = vacina.ClientRequestId.ToString(),
            usuarioId = vacina.UsuarioId.ToString(),
            animalId = vacina.AnimalId.ToString(),
            status = (int)vacina.Status,
            payloadJson,
            atualizadoEmUtc = vacina.AtualizadoEmUtc.ToString("O"),
            ultimoErro = vacina.UltimoErroSincronizacao,
            vacinaRemotaId = vacina.VacinaRemotaId?.ToString()
        };

        await _jsRuntime.InvokeVoidAsync("vetAppOffline.salvarVacinaPendente", cancellationToken, registro);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<VacinaPendenteOfflineDto>> ListarVacinasPendentesAsync(
        Guid usuarioId,
        StatusSincronizacao? filtroStatus = null,
        CancellationToken cancellationToken = default)
    {
        object? statusArg = filtroStatus.HasValue ? (int)filtroStatus.Value : null;
        var payloads = await _jsRuntime.InvokeAsync<string[]>(
            "vetAppOffline.listarVacinasPendentes",
            cancellationToken,
            usuarioId.ToString(),
            statusArg);

        var lista = new List<VacinaPendenteOfflineDto>(payloads.Length);
        foreach (var json in payloads)
        {
            var dto = JsonSerializer.Deserialize<VacinaPendenteOfflineDto>(json, JsonOptions);
            if (dto is not null)
            {
                lista.Add(dto);
            }
        }

        return lista;
    }

    /// <inheritdoc />
    public async Task RemoverVacinaPendenteAsync(
        Guid localId,
        CancellationToken cancellationToken = default)
    {
        await _jsRuntime.InvokeVoidAsync(
            "vetAppOffline.removerVacinaPendente",
            cancellationToken,
            localId.ToString());
    }

    /// <inheritdoc />
    public async Task<int> ContarVacinasPorStatusAsync(
        Guid usuarioId,
        StatusSincronizacao status,
        CancellationToken cancellationToken = default)
    {
        return await _jsRuntime.InvokeAsync<int>(
            "vetAppOffline.contarVacinasPorStatus",
            cancellationToken,
            usuarioId.ToString(),
            (int)status);
    }

    /// <inheritdoc />
    public async Task SalvarPesagemPendenteAsync(
        PesagemPendenteOfflineDto pesagem,
        CancellationToken cancellationToken = default)
    {
        var payloadJson = JsonSerializer.Serialize(pesagem, JsonOptions);
        var registro = new
        {
            localId = pesagem.LocalId.ToString(),
            clientRequestId = pesagem.ClientRequestId.ToString(),
            usuarioId = pesagem.UsuarioId.ToString(),
            animalId = pesagem.AnimalId.ToString(),
            status = (int)pesagem.Status,
            payloadJson,
            atualizadoEmUtc = pesagem.AtualizadoEmUtc.ToString("O"),
            ultimoErro = pesagem.UltimoErroSincronizacao,
            pesagemRemotaId = pesagem.PesagemRemotaId?.ToString()
        };

        await _jsRuntime.InvokeVoidAsync("vetAppOffline.salvarPesagemPendente", cancellationToken, registro);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PesagemPendenteOfflineDto>> ListarPesagensPendentesAsync(
        Guid usuarioId,
        StatusSincronizacao? filtroStatus = null,
        CancellationToken cancellationToken = default)
    {
        object? statusArg = filtroStatus.HasValue ? (int)filtroStatus.Value : null;
        var payloads = await _jsRuntime.InvokeAsync<string[]>(
            "vetAppOffline.listarPesagensPendentes",
            cancellationToken,
            usuarioId.ToString(),
            statusArg);

        var lista = new List<PesagemPendenteOfflineDto>(payloads.Length);
        foreach (var json in payloads)
        {
            var dto = JsonSerializer.Deserialize<PesagemPendenteOfflineDto>(json, JsonOptions);
            if (dto is not null)
            {
                lista.Add(dto);
            }
        }

        return lista;
    }

    /// <inheritdoc />
    public async Task RemoverPesagemPendenteAsync(
        Guid localId,
        CancellationToken cancellationToken = default)
    {
        await _jsRuntime.InvokeVoidAsync(
            "vetAppOffline.removerPesagemPendente",
            cancellationToken,
            localId.ToString());
    }

    /// <inheritdoc />
    public async Task<int> ContarPesagensPorStatusAsync(
        Guid usuarioId,
        StatusSincronizacao status,
        CancellationToken cancellationToken = default)
    {
        return await _jsRuntime.InvokeAsync<int>(
            "vetAppOffline.contarPesagensPorStatus",
            cancellationToken,
            usuarioId.ToString(),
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

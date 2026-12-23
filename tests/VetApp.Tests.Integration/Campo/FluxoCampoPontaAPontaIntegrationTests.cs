using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using VetApp.Client.Services;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Offline;
using VetApp.Shared.Contracts.Vacinacao;
using VetApp.Tests.Integration.Infrastructure;

namespace VetApp.Tests.Integration.Campo;

/// <summary>
/// Teste de integração ponta a ponta validando integralmente a jornada de campo de 8 etapas
/// definida na Fase 7.2 do roadmap do MVP:
/// Proprietário → Animal → Vacina/Vermífugo → Código de Acesso → Veterinário/Resgate →
/// Ficha Clínica (rascunho offline + sincronização posterior) → PDF → Visualização pelo Proprietário →
/// Revogação e bloqueio imediato.
/// </summary>
public sealed class FluxoCampoPontaAPontaIntegrationTests
{
    /// <summary>
    /// Executa todas as 8 etapas do fluxo de campo em sequência sobre a pipeline HTTP real da API
    /// integrada ao serviço de sincronização offline do cliente.
    /// </summary>
    [Fact]
    public async Task FluxoCompletoDeCampo_TodasAsOitoEtapas_DevemExecutarComSucessoEBloqueioAposRevogacao()
    {
        using var factory = new VetAppWebApplicationFactory();
        using var clientProprietario = factory.CreateClient();
        using var clientVeterinario = factory.CreateClient();

        // ---------------------------------------------------------------------
        // Etapa 1: Cadastro do Proprietário -> Cadastro de um Animal (Equino)
        // ---------------------------------------------------------------------
        var regPropResponse = await clientProprietario.PostAsJsonAsync(
            "/api/v1/auth/registrar-proprietario",
            new RegistrarProprietarioRequest
            {
                NomeCompleto = "Carlos Fazenda",
                Email = "carlos.campo@vetapp.test",
                Telefone = "(31) 99999-1111",
                Senha = "SenhaForte123",
                NomePropriedade = "Haras Serra Azul",
                EnderecoPropriedade = "Estrada Vicinal Km 8",
                Cidade = "Uberaba",
                Estado = "MG"
            });

        Assert.Equal(HttpStatusCode.Created, regPropResponse.StatusCode);
        var authProp = await regPropResponse.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(authProp);
        clientProprietario.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", authProp!.AccessToken);

        var criarAnimalResponse = await clientProprietario.PostAsJsonAsync(
            "/api/v1/animais",
            new CriarAnimalRequest(
                Nome: "Relâmpago",
                Especie: EspecieAnimal.Equino,
                Raca: "Mangalarga Marchador",
                IdadeMeses: 54,
                TamanhoCm: 155.0m,
                PesoKg: 480.0m,
                Alimentacao: "Feno de tifton, capim e ração balanceada",
                AmbienteVive: "Baia ampla com piquete diurno"));

        Assert.Equal(HttpStatusCode.Created, criarAnimalResponse.StatusCode);
        var animal = await criarAnimalResponse.Content.ReadFromJsonAsync<AnimalDto>();
        Assert.NotNull(animal);
        Assert.Equal("Relâmpago", animal!.Nome);

        // ---------------------------------------------------------------------
        // Etapa 2: Registro de uma Vacina/Vermífugo
        // ---------------------------------------------------------------------
        var criarVacinaResponse = await clientProprietario.PostAsJsonAsync(
            $"/api/v1/animais/{animal.Id}/vacinas",
            new CriarRegistroVacinaRequest(
                Tipo: TipoAplicacaoSanitaria.Vacina,
                NomeProduto: "Vacina Antirrábica Equina",
                DataAplicacao: DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(-5)),
                ProximaDose: DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(360)),
                Observacoes: "Lote 2026-CAMPO, aplicação sem reações."));

        Assert.Equal(HttpStatusCode.Created, criarVacinaResponse.StatusCode);
        var vacina = await criarVacinaResponse.Content.ReadFromJsonAsync<RegistroVacinaDto>();
        Assert.NotNull(vacina);
        Assert.Equal(StatusSanitario.EmDia, vacina!.Status);

        // ---------------------------------------------------------------------
        // Etapa 3: Geração de Código de Acesso pelo Proprietário
        // ---------------------------------------------------------------------
        var gerarConviteResponse = await clientProprietario.PostAsJsonAsync(
            "/api/v1/acessos/convites",
            new GerarConviteAcessoRequest(animal.Id));

        Assert.Equal(HttpStatusCode.Created, gerarConviteResponse.StatusCode);
        var convite = await gerarConviteResponse.Content.ReadFromJsonAsync<ConviteAcessoDto>();
        Assert.NotNull(convite);
        Assert.Equal(8, convite!.CodigoAcesso.Length);

        // ---------------------------------------------------------------------
        // Etapa 4: Cadastro/Login do Veterinário -> Resgate do Código
        // ---------------------------------------------------------------------
        var regVetResponse = await clientVeterinario.PostAsJsonAsync(
            "/api/v1/auth/registrar-veterinario",
            new RegistrarVeterinarioRequest
            {
                NomeCompleto = "Dra. Helena Campos",
                Email = "helena.vet@vetapp.test",
                Telefone = "(31) 98888-2222",
                Senha = "SenhaForte123",
                Crmv = "54321",
                UfCrmv = "MG"
            });

        Assert.Equal(HttpStatusCode.Created, regVetResponse.StatusCode);

        var loginVetResponse = await clientVeterinario.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest
            {
                Email = "helena.vet@vetapp.test",
                Senha = "SenhaForte123"
            });

        Assert.Equal(HttpStatusCode.OK, loginVetResponse.StatusCode);
        var authVet = await loginVetResponse.Content.ReadFromJsonAsync<AuthResponseDto>();
        Assert.NotNull(authVet);
        clientVeterinario.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", authVet!.AccessToken);

        var resgatarResponse = await clientVeterinario.PostAsJsonAsync(
            "/api/v1/acessos/resgatar",
            new ResgatarConviteAcessoRequest(convite.CodigoAcesso));

        Assert.Equal(HttpStatusCode.Created, resgatarResponse.StatusCode);
        var acesso = await resgatarResponse.Content.ReadFromJsonAsync<AcessoVeterinarioDto>();
        Assert.NotNull(acesso);
        Assert.True(acesso!.Ativo);

        // Confirma que o animal aparece em /meus-pacientes do veterinário
        var pacientesResponse = await clientVeterinario.GetAsync("/api/v1/acessos/meus-pacientes");
        Assert.Equal(HttpStatusCode.OK, pacientesResponse.StatusCode);
        var pacientes = await pacientesResponse.Content.ReadFromJsonAsync<List<PacienteAutorizadoDto>>();
        Assert.NotNull(pacientes);
        Assert.Contains(pacientes!, p => p.AnimalId == animal.Id);

        // ---------------------------------------------------------------------
        // Etapa 5: Preenchimento da Ficha Clínica completa (rascunho offline + envio posterior)
        // ---------------------------------------------------------------------
        var offlineDb = new InMemoryOfflineDatabaseService();
        var connectivity = new ToggleConnectivityService(isOnline: false);
        var prefs = new PreferenciasLocalStorageService(new InMemoryLocalStorageService());
        var atendimentoApiClient = new AtendimentoClinicoApiClient(clientVeterinario);
        var syncService = new OfflineSyncService(offlineDb, atendimentoApiClient, connectivity, prefs);

        var rascunhoOffline = new RascunhoAtendimentoOfflineDto(
            LocalId: Guid.NewGuid(),
            VeterinarioId: authVet.Usuario.Id,
            AnimalId: animal.Id,
            NomeAnimal: animal.Nome,
            EspecieAnimal: animal.Especie,
            NomeProprietario: authProp.Usuario.NomeCompleto,
            DadosFicha: new CriarAtendimentoClinicoRequest(
                AnimalId: animal.Id,
                DataAtendimentoUtc: DateTime.UtcNow,
                QueixaPrincipal: "Claudicação aguda em membro anterior direito após cavalgada.",
                HistoricoMedicoPregresso: "Vacinação em dia, sem cirurgias prévias.",
                FormaContencao: "Cabresto em tronco de contenção.",
                Temperamento: Temperamento.Docil,
                NivelConsciencia: NivelConsciencia.Alerta,
                Postura: Postura.Quadrupedal,
                EstadoNutricional: EstadoNutricional.Regular,
                FrequenciaCardiacaBpm: 38,
                ClassificacaoFC: ClassificacaoFrequenciaCardiaca.Normocardia,
                FrequenciaRespiratoriaMpm: 16,
                ClassificacaoFR: ClassificacaoFrequenciaRespiratoria.Normopneia,
                TemperaturaCelsius: 37.8m,
                ClassificacaoTemp: ClassificacaoTemperatura.Normotermia,
                Hidratacao: "Normal",
                Mucosa: "Rósea úmida",
                GloboOcular: "Normal",
                Comportamento: "Calmo e colaborativo",
                TempoPreenchimentoCapilar: "2s",
                Pulso: "Forte e regular",
                ExamesSistemas:
                [
                    new ExameSistemaRequest(
                        Sistema: SistemaCorporal.Locomotor,
                        Inspecao: "Edema discreto em boleto anterior direito.",
                        Ausculta: null,
                        Palpacao: "Aumento de temperatura local e sensibilidade leve.",
                        Percussao: "Pinçamento de casco negativo."),
                    new ExameSistemaRequest(
                        Sistema: SistemaCorporal.Cardiaco,
                        Inspecao: "Sem alterações.",
                        Ausculta: "Bulhas normofonéticas sem sopros.",
                        Palpacao: "Choque precordial normal.",
                        Percussao: "Área cardíaca preservada.")
                ],
                SuspeitaClinica: "Entorse leve de articulação metacarpofalangeana.",
                ExamesComplementares: "Ultrassonografia tendínea de controle em 5 dias.",
                Prognostico: "Favorável",
                PrescricaoTratamentos: "Repouso em baia por 7 dias, ducha fria 2x/dia e AINE conforme prescrição."),
            Status: StatusSincronizacao.PendenteEnvio,
            AtualizadoEmUtc: DateTime.UtcNow);

        await offlineDb.SalvarRascunhoAsync(rascunhoOffline);

        // Enquanto offline, a sincronização não envia e preserva a fila pendente
        var syncOfflineResult = await syncService.SincronizarPendentesAsync(authVet.Usuario.Id);
        Assert.True(syncOfflineResult.IsFailure);
        Assert.Equal(1, await offlineDb.ContarRascunhosPorStatusAsync(authVet.Usuario.Id, StatusSincronizacao.PendenteEnvio));

        // Ao retornar a conexão, a sincronização envia o rascunho real para a API
        connectivity.SetOnline(true);
        var syncOnlineResult = await syncService.SincronizarPendentesAsync(authVet.Usuario.Id);
        Assert.True(syncOnlineResult.IsSuccess);
        Assert.Equal(1, syncOnlineResult.Value.Sincronizados);
        Assert.Equal(0, syncOnlineResult.Value.Falhas);

        var rascunhoSincronizado = await offlineDb.ObterRascunhoPorIdAsync(rascunhoOffline.LocalId);
        Assert.NotNull(rascunhoSincronizado);
        Assert.Equal(StatusSincronizacao.Sincronizado, rascunhoSincronizado!.Status);
        Assert.NotNull(rascunhoSincronizado.AtendimentoRemotoId);

        var atendimentoId = rascunhoSincronizado.AtendimentoRemotoId!.Value;

        // ---------------------------------------------------------------------
        // Etapa 6: Download/Compartilhamento do PDF gerado
        // ---------------------------------------------------------------------
        var pdfVetResponse = await clientVeterinario.GetAsync($"/api/v1/atendimentos/{atendimentoId}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfVetResponse.StatusCode);
        Assert.Equal("application/pdf", pdfVetResponse.Content.Headers.ContentType?.MediaType);

        var pdfBytes = await pdfVetResponse.Content.ReadAsByteArrayAsync();
        Assert.True(pdfBytes.Length > 500, "O PDF gerado deve possuir conteúdo substancial.");
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));

        var fileName = pdfVetResponse.Content.Headers.ContentDisposition?.FileNameStar
            ?? pdfVetResponse.Content.Headers.ContentDisposition?.FileName;
        Assert.False(string.IsNullOrWhiteSpace(fileName));
        Assert.EndsWith(".pdf", fileName!.Trim('"'), StringComparison.OrdinalIgnoreCase);

        // ---------------------------------------------------------------------
        // Etapa 7: Visualização do atendimento no painel do Proprietário
        // ---------------------------------------------------------------------
        var historicoPropResponse = await clientProprietario.GetAsync($"/api/v1/atendimentos/animal/{animal.Id}");
        Assert.Equal(HttpStatusCode.OK, historicoPropResponse.StatusCode);
        var historicoProp = await historicoPropResponse.Content.ReadFromJsonAsync<List<AtendimentoClinicoResumoDto>>();
        Assert.NotNull(historicoProp);
        Assert.Single(historicoProp!);
        Assert.Equal(atendimentoId, historicoProp[0].Id);
        Assert.Equal(2, historicoProp[0].QuantidadeSistemasAvaliados);

        var detalhePropResponse = await clientProprietario.GetAsync($"/api/v1/atendimentos/{atendimentoId}");
        Assert.Equal(HttpStatusCode.OK, detalhePropResponse.StatusCode);
        var detalheProp = await detalhePropResponse.Content.ReadFromJsonAsync<AtendimentoClinicoDetalheDto>();
        Assert.NotNull(detalheProp);
        Assert.Equal("Dra. Helena Campos", detalheProp!.NomeVeterinario);
        Assert.Equal(2, detalheProp.ExamesSistemas.Count);

        var pdfPropResponse = await clientProprietario.GetAsync($"/api/v1/atendimentos/{atendimentoId}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfPropResponse.StatusCode);

        // ---------------------------------------------------------------------
        // Etapa 8: Revogação do acesso pelo Proprietário e bloqueio imediato do Veterinário
        // ---------------------------------------------------------------------
        var revogarResponse = await clientProprietario.DeleteAsync($"/api/v1/acessos/{acesso.Id}");
        Assert.Equal(HttpStatusCode.NoContent, revogarResponse.StatusCode);

        // Confirma bloqueio imediato (403 Forbidden) em todas as operações do veterinário para o animal
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await clientVeterinario.GetAsync($"/api/v1/animais/{animal.Id}")).StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await clientVeterinario.GetAsync($"/api/v1/animais/{animal.Id}/vacinas")).StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await clientVeterinario.GetAsync($"/api/v1/atendimentos/animal/{animal.Id}")).StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await clientVeterinario.GetAsync($"/api/v1/atendimentos/{atendimentoId}")).StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await clientVeterinario.GetAsync($"/api/v1/atendimentos/{atendimentoId}/pdf")).StatusCode);

        var novoAtendimentoBloqueado = await clientVeterinario.PostAsJsonAsync(
            "/api/v1/atendimentos",
            rascunhoOffline.DadosFicha);
        Assert.Equal(HttpStatusCode.Forbidden, novoAtendimentoBloqueado.StatusCode);

        // Confirma que o animal foi removido da lista de pacientes ativos do veterinário
        var pacientesPosRevogacao = await clientVeterinario.GetFromJsonAsync<List<PacienteAutorizadoDto>>(
            "/api/v1/acessos/meus-pacientes");
        Assert.NotNull(pacientesPosRevogacao);
        Assert.DoesNotContain(pacientesPosRevogacao!, p => p.AnimalId == animal.Id);
    }

    private sealed class ToggleConnectivityService(bool isOnline) : IConnectivityService
    {
        public bool IsOnline { get; private set; } = isOnline;
        public event Func<bool, Task>? ConnectivityChanged { add { } remove { } }
        public void SetOnline(bool online) => IsOnline = online;
        public Task InitializeAsync() => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class InMemoryLocalStorageService : ILocalStorageService
    {
        private readonly Dictionary<string, string> _store = [];

        public ValueTask<string?> GetItemAsync(string key, CancellationToken cancellationToken = default)
            => ValueTask.FromResult(_store.TryGetValue(key, out var value) ? value : null);

        public ValueTask SetItemAsync(string key, string value, CancellationToken cancellationToken = default)
        {
            _store[key] = value;
            return ValueTask.CompletedTask;
        }

        public ValueTask RemoveItemAsync(string key, CancellationToken cancellationToken = default)
        {
            _store.Remove(key);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class InMemoryOfflineDatabaseService : IOfflineDatabaseService
    {
        private readonly Dictionary<Guid, RascunhoAtendimentoOfflineDto> _rascunhos = [];
        private readonly Dictionary<Guid, List<PacienteCacheOfflineDto>> _pacientes = [];

        public Task SalvarCachePacientesAsync(Guid veterinarioId, IReadOnlyList<PacienteCacheOfflineDto> pacientes, CancellationToken cancellationToken = default)
        {
            _pacientes[veterinarioId] = pacientes.ToList();
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<PacienteCacheOfflineDto>> ListarCachePacientesAsync(Guid veterinarioId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<PacienteCacheOfflineDto>>(_pacientes.TryGetValue(veterinarioId, out var list) ? list : []);

        public Task<PacienteCacheOfflineDto?> ObterPacienteCacheAsync(Guid veterinarioId, Guid animalId, CancellationToken cancellationToken = default)
            => Task.FromResult(_pacientes.TryGetValue(veterinarioId, out var list) ? list.FirstOrDefault(p => p.AnimalId == animalId) : null);

        public Task SalvarRascunhoAsync(RascunhoAtendimentoOfflineDto rascunho, CancellationToken cancellationToken = default)
        {
            _rascunhos[rascunho.LocalId] = rascunho;
            return Task.CompletedTask;
        }

        public Task<RascunhoAtendimentoOfflineDto?> ObterRascunhoPorIdAsync(Guid localId, CancellationToken cancellationToken = default)
            => Task.FromResult(_rascunhos.TryGetValue(localId, out var rascunho) ? rascunho : null);

        public Task<IReadOnlyList<RascunhoAtendimentoOfflineDto>> ListarRascunhosAsync(Guid veterinarioId, StatusSincronizacao? filtroStatus = null, CancellationToken cancellationToken = default)
        {
            var query = _rascunhos.Values.Where(r => r.VeterinarioId == veterinarioId);
            if (filtroStatus.HasValue)
            {
                query = query.Where(r => r.Status == filtroStatus.Value);
            }

            return Task.FromResult<IReadOnlyList<RascunhoAtendimentoOfflineDto>>(query.ToList());
        }

        public Task RemoverRascunhoAsync(Guid localId, CancellationToken cancellationToken = default)
        {
            _rascunhos.Remove(localId);
            return Task.CompletedTask;
        }

        public Task<int> ContarRascunhosPorStatusAsync(Guid veterinarioId, StatusSincronizacao status, CancellationToken cancellationToken = default)
            => Task.FromResult(_rascunhos.Values.Count(r => r.VeterinarioId == veterinarioId && r.Status == status));

        public Task SalvarAnimalPendenteAsync(AnimalPendenteOfflineDto animal, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<AnimalPendenteOfflineDto?> ObterAnimalPendentePorIdAsync(Guid localAnimalId, CancellationToken cancellationToken = default)
            => Task.FromResult<AnimalPendenteOfflineDto?>(null);

        public Task<IReadOnlyList<AnimalPendenteOfflineDto>> ListarAnimaisPendentesAsync(Guid veterinarioId, StatusSincronizacao? filtroStatus = null, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AnimalPendenteOfflineDto>>([]);

        public Task RemoverAnimalPendenteAsync(Guid localAnimalId, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task SalvarCacheProprietariosPendentesAsync(Guid veterinarioId, IReadOnlyList<ProprietarioPendenteDto> proprietarios, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<IReadOnlyList<ProprietarioPendenteDto>> ListarCacheProprietariosPendentesAsync(Guid veterinarioId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<ProprietarioPendenteDto>>([]);

        public Task SalvarVacinaPendenteAsync(VacinaPendenteOfflineDto vacina, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<IReadOnlyList<VacinaPendenteOfflineDto>> ListarVacinasPendentesAsync(Guid usuarioId, StatusSincronizacao? filtroStatus = null, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<VacinaPendenteOfflineDto>>([]);

        public Task RemoverVacinaPendenteAsync(Guid localId, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<int> ContarVacinasPorStatusAsync(Guid usuarioId, StatusSincronizacao status, CancellationToken cancellationToken = default)
            => Task.FromResult(0);

        public Task SalvarPesagemPendenteAsync(PesagemPendenteOfflineDto pesagem, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<IReadOnlyList<PesagemPendenteOfflineDto>> ListarPesagensPendentesAsync(Guid usuarioId, StatusSincronizacao? filtroStatus = null, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<PesagemPendenteOfflineDto>>([]);

        public Task RemoverPesagemPendenteAsync(Guid localId, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<int> ContarPesagensPorStatusAsync(Guid usuarioId, StatusSincronizacao status, CancellationToken cancellationToken = default)
            => Task.FromResult(0);

        public Task LimparDadosVeterinarioAsync(Guid veterinarioId, bool incluirRascunhosNaoSincronizados, CancellationToken cancellationToken = default)
        {
            _pacientes.Remove(veterinarioId);
            foreach (var key in _rascunhos
                .Where(kv => kv.Value.VeterinarioId == veterinarioId
                    && (incluirRascunhosNaoSincronizados || kv.Value.Status == StatusSincronizacao.Sincronizado))
                .Select(kv => kv.Key)
                .ToList())
            {
                _rascunhos.Remove(key);
            }

            return Task.CompletedTask;
        }
    }
}

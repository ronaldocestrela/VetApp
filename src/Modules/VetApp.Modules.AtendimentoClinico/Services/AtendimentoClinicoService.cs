using Microsoft.EntityFrameworkCore;
using VetApp.Modules.AtendimentoClinico.Data;
using VetApp.Modules.AtendimentoClinico.Data.Entities;
using VetApp.Modules.AtendimentoClinico.Validation;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;
using VetApp.Shared.Storage;

namespace VetApp.Modules.AtendimentoClinico.Services;

/// <summary>
/// Implementação do serviço de aplicação do módulo <c>AtendimentoClinico</c>,
/// comunicando-se exclusivamente via contratos públicos (<see cref="IAcessoModuleApi"/>,
/// <see cref="IAnimaisModuleApi"/> e <see cref="IIdentidadeModuleApi"/>).
/// </summary>
public sealed class AtendimentoClinicoService : IAtendimentoClinicoService
{
    private readonly AtendimentoClinicoDbContext _dbContext;
    private readonly IAnimaisModuleApi _animaisModuleApi;
    private readonly IAcessoModuleApi _acessoModuleApi;
    private readonly IIdentidadeModuleApi _identidadeModuleApi;
    private readonly TimeProvider _timeProvider;
    private readonly IAtendimentoClinicoPdfGenerator _pdfGenerator;
    private readonly IClassificadorFuncoesVitais _classificadorFuncoesVitais;
    private readonly IFileStorageService? _fileStorageService;
    private readonly IFinanceiroModuleApi? _financeiroModuleApi;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AtendimentoClinicoService"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo de Atendimento Clínico.</param>
    /// <param name="animaisModuleApi">Contrato público do módulo de Animais.</param>
    /// <param name="acessoModuleApi">Contrato público do módulo de Acesso.</param>
    /// <param name="identidadeModuleApi">Contrato público do módulo de Identidade.</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    /// <param name="pdfGenerator">Gerador de PDF da ficha clínica (opcional em testes unitários que não exercitam PDF).</param>
    /// <param name="classificadorFuncoesVitais">Serviço de classificação automática de funções vitais por espécie.</param>
    /// <param name="fileStorageService">Serviço de storage (MinIO/S3) opcional para carregar a rubrica PNG do veterinário no PDF.</param>
    /// <param name="financeiroModuleApi">Contrato público opcional do módulo Financeiro para incluir resumo da visita e Pix no PDF.</param>
    public AtendimentoClinicoService(
        AtendimentoClinicoDbContext dbContext,
        IAnimaisModuleApi animaisModuleApi,
        IAcessoModuleApi acessoModuleApi,
        IIdentidadeModuleApi identidadeModuleApi,
        TimeProvider timeProvider,
        IAtendimentoClinicoPdfGenerator? pdfGenerator = null,
        IClassificadorFuncoesVitais? classificadorFuncoesVitais = null,
        IFileStorageService? fileStorageService = null,
        IFinanceiroModuleApi? financeiroModuleApi = null)
    {
        _dbContext = dbContext;
        _animaisModuleApi = animaisModuleApi;
        _acessoModuleApi = acessoModuleApi;
        _identidadeModuleApi = identidadeModuleApi;
        _timeProvider = timeProvider;
        _pdfGenerator = pdfGenerator ?? new QuestPdfAtendimentoClinicoGenerator();
        _classificadorFuncoesVitais = classificadorFuncoesVitais ?? new ClassificadorFuncoesVitais();
        _fileStorageService = fileStorageService;
        _financeiroModuleApi = financeiroModuleApi;
    }

    /// <inheritdoc />
    public async Task<Result<AtendimentoClinicoDetalheDto>> CriarAsync(
        Guid veterinarioId,
        CriarAtendimentoClinicoRequest request,
        CancellationToken cancellationToken = default)
    {
        var validacao = AtendimentoClinicoValidacoes.ValidarCriacao(request);
        if (validacao.IsFailure)
        {
            return Result.Failure<AtendimentoClinicoDetalheDto>(validacao.Error);
        }

        var animalResult = await _animaisModuleApi.ObterResumoAnimalAsync(request.AnimalId, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<AtendimentoClinicoDetalheDto>(animalResult.Error);
        }

        var animal = animalResult.Value;
        if (!animal.Ativo)
        {
            return Result.Failure<AtendimentoClinicoDetalheDto>(Error.NotFound(
                "AtendimentoClinico.AnimalInativo",
                "Não é possível registrar atendimento para um animal inativo."));
        }

        // Regra obrigatória de privacidade: somente veterinários com permissão ativa de edição total podem registrar atendimentos.
        var acessoResult = await _acessoModuleApi.VeterinarioPossuiPermissaoEdicaoAsync(
            veterinarioId,
            request.AnimalId,
            cancellationToken);

        if (acessoResult.IsFailure)
        {
            return Result.Failure<AtendimentoClinicoDetalheDto>(acessoResult.Error);
        }

        if (!acessoResult.Value)
        {
            return Result.Failure<AtendimentoClinicoDetalheDto>(Error.Forbidden(
                "AtendimentoClinico.AcessoNegado",
                "Você não possui permissão de edição total ativa do proprietário para registrar atendimento para este animal."));
        }

        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var dataAtendimentoUtc = request.DataAtendimentoUtc.HasValue
            ? DateTime.SpecifyKind(request.DataAtendimentoUtc.Value.ToUniversalTime(), DateTimeKind.Utc)
            : agoraUtc;

        var atendimentoId = Guid.NewGuid();
        var entidade = new Data.Entities.AtendimentoClinico
        {
            Id = atendimentoId,
            AnimalId = request.AnimalId,
            VeterinarioId = veterinarioId,
            DataAtendimentoUtc = dataAtendimentoUtc,
            DataCadastroUtc = agoraUtc,
            QueixaPrincipal = request.QueixaPrincipal.Trim(),
            HistoricoMedicoPregresso = NormalizarOpcional(request.HistoricoMedicoPregresso),
            FormaContencao = NormalizarOpcional(request.FormaContencao),
            Temperamento = request.Temperamento,
            NivelConsciencia = request.NivelConsciencia,
            Postura = request.Postura,
            EstadoNutricional = request.EstadoNutricional,
            FrequenciaCardiacaBpm = request.FrequenciaCardiacaBpm,
            // Classifica automaticamente conforme a espécie apenas quando o veterinário não informou classificação manual.
            ClassificacaoFC = request.ClassificacaoFC
                ?? _classificadorFuncoesVitais.ClassificarFrequenciaCardiaca(animal.Especie, request.FrequenciaCardiacaBpm),
            FrequenciaRespiratoriaMpm = request.FrequenciaRespiratoriaMpm,
            ClassificacaoFR = request.ClassificacaoFR
                ?? _classificadorFuncoesVitais.ClassificarFrequenciaRespiratoria(animal.Especie, request.FrequenciaRespiratoriaMpm),
            TemperaturaCelsius = request.TemperaturaCelsius,
            ClassificacaoTemp = request.ClassificacaoTemp
                ?? _classificadorFuncoesVitais.ClassificarTemperatura(animal.Especie, request.TemperaturaCelsius),
            Hidratacao = NormalizarOpcional(request.Hidratacao),
            Mucosa = NormalizarOpcional(request.Mucosa),
            GloboOcular = NormalizarOpcional(request.GloboOcular),
            Comportamento = NormalizarOpcional(request.Comportamento),
            TempoPreenchimentoCapilar = NormalizarOpcional(request.TempoPreenchimentoCapilar),
            Pulso = NormalizarOpcional(request.Pulso),
            SuspeitaClinica = NormalizarOpcional(request.SuspeitaClinica),
            ExamesComplementares = NormalizarOpcional(request.ExamesComplementares),
            Prognostico = NormalizarOpcional(request.Prognostico),
            PrescricaoTratamentos = NormalizarOpcional(request.PrescricaoTratamentos)
        };

        // Persiste apenas os sistemas corporais que efetivamente possuem algum achado preenchido.
        if (request.ExamesSistemas is { Count: > 0 })
        {
            foreach (var exame in request.ExamesSistemas)
            {
                var inspecao = NormalizarOpcional(exame.Inspecao);
                var ausculta = NormalizarOpcional(exame.Ausculta);
                var palpacao = NormalizarOpcional(exame.Palpacao);
                var percussao = NormalizarOpcional(exame.Percussao);

                if (inspecao is null && ausculta is null && palpacao is null && percussao is null)
                {
                    continue;
                }

                entidade.ExamesSistemas.Add(new ExameSistema
                {
                    Id = Guid.NewGuid(),
                    AtendimentoClinicoId = atendimentoId,
                    Sistema = exame.Sistema,
                    Inspecao = inspecao,
                    Ausculta = ausculta,
                    Palpacao = palpacao,
                    Percussao = percussao
                });
            }
        }

        _dbContext.AtendimentosClinicos.Add(entidade);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var usuariosResult = await _identidadeModuleApi.ObterResumosUsuariosAsync(
            [animal.ProprietarioId, veterinarioId],
            cancellationToken);

        var usuarios = usuariosResult.IsSuccess
            ? usuariosResult.Value
            : new Dictionary<Guid, UsuarioResumoDto>();

        return Result.Success(MapearDetalheDto(entidade, animal, usuarios));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<AtendimentoClinicoResumoDto>>> ListarPorAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var autorizacao = await ValidarLeituraAnimalAsync(animalId, usuarioId, role, cancellationToken);
        if (autorizacao.IsFailure)
        {
            return Result.Failure<IReadOnlyList<AtendimentoClinicoResumoDto>>(autorizacao.Error);
        }

        var animal = autorizacao.Value;
        var atendimentos = await _dbContext.AtendimentosClinicos
            .AsNoTracking()
            .Where(a => a.AnimalId == animalId)
            .OrderByDescending(a => a.DataAtendimentoUtc)
            .ThenByDescending(a => a.DataCadastroUtc)
            .Select(a => new
            {
                a.Id,
                a.AnimalId,
                a.VeterinarioId,
                a.DataAtendimentoUtc,
                a.QueixaPrincipal,
                a.SuspeitaClinica,
                a.Prognostico,
                QuantidadeSistemasAvaliados = a.ExamesSistemas.Count
            })
            .ToListAsync(cancellationToken);

        var veterinarioIds = atendimentos
            .Select(a => a.VeterinarioId)
            .Distinct()
            .ToList();

        var usuariosResult = veterinarioIds.Count > 0
            ? await _identidadeModuleApi.ObterResumosUsuariosAsync(veterinarioIds, cancellationToken)
            : Result.Success<IReadOnlyDictionary<Guid, UsuarioResumoDto>>(new Dictionary<Guid, UsuarioResumoDto>());

        var usuarios = usuariosResult.IsSuccess
            ? usuariosResult.Value
            : new Dictionary<Guid, UsuarioResumoDto>();

        IReadOnlyList<AtendimentoClinicoResumoDto> dtos = atendimentos
            .Select(a =>
            {
                usuarios.TryGetValue(a.VeterinarioId, out var vet);
                return new AtendimentoClinicoResumoDto(
                    Id: a.Id,
                    AnimalId: a.AnimalId,
                    NomeAnimal: animal.Nome,
                    VeterinarioId: a.VeterinarioId,
                    NomeVeterinario: vet?.NomeCompleto ?? "Médico Veterinário",
                    CrmvVeterinario: vet?.Crmv,
                    UfCrmvVeterinario: vet?.UfCrmv,
                    DataAtendimentoUtc: a.DataAtendimentoUtc,
                    QueixaPrincipal: a.QueixaPrincipal,
                    SuspeitaClinica: a.SuspeitaClinica,
                    Prognostico: a.Prognostico,
                    QuantidadeSistemasAvaliados: a.QuantidadeSistemasAvaliados);
            })
            .ToList();

        return Result.Success(dtos);
    }

    /// <inheritdoc />
    public async Task<Result<AtendimentoClinicoDetalheDto>> ObterPorIdAsync(
        Guid id,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var entidade = await _dbContext.AtendimentosClinicos
            .AsNoTracking()
            .Include(a => a.ExamesSistemas)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        if (entidade is null)
        {
            return Result.Failure<AtendimentoClinicoDetalheDto>(Error.NotFound(
                "AtendimentoClinico.NaoEncontrado",
                "Ficha de atendimento clínico não encontrada."));
        }

        var autorizacao = await ValidarLeituraAnimalAsync(entidade.AnimalId, usuarioId, role, cancellationToken);
        if (autorizacao.IsFailure)
        {
            return Result.Failure<AtendimentoClinicoDetalheDto>(autorizacao.Error);
        }

        var animal = autorizacao.Value;
        var usuariosResult = await _identidadeModuleApi.ObterResumosUsuariosAsync(
            [animal.ProprietarioId, entidade.VeterinarioId],
            cancellationToken);

        var usuarios = usuariosResult.IsSuccess
            ? usuariosResult.Value
            : new Dictionary<Guid, UsuarioResumoDto>();

        return Result.Success(MapearDetalheDto(entidade, animal, usuarios));
    }

    /// <inheritdoc />
    public async Task<Result<DocumentoPdfResult>> GerarPdfAsync(
        Guid id,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var detalheResult = await ObterPorIdAsync(id, usuarioId, role, cancellationToken);
        if (detalheResult.IsFailure)
        {
            return Result.Failure<DocumentoPdfResult>(detalheResult.Error);
        }

        var detalhe = detalheResult.Value;

        byte[]? rubricaBytes = null;
        if (_fileStorageService is not null)
        {
            var keyResult = await _identidadeModuleApi.ObterAssinaturaStorageKeyAsync(detalhe.VeterinarioId, cancellationToken);
            if (keyResult.IsSuccess && !string.IsNullOrWhiteSpace(keyResult.Value))
            {
                var downloadResult = await _fileStorageService.DownloadAsync(keyResult.Value, cancellationToken);
                if (downloadResult.IsSuccess)
                {
                    rubricaBytes = downloadResult.Value.Conteudo;
                }
            }
        }

        VetApp.Shared.Contracts.Financeiro.ResumoFinanceiroVisitaDto? resumoFinanceiro = null;
        if (_financeiroModuleApi is not null)
        {
            var financeiroResult = await _financeiroModuleApi.ObterResumoFinanceiroVisitaAsync(detalhe.Id, cancellationToken);
            if (financeiroResult.IsSuccess && financeiroResult.Value is { IncluirNoPdf: true })
            {
                resumoFinanceiro = financeiroResult.Value;
            }
        }

        var bytes = _pdfGenerator.GerarPdf(detalhe, rubricaBytes, resumoFinanceiro);
        var nomeArquivo = PdfArquivoHelper.GerarNomeArquivo(detalhe.NomeAnimal, detalhe.DataAtendimentoUtc);

        return Result.Success(new DocumentoPdfResult(bytes, nomeArquivo));
    }

    private async Task<Result<AnimalResumoDto>> ValidarLeituraAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken)
    {
        var animalResult = await _animaisModuleApi.ObterResumoAnimalAsync(animalId, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<AnimalResumoDto>(animalResult.Error);
        }

        var animal = animalResult.Value;

        if (string.Equals(role, VetAppRoles.Proprietario, StringComparison.Ordinal))
        {
            return animal.ProprietarioId == usuarioId
                ? Result.Success(animal)
                : Result.Failure<AnimalResumoDto>(Error.Forbidden(
                    "AtendimentoClinico.AcessoNegado",
                    "Você não tem permissão para acessar o histórico clínico de um animal de outro proprietário."));
        }

        if (string.Equals(role, VetAppRoles.Veterinario, StringComparison.Ordinal))
        {
            var acessoResult = await _acessoModuleApi.VeterinarioPossuiAcessoAsync(
                usuarioId,
                animalId,
                cancellationToken);

            if (acessoResult.IsFailure)
            {
                return Result.Failure<AnimalResumoDto>(acessoResult.Error);
            }

            return acessoResult.Value
                ? Result.Success(animal)
                : Result.Failure<AnimalResumoDto>(Error.Forbidden(
                    "AtendimentoClinico.AcessoNegado",
                    "Você não possui autorização ativa do proprietário para consultar o histórico deste animal."));
        }

        return Result.Failure<AnimalResumoDto>(Error.Forbidden(
            "AtendimentoClinico.PerfilNaoAutorizado",
            "Perfil sem permissão para acessar fichas de atendimento clínico."));
    }

    private static AtendimentoClinicoDetalheDto MapearDetalheDto(
        Data.Entities.AtendimentoClinico entidade,
        AnimalResumoDto animal,
        IReadOnlyDictionary<Guid, UsuarioResumoDto> usuarios)
    {
        usuarios.TryGetValue(animal.ProprietarioId, out var proprietario);
        usuarios.TryGetValue(entidade.VeterinarioId, out var veterinario);

        IReadOnlyList<ExameSistemaDto> exames = entidade.ExamesSistemas
            .OrderBy(e => e.Sistema)
            .Select(e => new ExameSistemaDto(
                e.Id,
                e.Sistema,
                e.Inspecao,
                e.Ausculta,
                e.Palpacao,
                e.Percussao))
            .ToList();

        return new AtendimentoClinicoDetalheDto(
            Id: entidade.Id,
            AnimalId: entidade.AnimalId,
            NomeAnimal: animal.Nome,
            EspecieAnimal: animal.Especie,
            RacaAnimal: animal.Raca,
            NomeProprietario: proprietario?.NomeCompleto ?? "Proprietário",
            VeterinarioId: entidade.VeterinarioId,
            NomeVeterinario: veterinario?.NomeCompleto ?? "Médico Veterinário",
            CrmvVeterinario: veterinario?.Crmv,
            UfCrmvVeterinario: veterinario?.UfCrmv,
            DataAtendimentoUtc: entidade.DataAtendimentoUtc,
            DataCadastroUtc: entidade.DataCadastroUtc,
            QueixaPrincipal: entidade.QueixaPrincipal,
            HistoricoMedicoPregresso: entidade.HistoricoMedicoPregresso,
            FormaContencao: entidade.FormaContencao,
            Temperamento: entidade.Temperamento,
            NivelConsciencia: entidade.NivelConsciencia,
            Postura: entidade.Postura,
            EstadoNutricional: entidade.EstadoNutricional,
            FrequenciaCardiacaBpm: entidade.FrequenciaCardiacaBpm,
            ClassificacaoFC: entidade.ClassificacaoFC,
            FrequenciaRespiratoriaMpm: entidade.FrequenciaRespiratoriaMpm,
            ClassificacaoFR: entidade.ClassificacaoFR,
            TemperaturaCelsius: entidade.TemperaturaCelsius,
            ClassificacaoTemp: entidade.ClassificacaoTemp,
            Hidratacao: entidade.Hidratacao,
            Mucosa: entidade.Mucosa,
            GloboOcular: entidade.GloboOcular,
            Comportamento: entidade.Comportamento,
            TempoPreenchimentoCapilar: entidade.TempoPreenchimentoCapilar,
            Pulso: entidade.Pulso,
            ExamesSistemas: exames,
            SuspeitaClinica: entidade.SuspeitaClinica,
            ExamesComplementares: entidade.ExamesComplementares,
            Prognostico: entidade.Prognostico,
            PrescricaoTratamentos: entidade.PrescricaoTratamentos);
    }

    private static string? NormalizarOpcional(string? valor)
        => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}

using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Animais.Data;
using VetApp.Modules.Animais.Data.Entities;
using VetApp.Modules.Animais.Validation;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Modules.Animais.Services;

/// <summary>
/// Implementação do serviço de domínio e aplicação do módulo <c>Animais</c>.
/// </summary>
public sealed class AnimaisService : IAnimaisService
{
    private readonly AnimaisDbContext _dbContext;
    private readonly IAcessoModuleApi _acessoModuleApi;
    private readonly IIdentidadeModuleApi _identidadeModuleApi;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AnimaisService"/>.
    /// </summary>
    /// <param name="dbContext">Contexto EF Core isolado do módulo de Animais.</param>
    /// <param name="acessoModuleApi">Contrato público de permissões de acesso de veterinários.</param>
    /// <param name="identidadeModuleApi">Contrato público de consulta e pré-cadastro de proprietários.</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    public AnimaisService(
        AnimaisDbContext dbContext,
        IAcessoModuleApi acessoModuleApi,
        IIdentidadeModuleApi identidadeModuleApi,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _acessoModuleApi = acessoModuleApi;
        _identidadeModuleApi = identidadeModuleApi;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public async Task<Result<AnimalDto>> CriarAnimalAsync(
        Guid proprietarioId,
        CriarAnimalRequest request,
        CancellationToken cancellationToken = default)
    {
        var validacao = AnimaisValidacoes.ValidarDadosAnimal(
            request.Nome,
            request.Especie,
            request.Raca,
            request.IdadeMeses,
            request.TamanhoCm,
            request.PesoKg,
            request.Alimentacao,
            request.AmbienteVive);

        if (validacao.IsFailure)
        {
            return Result.Failure<AnimalDto>(validacao.Error);
        }

        var validacaoGen = AnimaisValidacoes.ValidarGenealogiaECria(
            request.PaiId,
            request.MaeId,
            request.NomePaiExterno,
            request.NomeMaeExterno,
            request.LinhagemGenetica,
            request.PesoNascimentoKg,
            request.DataNascimento,
            request.PesoDesmamaKg,
            request.DataDesmama);

        if (validacaoGen.IsFailure)
        {
            return Result.Failure<AnimalDto>(validacaoGen.Error);
        }

        var novoId = Guid.NewGuid();
        var validacaoAncestrais = await ValidarAncestraisSemCicloAsync(novoId, request.PaiId, request.MaeId, cancellationToken);
        if (validacaoAncestrais.IsFailure)
        {
            return Result.Failure<AnimalDto>(validacaoAncestrais.Error);
        }

        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var animal = new Animal
        {
            Id = novoId,
            ProprietarioId = proprietarioId,
            CadastradoPorVeterinarioId = null,
            Nome = request.Nome.Trim(),
            Especie = request.Especie,
            Raca = NormalizarOpcional(request.Raca),
            IdadeMeses = request.IdadeMeses,
            TamanhoCm = request.TamanhoCm,
            PesoKg = request.PesoKg,
            Alimentacao = NormalizarOpcional(request.Alimentacao),
            AmbienteVive = NormalizarOpcional(request.AmbienteVive),
            PaiId = request.PaiId,
            MaeId = request.MaeId,
            NomePaiExterno = NormalizarOpcional(request.NomePaiExterno),
            NomeMaeExterno = NormalizarOpcional(request.NomeMaeExterno),
            LinhagemGenetica = NormalizarOpcional(request.LinhagemGenetica),
            PesoNascimentoKg = request.PesoNascimentoKg,
            DataNascimento = request.DataNascimento,
            PesoDesmamaKg = request.PesoDesmamaKg,
            DataDesmama = request.DataDesmama,
            Ativo = true,
            DataCadastroUtc = agoraUtc,
            DataAtualizacaoUtc = agoraUtc
        };

        _dbContext.Animais.Add(animal);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(MapearDto(animal, proprietarioCadastroPendente: false));
    }

    /// <inheritdoc />
    public async Task<Result<AnimalDto>> CriarAnimalPeloVeterinarioAsync(
        Guid veterinarioId,
        CriarAnimalPeloVeterinarioRequest request,
        CancellationToken cancellationToken = default)
    {
        var validacao = AnimaisValidacoes.ValidarDadosAnimal(
            request.Nome,
            request.Especie,
            request.Raca,
            request.IdadeMeses,
            request.TamanhoCm,
            request.PesoKg,
            request.Alimentacao,
            request.AmbienteVive);

        if (validacao.IsFailure)
        {
            return Result.Failure<AnimalDto>(validacao.Error);
        }

        Result<ProprietarioPendenteDto> proprietarioResult;
        if (request.ProprietarioId.HasValue && request.ProprietarioId.Value != Guid.Empty)
        {
            proprietarioResult = await _identidadeModuleApi.ValidarProprietarioPendenteAsync(
                request.ProprietarioId.Value,
                cancellationToken);
        }
        else if (request.Proprietario is not null)
        {
            proprietarioResult = await _identidadeModuleApi.ObterOuCriarProprietarioPendenteAsync(
                veterinarioId,
                request.Proprietario,
                cancellationToken);
        }
        else
        {
            return Result.Failure<AnimalDto>(
                Error.Validation(
                    "Animais.ProprietarioObrigatorio",
                    "Informe um proprietário pré-cadastrado ou preencha os dados do proprietário."));
        }

        if (proprietarioResult.IsFailure)
        {
            return Result.Failure<AnimalDto>(proprietarioResult.Error);
        }

        var validacaoGen = AnimaisValidacoes.ValidarGenealogiaECria(
            request.PaiId,
            request.MaeId,
            request.NomePaiExterno,
            request.NomeMaeExterno,
            request.LinhagemGenetica,
            request.PesoNascimentoKg,
            request.DataNascimento,
            request.PesoDesmamaKg,
            request.DataDesmama);

        if (validacaoGen.IsFailure)
        {
            return Result.Failure<AnimalDto>(validacaoGen.Error);
        }

        var novoId = Guid.NewGuid();
        var validacaoAncestrais = await ValidarAncestraisSemCicloAsync(novoId, request.PaiId, request.MaeId, cancellationToken);
        if (validacaoAncestrais.IsFailure)
        {
            return Result.Failure<AnimalDto>(validacaoAncestrais.Error);
        }

        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var animal = new Animal
        {
            Id = novoId,
            ProprietarioId = proprietarioResult.Value.Id,
            CadastradoPorVeterinarioId = veterinarioId,
            Nome = request.Nome.Trim(),
            Especie = request.Especie,
            Raca = NormalizarOpcional(request.Raca),
            IdadeMeses = request.IdadeMeses,
            TamanhoCm = request.TamanhoCm,
            PesoKg = request.PesoKg,
            Alimentacao = NormalizarOpcional(request.Alimentacao),
            AmbienteVive = NormalizarOpcional(request.AmbienteVive),
            PaiId = request.PaiId,
            MaeId = request.MaeId,
            NomePaiExterno = NormalizarOpcional(request.NomePaiExterno),
            NomeMaeExterno = NormalizarOpcional(request.NomeMaeExterno),
            LinhagemGenetica = NormalizarOpcional(request.LinhagemGenetica),
            PesoNascimentoKg = request.PesoNascimentoKg,
            DataNascimento = request.DataNascimento,
            PesoDesmamaKg = request.PesoDesmamaKg,
            DataDesmama = request.DataDesmama,
            Ativo = true,
            DataCadastroUtc = agoraUtc,
            DataAtualizacaoUtc = agoraUtc
        };

        _dbContext.Animais.Add(animal);
        await _dbContext.SaveChangesAsync(cancellationToken);

        // Concede automaticamente acesso clínico ativo ao veterinário que cadastrou o animal.
        var acessoResult = await _acessoModuleApi.ConcederAcessoAutomaticoAsync(
            animal.Id,
            animal.ProprietarioId,
            veterinarioId,
            cancellationToken);

        if (acessoResult.IsFailure)
        {
            return Result.Failure<AnimalDto>(acessoResult.Error);
        }

        return Result.Success(MapearDto(animal, proprietarioCadastroPendente: proprietarioResult.Value.CadastroPendente));
    }

    /// <inheritdoc />
    public async Task<Result<AnimalDto>> AtualizarAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        AtualizarAnimalRequest request,
        string role = VetAppRoles.Proprietario,
        CancellationToken cancellationToken = default)
    {
        var validacao = AnimaisValidacoes.ValidarDadosAnimal(
            request.Nome,
            request.Especie,
            request.Raca,
            request.IdadeMeses,
            request.TamanhoCm,
            request.PesoKg,
            request.Alimentacao,
            request.AmbienteVive);

        if (validacao.IsFailure)
        {
            return Result.Failure<AnimalDto>(validacao.Error);
        }

        var animal = await _dbContext.Animais
            .FirstOrDefaultAsync(a => a.Id == animalId && a.Ativo, cancellationToken);

        if (animal is null)
        {
            return Result.Failure<AnimalDto>(
                Error.NotFound("Animais.NaoEncontrado", "Animal não encontrado."));
        }

        var permissaoResult = await ValidarPermissaoAlteracaoAsync(animal, usuarioId, role, "alterar", cancellationToken);
        if (permissaoResult.IsFailure)
        {
            return Result.Failure<AnimalDto>(permissaoResult.Error);
        }

        var validacaoGen = AnimaisValidacoes.ValidarGenealogiaECria(
            request.PaiId,
            request.MaeId,
            request.NomePaiExterno,
            request.NomeMaeExterno,
            request.LinhagemGenetica,
            request.PesoNascimentoKg,
            request.DataNascimento,
            request.PesoDesmamaKg,
            request.DataDesmama);

        if (validacaoGen.IsFailure)
        {
            return Result.Failure<AnimalDto>(validacaoGen.Error);
        }

        var validacaoAncestrais = await ValidarAncestraisSemCicloAsync(animal.Id, request.PaiId, request.MaeId, cancellationToken);
        if (validacaoAncestrais.IsFailure)
        {
            return Result.Failure<AnimalDto>(validacaoAncestrais.Error);
        }

        animal.Nome = request.Nome.Trim();
        animal.Especie = request.Especie;
        animal.Raca = NormalizarOpcional(request.Raca);
        animal.IdadeMeses = request.IdadeMeses;
        animal.TamanhoCm = request.TamanhoCm;
        animal.PesoKg = request.PesoKg;
        animal.Alimentacao = NormalizarOpcional(request.Alimentacao);
        animal.AmbienteVive = NormalizarOpcional(request.AmbienteVive);
        animal.PaiId = request.PaiId;
        animal.MaeId = request.MaeId;
        animal.NomePaiExterno = NormalizarOpcional(request.NomePaiExterno);
        animal.NomeMaeExterno = NormalizarOpcional(request.NomeMaeExterno);
        animal.LinhagemGenetica = NormalizarOpcional(request.LinhagemGenetica);
        animal.PesoNascimentoKg = request.PesoNascimentoKg;
        animal.DataNascimento = request.DataNascimento;
        animal.PesoDesmamaKg = request.PesoDesmamaKg;
        animal.DataDesmama = request.DataDesmama;
        animal.DataAtualizacaoUtc = _timeProvider.GetUtcNow().UtcDateTime;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(MapearDto(animal, permissaoResult.Value));
    }

    /// <inheritdoc />
    public async Task<Result> InativarAnimalAsync(
        Guid animalId,
        Guid usuarioId,
        string role = VetAppRoles.Proprietario,
        CancellationToken cancellationToken = default)
    {
        var animal = await _dbContext.Animais
            .FirstOrDefaultAsync(a => a.Id == animalId && a.Ativo, cancellationToken);

        if (animal is null)
        {
            return Result.Failure(
                Error.NotFound("Animais.NaoEncontrado", "Animal não encontrado."));
        }

        var permissaoResult = await ValidarPermissaoAlteracaoAsync(animal, usuarioId, role, "inativar", cancellationToken);
        if (permissaoResult.IsFailure)
        {
            return Result.Failure(permissaoResult.Error);
        }

        animal.Ativo = false;
        animal.DataAtualizacaoUtc = _timeProvider.GetUtcNow().UtcDateTime;

        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }

    /// <inheritdoc />
    public async Task<Result<AnimalDto>> ObterPorIdAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        CancellationToken cancellationToken = default)
    {
        var animal = await _dbContext.Animais
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == animalId && a.Ativo, cancellationToken);

        if (animal is null)
        {
            return Result.Failure<AnimalDto>(
                Error.NotFound("Animais.NaoEncontrado", "Animal não encontrado."));
        }

        if (string.Equals(role, VetAppRoles.Proprietario, StringComparison.Ordinal))
        {
            if (animal.ProprietarioId != usuarioId)
            {
                return Result.Failure<AnimalDto>(
                    Error.Forbidden("Animais.AcessoNegado", "Você não tem permissão para visualizar este animal."));
            }

            return Result.Success(MapearDto(animal, proprietarioCadastroPendente: false));
        }

        if (string.Equals(role, VetAppRoles.Veterinario, StringComparison.Ordinal))
        {
            var acessoResult = await _acessoModuleApi.VeterinarioPossuiAcessoAsync(usuarioId, animalId, cancellationToken);
            if (acessoResult.IsFailure)
            {
                return Result.Failure<AnimalDto>(acessoResult.Error);
            }

            if (!acessoResult.Value)
            {
                return Result.Failure<AnimalDto>(
                    Error.Forbidden("Animais.AcessoNegado", "Você não possui autorização ativa para visualizar este animal."));
            }

            var propResult = await _identidadeModuleApi.ObterResumoUsuarioAsync(animal.ProprietarioId, cancellationToken);
            var proprietarioPendente = propResult.IsSuccess && propResult.Value.CadastroPendente;

            return Result.Success(MapearDto(animal, proprietarioPendente));
        }

        return Result.Failure<AnimalDto>(
            Error.Forbidden("Animais.AcessoNegado", "Perfil sem permissão para acessar dados do animal."));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<AnimalDto>>> ListarPorProprietarioAsync(
        Guid proprietarioId,
        EspecieAnimal? especie = null,
        string? busca = null,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Animais
            .AsNoTracking()
            .Where(a => a.ProprietarioId == proprietarioId && a.Ativo);

        if (especie.HasValue)
        {
            query = query.Where(a => a.Especie == especie.Value);
        }

        var animais = await query
            .OrderBy(a => a.Nome)
            .ToListAsync(cancellationToken);

        // Filtragem case-insensitive em memória sobre a lista do proprietário (por nome ou identificador físico ativo).
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = busca.Trim();
            var termoNormalizado = AnimaisValidacoes.NormalizarCodigoIdentificador(termo);
            var idsPorIdentificador = await _dbContext.IdentificadoresAnimais
                .AsNoTracking()
                .Where(i => i.ProprietarioId == proprietarioId && i.Ativo && i.CodigoNormalizado.Contains(termoNormalizado))
                .Select(i => i.AnimalId)
                .Distinct()
                .ToListAsync(cancellationToken);

            var conjuntoIds = idsPorIdentificador.ToHashSet();
            animais = animais
                .Where(a => a.Nome.Contains(termo, StringComparison.OrdinalIgnoreCase) || conjuntoIds.Contains(a.Id))
                .ToList();
        }

        IReadOnlyList<AnimalDto> dtos = animais
            .Select(a => MapearDto(a, proprietarioCadastroPendente: false))
            .ToList();
        return Result.Success(dtos);
    }

    /// <inheritdoc />
    public async Task<Result<PedigreeAnimalDto>> ObterPedigreeAsync(
        Guid animalId,
        Guid usuarioId,
        string role,
        int profundidade = 3,
        CancellationToken cancellationToken = default)
    {
        var animalResult = await ObterPorIdAsync(animalId, usuarioId, role, cancellationToken);
        if (animalResult.IsFailure)
        {
            return Result.Failure<PedigreeAnimalDto>(animalResult.Error);
        }

        var profundidadeEfetiva = Math.Clamp(profundidade, 1, 5);

        // Carrega os animais da propriedade em memória para montagem recursiva sem N+1 queries.
        var animaisPropriedade = await _dbContext.Animais
            .AsNoTracking()
            .Where(a => a.ProprietarioId == animalResult.Value.ProprietarioId && a.Ativo)
            .ToListAsync(cancellationToken);

        var animaisPorId = animaisPropriedade.ToDictionary(a => a.Id);
        if (!animaisPorId.TryGetValue(animalId, out var animalRaiz))
        {
            return Result.Failure<PedigreeAnimalDto>(Error.NotFound("Animais.NaoEncontrado", "Animal não encontrado."));
        }

        var idsPropriedade = animaisPorId.Keys.ToArray();
        var brincosPorAnimal = await _dbContext.IdentificadoresAnimais
            .AsNoTracking()
            .Where(i => idsPropriedade.Contains(i.AnimalId) && i.Ativo)
            .OrderBy(i => i.Tipo)
            .ThenBy(i => i.DataVinculoUtc)
            .GroupBy(i => i.AnimalId)
            .Select(g => new { AnimalId = g.Key, Codigo = g.First().Codigo })
            .ToDictionaryAsync(x => x.AnimalId, x => x.Codigo, cancellationToken);

        var raiz = MontarNoPedigree(animalRaiz, 0, profundidadeEfetiva, animaisPorId, brincosPorAnimal, []);

        IReadOnlyList<ProleResumoDto> prole = animaisPropriedade
            .Where(a => a.PaiId == animalId || a.MaeId == animalId)
            .OrderByDescending(a => a.DataNascimento)
            .ThenBy(a => a.Nome, StringComparer.OrdinalIgnoreCase)
            .Select(f =>
            {
                decimal? ganho = f.PesoNascimentoKg.HasValue && f.PesoDesmamaKg.HasValue
                    ? Math.Round(f.PesoDesmamaKg.Value - f.PesoNascimentoKg.Value, 2)
                    : null;

                decimal? gmd = null;
                if (ganho.HasValue && f.DataNascimento.HasValue && f.DataDesmama.HasValue)
                {
                    var dias = f.DataDesmama.Value.DayNumber - f.DataNascimento.Value.DayNumber;
                    if (dias > 0)
                    {
                        gmd = Math.Round(ganho.Value / dias, 3);
                    }
                }

                return new ProleResumoDto(
                    f.Id,
                    f.Nome,
                    f.Especie,
                    f.Raca,
                    f.DataNascimento,
                    f.PesoNascimentoKg,
                    f.DataDesmama,
                    f.PesoDesmamaKg,
                    ganho,
                    gmd);
            })
            .ToList();

        return Result.Success(new PedigreeAnimalDto(
            animalId,
            profundidadeEfetiva,
            raiz,
            prole));
    }

    private async Task<Result> ValidarAncestraisSemCicloAsync(
        Guid animalId,
        Guid? paiId,
        Guid? maeId,
        CancellationToken cancellationToken)
    {
        if (paiId.HasValue && paiId.Value == animalId)
        {
            return Result.Failure(Error.Validation("Animais.CicloGenealogico", "Um animal não pode ser pai de si mesmo."));
        }

        if (maeId.HasValue && maeId.Value == animalId)
        {
            return Result.Failure(Error.Validation("Animais.CicloGenealogico", "Um animal não pode ser mãe de si mesmo."));
        }

        if (!paiId.HasValue && !maeId.HasValue)
        {
            return Result.Success();
        }

        if (paiId.HasValue)
        {
            var paiExiste = await _dbContext.Animais.AsNoTracking().AnyAsync(a => a.Id == paiId.Value && a.Ativo, cancellationToken);
            if (!paiExiste)
            {
                return Result.Failure(Error.NotFound("Animais.PaiNaoEncontrado", "O animal informado como pai não foi encontrado."));
            }
        }

        if (maeId.HasValue)
        {
            var maeExiste = await _dbContext.Animais.AsNoTracking().AnyAsync(a => a.Id == maeId.Value && a.Ativo, cancellationToken);
            if (!maeExiste)
            {
                return Result.Failure(Error.NotFound("Animais.MaeNaoEncontrada", "O animal informado como mãe não foi encontrado."));
            }
        }

        // Busca em largura nos ancestrais de PaiId e MaeId para impedir qualquer ciclo indireto (ex.: avô -> neto).
        var fila = new Queue<Guid>();
        var visitados = new HashSet<Guid>();
        if (paiId.HasValue) fila.Enqueue(paiId.Value);
        if (maeId.HasValue) fila.Enqueue(maeId.Value);

        var passos = 0;
        const int maxPassos = 128;

        while (fila.Count > 0 && passos < maxPassos)
        {
            var loteIds = new List<Guid>();
            while (fila.Count > 0 && loteIds.Count < 16)
            {
                var atual = fila.Dequeue();
                if (visitados.Add(atual))
                {
                    loteIds.Add(atual);
                }
            }

            if (loteIds.Count == 0)
            {
                break;
            }

            passos++;
            var pais = await _dbContext.Animais
                .AsNoTracking()
                .Where(a => loteIds.Contains(a.Id) && a.Ativo)
                .Select(a => new { a.PaiId, a.MaeId })
                .ToListAsync(cancellationToken);

            foreach (var p in pais)
            {
                if (p.PaiId == animalId || p.MaeId == animalId)
                {
                    return Result.Failure(Error.Validation(
                        "Animais.CicloGenealogico",
                        "A relação genealógica informada forma um ciclo inválido na árvore de ancestrais."));
                }

                if (p.PaiId.HasValue && !visitados.Contains(p.PaiId.Value))
                {
                    fila.Enqueue(p.PaiId.Value);
                }

                if (p.MaeId.HasValue && !visitados.Contains(p.MaeId.Value))
                {
                    fila.Enqueue(p.MaeId.Value);
                }
            }
        }

        return Result.Success();
    }

    private static NoPedigreeDto MontarNoPedigree(
        Animal animal,
        int geracaoAtual,
        int profundidadeMaxima,
        IReadOnlyDictionary<Guid, Animal> animaisPorId,
        IReadOnlyDictionary<Guid, string> brincosPorAnimal,
        HashSet<Guid> caminhoAtual)
    {
        NoPedigreeDto? noPai = null;
        NoPedigreeDto? noMae = null;

        if (geracaoAtual < profundidadeMaxima && caminhoAtual.Add(animal.Id))
        {
            if (animal.PaiId.HasValue && animaisPorId.TryGetValue(animal.PaiId.Value, out var paiEntidade))
            {
                noPai = MontarNoPedigree(paiEntidade, geracaoAtual + 1, profundidadeMaxima, animaisPorId, brincosPorAnimal, [.. caminhoAtual]);
            }
            else if (!string.IsNullOrWhiteSpace(animal.NomePaiExterno))
            {
                noPai = new NoPedigreeDto(null, animal.NomePaiExterno, null, null, null, null, geracaoAtual + 1, null, null);
            }

            if (animal.MaeId.HasValue && animaisPorId.TryGetValue(animal.MaeId.Value, out var maeEntidade))
            {
                noMae = MontarNoPedigree(maeEntidade, geracaoAtual + 1, profundidadeMaxima, animaisPorId, brincosPorAnimal, [.. caminhoAtual]);
            }
            else if (!string.IsNullOrWhiteSpace(animal.NomeMaeExterno))
            {
                noMae = new NoPedigreeDto(null, animal.NomeMaeExterno, null, null, null, null, geracaoAtual + 1, null, null);
            }
        }

        return new NoPedigreeDto(
            AnimalId: animal.Id,
            Nome: animal.Nome,
            Especie: animal.Especie,
            Raca: animal.Raca,
            LinhagemGenetica: animal.LinhagemGenetica,
            BrincoPrincipal: brincosPorAnimal.GetValueOrDefault(animal.Id),
            Geracao: geracaoAtual,
            Pai: noPai,
            Mae: noMae);
    }

    private async Task<Result<bool>> ValidarPermissaoAlteracaoAsync(
        Animal animal,
        Guid usuarioId,
        string role,
        string acao,
        CancellationToken cancellationToken)
    {
        if (string.Equals(role, VetAppRoles.Proprietario, StringComparison.Ordinal))
        {
            if (animal.ProprietarioId != usuarioId)
            {
                return Result.Failure<bool>(
                    Error.Forbidden("Animais.AcessoNegado", $"Você não tem permissão para {acao} este animal."));
            }

            return Result.Success(false);
        }

        if (string.Equals(role, VetAppRoles.Veterinario, StringComparison.Ordinal))
        {
            if (animal.CadastradoPorVeterinarioId != usuarioId)
            {
                return Result.Failure<bool>(
                    Error.Forbidden("Animais.AcessoNegado", $"Apenas o proprietário ou o veterinário que cadastrou o animal pode {acao} este registro."));
            }

            // Regra de negócio: o veterinário só pode editar/inativar enquanto o proprietário ainda não tiver ativado sua conta.
            var proprietarioResult = await _identidadeModuleApi.ObterResumoUsuarioAsync(animal.ProprietarioId, cancellationToken);
            if (proprietarioResult.IsFailure)
            {
                return Result.Failure<bool>(proprietarioResult.Error);
            }

            if (!proprietarioResult.Value.CadastroPendente)
            {
                return Result.Failure<bool>(
                    Error.Forbidden(
                        "Animais.ProprietarioJaAtivo",
                        $"O proprietário já ativou a conta no VetApp; apenas o proprietário pode {acao} este animal."));
            }

            return Result.Success(true);
        }

        return Result.Failure<bool>(
            Error.Forbidden("Animais.AcessoNegado", $"Perfil sem permissão para {acao} este animal."));
    }

    private static string? NormalizarOpcional(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    private static AnimalDto MapearDto(Animal animal, bool proprietarioCadastroPendente) =>
        new(
            Id: animal.Id,
            ProprietarioId: animal.ProprietarioId,
            Nome: animal.Nome,
            Especie: animal.Especie,
            Raca: animal.Raca,
            IdadeMeses: animal.IdadeMeses,
            TamanhoCm: animal.TamanhoCm,
            PesoKg: animal.PesoKg,
            Alimentacao: animal.Alimentacao,
            AmbienteVive: animal.AmbienteVive,
            Ativo: animal.Ativo,
            DataCadastroUtc: animal.DataCadastroUtc,
            DataAtualizacaoUtc: animal.DataAtualizacaoUtc,
            CadastradoPorVeterinarioId: animal.CadastradoPorVeterinarioId,
            ProprietarioCadastroPendente: proprietarioCadastroPendente,
            PaiId: animal.PaiId,
            MaeId: animal.MaeId,
            NomePaiExterno: animal.NomePaiExterno,
            NomeMaeExterno: animal.NomeMaeExterno,
            LinhagemGenetica: animal.LinhagemGenetica,
            PesoNascimentoKg: animal.PesoNascimentoKg,
            DataNascimento: animal.DataNascimento,
            PesoDesmamaKg: animal.PesoDesmamaKg,
            DataDesmama: animal.DataDesmama);
}

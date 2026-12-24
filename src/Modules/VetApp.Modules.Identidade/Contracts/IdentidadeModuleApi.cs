using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Identidade.Data;
using VetApp.Modules.Identidade.Data.Entities;
using VetApp.Modules.Identidade.Validation;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Results;

namespace VetApp.Modules.Identidade.Contracts;

/// <summary>
/// Implementação do contrato público <see cref="IIdentidadeModuleApi"/> consumido por outros módulos via DI.
/// </summary>
public sealed class IdentidadeModuleApi : IIdentidadeModuleApi
{
    private static readonly EmailAddressAttribute EmailValidator = new();

    private readonly VetAppIdentityDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole<Guid>> _roleManager;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="IdentidadeModuleApi"/>.
    /// </summary>
    /// <param name="dbContext">Contexto isolado do módulo de Identidade.</param>
    /// <param name="userManager">Gerenciador de usuários do ASP.NET Core Identity.</param>
    /// <param name="roleManager">Gerenciador de roles do ASP.NET Core Identity.</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC.</param>
    public IdentidadeModuleApi(
        VetAppIdentityDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole<Guid>> roleManager,
        TimeProvider? timeProvider = null)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _roleManager = roleManager;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public async Task<Result<UsuarioResumoDto>> ObterResumoUsuarioAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users
            .AsNoTracking()
            .Include(u => u.VeterinarioPerfil)
            .Include(u => u.ProprietarioPerfil)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
        {
            return Result.Failure<UsuarioResumoDto>(
                Error.NotFound("Identidade.UsuarioNaoEncontrado", "Usuário não encontrado."));
        }

        var role = VetAppRoles.FromTipoPerfil(user.TipoPerfil);

        return Result.Success(new UsuarioResumoDto(
            Id: user.Id,
            NomeCompleto: user.NomeCompleto,
            Email: user.Email ?? string.Empty,
            TipoPerfil: user.TipoPerfil,
            Role: role,
            Crmv: user.VeterinarioPerfil?.Crmv,
            UfCrmv: user.VeterinarioPerfil?.UfCrmv,
            CadastroPendente: user.CadastroPendente,
            NomePropriedade: user.ProprietarioPerfil?.NomePropriedade,
            Cidade: user.ProprietarioPerfil?.Cidade,
            Estado: user.ProprietarioPerfil?.Estado));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyDictionary<Guid, UsuarioResumoDto>>> ObterResumosUsuariosAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0)
        {
            return Result.Success<IReadOnlyDictionary<Guid, UsuarioResumoDto>>(
                new Dictionary<Guid, UsuarioResumoDto>());
        }

        var idsDistintos = userIds.Distinct().ToArray();

        var usuarios = await _dbContext.Users
            .AsNoTracking()
            .Include(u => u.VeterinarioPerfil)
            .Include(u => u.ProprietarioPerfil)
            .Where(u => idsDistintos.Contains(u.Id))
            .ToListAsync(cancellationToken);

        var dicionario = usuarios.ToDictionary(
            u => u.Id,
            u => new UsuarioResumoDto(
                Id: u.Id,
                NomeCompleto: u.NomeCompleto,
                Email: u.Email ?? string.Empty,
                TipoPerfil: u.TipoPerfil,
                Role: VetAppRoles.FromTipoPerfil(u.TipoPerfil),
                Crmv: u.VeterinarioPerfil?.Crmv,
                UfCrmv: u.VeterinarioPerfil?.UfCrmv,
                CadastroPendente: u.CadastroPendente,
                NomePropriedade: u.ProprietarioPerfil?.NomePropriedade,
                Cidade: u.ProprietarioPerfil?.Cidade,
                Estado: u.ProprietarioPerfil?.Estado));

        return Result.Success<IReadOnlyDictionary<Guid, UsuarioResumoDto>>(dicionario);
    }

    /// <inheritdoc />
    public async Task<Result<ProprietarioPendenteDto>> ObterOuCriarProprietarioPendenteAsync(
        Guid veterinarioId,
        ProprietarioPendenteRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.NomeCompleto))
        {
            return Result.Failure<ProprietarioPendenteDto>(
                Error.Validation("Identidade.NomeObrigatorio", "O nome completo do proprietário é obrigatório."));
        }

        var nomeTrim = request.NomeCompleto.Trim();
        if (nomeTrim.Length > 150)
        {
            return Result.Failure<ProprietarioPendenteDto>(
                Error.Validation("Identidade.NomeMuitoLongo", "O nome completo do proprietário deve ter no máximo 150 caracteres."));
        }

        if (!IdentidadeValidacoes.TryNormalizarTelefone(request.Telefone, out var telefoneNormalizado))
        {
            return Result.Failure<ProprietarioPendenteDto>(
                Error.Validation("Identidade.TelefoneInvalido", "Informe um telefone válido com DDD (10 a 15 dígitos)."));
        }

        var telefoneTrim = request.Telefone.Trim();
        if (telefoneTrim.Length > 20)
        {
            return Result.Failure<ProprietarioPendenteDto>(
                Error.Validation("Identidade.TelefoneMuitoLongo", "O telefone deve ter no máximo 20 caracteres."));
        }

        string? emailTrim = null;
        string? emailNormalizadoUpper = null;
        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            emailTrim = request.Email.Trim();
            if (emailTrim.Length > 256 || !EmailValidator.IsValid(emailTrim))
            {
                return Result.Failure<ProprietarioPendenteDto>(
                    Error.Validation("Identidade.EmailInvalido", "Informe um endereço de e-mail válido para o proprietário."));
            }

            emailNormalizadoUpper = _userManager.NormalizeEmail(emailTrim);
        }

        string? estadoNormalizado = null;
        if (!string.IsNullOrWhiteSpace(request.Estado))
        {
            if (!IdentidadeValidacoes.TryNormalizarUf(request.Estado, out var uf))
            {
                return Result.Failure<ProprietarioPendenteDto>(
                    Error.Validation("Identidade.EstadoInvalido", "A sigla do estado (UF) informada não é válida."));
            }

            estadoNormalizado = uf;
        }

        // 1. Verifica conflito com contas já ativas (por e-mail ou telefone normalizado).
        if (!string.IsNullOrWhiteSpace(emailNormalizadoUpper))
        {
            var ativoPorEmail = await _dbContext.Users
                .AsNoTracking()
                .AnyAsync(u => !u.CadastroPendente && u.NormalizedEmail == emailNormalizadoUpper, cancellationToken);

            if (ativoPorEmail)
            {
                return Result.Failure<ProprietarioPendenteDto>(
                    Error.Conflict(
                        "Identidade.ProprietarioJaCadastrado",
                        "Este proprietário já possui conta ativa no VetApp. Solicite a ele que cadastre o animal e compartilhe o código de acesso."));
            }
        }

        var ativoPorTelefone = await _dbContext.Users
            .AsNoTracking()
            .AnyAsync(
                u => !u.CadastroPendente
                     && u.TipoPerfil == TipoPerfilUsuario.Proprietario
                     && u.TelefoneNormalizado == telefoneNormalizado,
                cancellationToken);

        if (ativoPorTelefone)
        {
            return Result.Failure<ProprietarioPendenteDto>(
                Error.Conflict(
                    "Identidade.ProprietarioJaCadastrado",
                    "Este proprietário já possui conta ativa no VetApp com este telefone. Solicite a ele que cadastre o animal e compartilhe o código de acesso."));
        }

        // 2. Reutiliza pré-cadastro pendente existente (por e-mail ou telefone normalizado), evitando duplicação.
        ApplicationUser? pendenteExistente = null;
        if (!string.IsNullOrWhiteSpace(emailNormalizadoUpper))
        {
            pendenteExistente = await _dbContext.Users
                .Include(u => u.ProprietarioPerfil)
                .FirstOrDefaultAsync(
                    u => u.CadastroPendente
                         && u.TipoPerfil == TipoPerfilUsuario.Proprietario
                         && u.NormalizedEmail == emailNormalizadoUpper,
                    cancellationToken);
        }

        pendenteExistente ??= await _dbContext.Users
            .Include(u => u.ProprietarioPerfil)
            .FirstOrDefaultAsync(
                u => u.CadastroPendente
                     && u.TipoPerfil == TipoPerfilUsuario.Proprietario
                     && u.TelefoneNormalizado == telefoneNormalizado,
                cancellationToken);

        if (pendenteExistente is not null)
        {
            // Se o pré-cadastro anterior não tinha e-mail e agora foi informado, complementa sem conflitar.
            if (string.IsNullOrWhiteSpace(pendenteExistente.Email) && !string.IsNullOrWhiteSpace(emailTrim))
            {
                pendenteExistente.Email = emailTrim;
                pendenteExistente.NormalizedEmail = emailNormalizadoUpper;
                await _userManager.UpdateAsync(pendenteExistente);
            }

            return Result.Success(MapearProprietarioPendente(pendenteExistente));
        }

        // 3. Cria novo proprietário pré-cadastrado (sem senha, inativo para login até ativação).
        if (!await _roleManager.RoleExistsAsync(VetAppRoles.Proprietario))
        {
            await _roleManager.CreateAsync(new IdentityRole<Guid>(VetAppRoles.Proprietario));
        }

        var novoId = Guid.NewGuid();
        var userNameInterno = emailTrim ?? $"pendente.{telefoneNormalizado}.{novoId:N}@pendente.vetapp.local";

        var novoUsuario = new ApplicationUser
        {
            Id = novoId,
            UserName = userNameInterno,
            Email = emailTrim,
            NomeCompleto = nomeTrim,
            Telefone = telefoneTrim,
            TelefoneNormalizado = telefoneNormalizado,
            TipoPerfil = TipoPerfilUsuario.Proprietario,
            DataCriacaoUtc = DateTimeOffset.UtcNow,
            Ativo = false,
            CadastroPendente = true,
            CadastradoPorVeterinarioId = veterinarioId
        };

        var createResult = await _userManager.CreateAsync(novoUsuario);
        if (!createResult.Succeeded)
        {
            var mensagem = string.Join(" ", createResult.Errors.Select(e => e.Description));
            return Result.Failure<ProprietarioPendenteDto>(
                Error.Validation("Identidade.ErroPreCadastro", string.IsNullOrWhiteSpace(mensagem) ? "Não foi possível pré-cadastrar o proprietário." : mensagem));
        }

        var roleResult = await _userManager.AddToRoleAsync(novoUsuario, VetAppRoles.Proprietario);
        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(novoUsuario);
            return Result.Failure<ProprietarioPendenteDto>(
                Error.Failure("Identidade.ErroRolePreCadastro", "Não foi possível atribuir o perfil de proprietário ao pré-cadastro."));
        }

        var perfil = new ProprietarioPerfil
        {
            UserId = novoUsuario.Id,
            NomePropriedade = NormalizarOpcional(request.NomePropriedade, 150),
            EnderecoPropriedade = NormalizarOpcional(request.EnderecoPropriedade, 300),
            Cidade = NormalizarOpcional(request.Cidade, 100),
            Estado = estadoNormalizado
        };

        _dbContext.ProprietariosPerfis.Add(perfil);
        await _dbContext.SaveChangesAsync(cancellationToken);

        novoUsuario.ProprietarioPerfil = perfil;
        return Result.Success(MapearProprietarioPendente(novoUsuario));
    }

    /// <inheritdoc />
    public async Task<Result<ProprietarioPendenteDto>> ValidarProprietarioPendenteAsync(
        Guid proprietarioId,
        CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users
            .AsNoTracking()
            .Include(u => u.ProprietarioPerfil)
            .FirstOrDefaultAsync(
                u => u.Id == proprietarioId && u.TipoPerfil == TipoPerfilUsuario.Proprietario,
                cancellationToken);

        if (user is null)
        {
            return Result.Failure<ProprietarioPendenteDto>(
                Error.NotFound("Identidade.ProprietarioNaoEncontrado", "Proprietário não encontrado."));
        }

        if (!user.CadastroPendente)
        {
            return Result.Failure<ProprietarioPendenteDto>(
                Error.Conflict(
                    "Identidade.ProprietarioJaCadastrado",
                    "Este proprietário já ativou sua conta no VetApp. Solicite a ele que cadastre o animal e compartilhe o código de acesso."));
        }

        return Result.Success(MapearProprietarioPendente(user));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ProprietarioPendenteDto>>> ListarProprietariosPendentesPorVeterinarioAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default)
    {
        var usuarios = await _dbContext.Users
            .AsNoTracking()
            .Include(u => u.ProprietarioPerfil)
            .Where(u => u.CadastroPendente
                        && u.TipoPerfil == TipoPerfilUsuario.Proprietario
                        && u.CadastradoPorVeterinarioId == veterinarioId)
            .OrderBy(u => u.NomeCompleto)
            .ToListAsync(cancellationToken);

        IReadOnlyList<ProprietarioPendenteDto> lista = usuarios
            .Select(MapearProprietarioPendente)
            .ToList();

        return Result.Success(lista);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<VeterinarioBuscaDto>>> BuscarVeterinariosAsync(
        string termo,
        int limite = 10,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(termo) || termo.Trim().Length < 3)
        {
            return Result.Failure<IReadOnlyList<VeterinarioBuscaDto>>(
                Error.Validation("Identidade.TermoBuscaInvalido", "Informe ao menos 3 caracteres (e-mail ou CRMV/UF) para buscar um veterinário."));
        }

        var limiteSeguro = Math.Clamp(limite, 1, 25);
        var termoTrim = termo.Trim();
        var termoUpper = termoTrim.ToUpperInvariant();

        // Suporta buscas no formato "12345/SP" ou "12345-SP" além de e-mail ou número do CRMV isolado.
        string? crmvParte = null;
        string? ufParte = null;
        var separadores = new[] { '/', '-' };
        var partes = termoUpper.Split(separadores, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (partes.Length == 2 && partes[1].Length == 2)
        {
            crmvParte = partes[0];
            ufParte = partes[1];
        }

        var query = _dbContext.Users
            .AsNoTracking()
            .Include(u => u.VeterinarioPerfil)
            .Where(u => u.Ativo
                        && !u.CadastroPendente
                        && u.TipoPerfil == TipoPerfilUsuario.Veterinario
                        && u.VeterinarioPerfil != null);

        if (crmvParte is not null && ufParte is not null)
        {
            query = query.Where(u =>
                (u.NormalizedEmail != null && u.NormalizedEmail.Contains(termoUpper))
                || (u.VeterinarioPerfil!.Crmv.ToUpper().Contains(crmvParte)
                    && u.VeterinarioPerfil.UfCrmv.ToUpper() == ufParte));
        }
        else
        {
            query = query.Where(u =>
                (u.NormalizedEmail != null && u.NormalizedEmail.Contains(termoUpper))
                || u.VeterinarioPerfil!.Crmv.ToUpper().Contains(termoUpper));
        }

        IReadOnlyList<VeterinarioBuscaDto> resultados = await query
            .OrderBy(u => u.NomeCompleto)
            .Take(limiteSeguro)
            .Select(u => new VeterinarioBuscaDto(
                u.Id,
                u.NomeCompleto,
                u.Email ?? string.Empty,
                u.VeterinarioPerfil!.Crmv,
                u.VeterinarioPerfil.UfCrmv))
            .ToListAsync(cancellationToken);

        return Result.Success(resultados);
    }

    /// <inheritdoc />
    public async Task<Result<UsuarioResumoDto>> ObterProprietarioPorEmailOuTelefoneAsync(
        string identificador,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(identificador))
        {
            return Result.Failure<UsuarioResumoDto>(
                Error.Validation("Identidade.IdentificadorObrigatorio", "Informe o e-mail ou telefone do proprietário."));
        }

        var trimmed = identificador.Trim();
        ApplicationUser? user = null;

        if (trimmed.Contains('@', StringComparison.Ordinal))
        {
            var normalizedEmail = _userManager.NormalizeEmail(trimmed);
            user = await _dbContext.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    u => u.Ativo
                         && !u.CadastroPendente
                         && u.TipoPerfil == TipoPerfilUsuario.Proprietario
                         && u.NormalizedEmail == normalizedEmail,
                    cancellationToken);
        }
        else if (IdentidadeValidacoes.TryNormalizarTelefone(trimmed, out var telefoneNormalizado))
        {
            user = await _dbContext.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    u => u.Ativo
                         && !u.CadastroPendente
                         && u.TipoPerfil == TipoPerfilUsuario.Proprietario
                         && u.TelefoneNormalizado == telefoneNormalizado,
                    cancellationToken);
        }
        else
        {
            return Result.Failure<UsuarioResumoDto>(
                Error.Validation("Identidade.IdentificadorInvalido", "Informe um e-mail válido ou telefone com DDD do proprietário."));
        }

        if (user is null)
        {
            return Result.Failure<UsuarioResumoDto>(
                Error.NotFound("Identidade.ProprietarioNaoEncontrado", "Nenhum proprietário ativo foi encontrado com o e-mail ou telefone informado."));
        }

        return Result.Success(new UsuarioResumoDto(
            Id: user.Id,
            NomeCompleto: user.NomeCompleto,
            Email: user.Email ?? string.Empty,
            TipoPerfil: user.TipoPerfil,
            Role: VetAppRoles.FromTipoPerfil(user.TipoPerfil),
            Crmv: null,
            UfCrmv: null,
            CadastroPendente: user.CadastroPendente));
    }

    /// <inheritdoc />
    public async Task<Result<string?>> ObterAssinaturaStorageKeyAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default)
    {
        var perfil = await _dbContext.VeterinariosPerfis
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.UserId == veterinarioId, cancellationToken);

        if (perfil is null)
        {
            return Result.Success<string?>(null);
        }

        return Result.Success<string?>(perfil.AssinaturaStorageKey);
    }

    /// <inheritdoc />
    public async Task<Result<DadosPixVeterinarioDto?>> ObterDadosPixVeterinarioAsync(
        Guid veterinarioId,
        CancellationToken cancellationToken = default)
    {
        var perfil = await _dbContext.VeterinariosPerfis
            .AsNoTracking()
            .Include(v => v.Usuario)
            .FirstOrDefaultAsync(v => v.UserId == veterinarioId, cancellationToken);

        if (perfil is null || string.IsNullOrWhiteSpace(perfil.ChavePix))
        {
            return Result.Success<DadosPixVeterinarioDto?>(null);
        }

        return Result.Success<DadosPixVeterinarioDto?>(new DadosPixVeterinarioDto(
            ChavePix: perfil.ChavePix,
            NomeBeneficiarioPix: string.IsNullOrWhiteSpace(perfil.NomeBeneficiarioPix)
                ? perfil.Usuario.NomeCompleto
                : perfil.NomeBeneficiarioPix,
            CidadePix: perfil.CidadePix));
    }

    /// <inheritdoc />
    public async Task<Result<StatusPlano>> ObterStatusPlanoEfetivoAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
        {
            return Result.Failure<StatusPlano>(
                Error.NotFound("Identidade.UsuarioNaoEncontrado", "Usuário não encontrado."));
        }

        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var statusEfetivo = user.ObterStatusPlanoEfetivo(agoraUtc);

        // Persiste a transição Trial -> Expirado uma única vez no banco para manter relatórios e auditoria consistentes.
        if (user.StatusPlano == StatusPlano.Trial && statusEfetivo == StatusPlano.Expirado)
        {
            var rastreado = await _dbContext.Users
                .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

            if (rastreado is not null && rastreado.StatusPlano == StatusPlano.Trial)
            {
                rastreado.StatusPlano = StatusPlano.Expirado;
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
        }

        return Result.Success(statusEfetivo);
    }

    private static ProprietarioPendenteDto MapearProprietarioPendente(ApplicationUser user) =>
        new(
            Id: user.Id,
            NomeCompleto: user.NomeCompleto,
            Telefone: user.Telefone,
            Email: user.Email,
            NomePropriedade: user.ProprietarioPerfil?.NomePropriedade,
            Cidade: user.ProprietarioPerfil?.Cidade,
            Estado: user.ProprietarioPerfil?.Estado,
            CadastroPendente: user.CadastroPendente);

    private static string? NormalizarOpcional(string? valor, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return null;
        }

        var trimmed = valor.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}

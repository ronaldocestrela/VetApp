using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Identidade.Data;
using VetApp.Modules.Identidade.Data.Entities;
using VetApp.Modules.Identidade.Validation;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Results;

namespace VetApp.Modules.Identidade.Services;

/// <summary>
/// Implementação dos fluxos de registro, login e consulta de perfil do módulo de Identidade.
/// </summary>
public sealed class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole<Guid>> _roleManager;
    private readonly VetAppIdentityDbContext _dbContext;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly TimeProvider _timeProvider;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AuthService"/>.
    /// </summary>
    /// <param name="userManager">Gerenciador de usuários do ASP.NET Core Identity.</param>
    /// <param name="roleManager">Gerenciador de roles do ASP.NET Core Identity.</param>
    /// <param name="dbContext">Contexto EF Core isolado do módulo de Identidade.</param>
    /// <param name="jwtTokenService">Serviço gerador de tokens JWT.</param>
    /// <param name="timeProvider">Provedor determinístico de data/hora UTC para cálculo do período de teste de 14 dias.</param>
    public AuthService(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole<Guid>> roleManager,
        VetAppIdentityDbContext dbContext,
        IJwtTokenService jwtTokenService,
        TimeProvider? timeProvider = null)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _dbContext = dbContext;
        _jwtTokenService = jwtTokenService;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public async Task<Result<AuthResponseDto>> RegistrarProprietarioAsync(
        RegistrarProprietarioRequest request,
        CancellationToken cancellationToken = default)
    {
        var erroValidacao = ValidarDataAnnotations(request);
        if (erroValidacao is not null)
        {
            return Result.Failure<AuthResponseDto>(erroValidacao);
        }

        string? estadoNormalizado = null;
        if (!string.IsNullOrWhiteSpace(request.Estado))
        {
            if (!IdentidadeValidacoes.TryNormalizarUf(request.Estado, out var uf))
            {
                return Result.Failure<AuthResponseDto>(
                    Error.Validation("Identidade.EstadoInvalido", "A sigla do estado (UF) informada não é válida."));
            }

            estadoNormalizado = uf;
        }

        if (!IdentidadeValidacoes.TryNormalizarTelefone(request.Telefone, out var telefoneNormalizado))
        {
            return Result.Failure<AuthResponseDto>(
                Error.Validation("Identidade.TelefoneInvalido", "Informe um número de telefone válido com DDD (10 a 15 dígitos)."));
        }

        var emailNormalizado = request.Email.Trim();
        var existentePorEmail = await _userManager.FindByEmailAsync(emailNormalizado);
        if (existentePorEmail is not null && !existentePorEmail.CadastroPendente)
        {
            return Result.Failure<AuthResponseDto>(
                Error.Conflict("Identidade.EmailDuplicado", "Já existe uma conta cadastrada com este endereço de e-mail."));
        }

        await GarantirRolesPadraoAsync();

        // Verifica se existe um pré-cadastro pendente criado por veterinário (match por e-mail ou telefone normalizado).
        ApplicationUser? usuarioPendente = null;
        if (existentePorEmail is { CadastroPendente: true, TipoPerfil: TipoPerfilUsuario.Proprietario })
        {
            usuarioPendente = existentePorEmail;
        }
        else
        {
            usuarioPendente = await _dbContext.Users
                .FirstOrDefaultAsync(
                    u => u.CadastroPendente
                         && u.TipoPerfil == TipoPerfilUsuario.Proprietario
                         && u.TelefoneNormalizado == telefoneNormalizado,
                    cancellationToken);
        }

        if (usuarioPendente is not null)
        {
            // Ativa a conta pendente mantendo o mesmo Guid para que todos os animais e atendimentos sejam herdados automaticamente.
            usuarioPendente.NomeCompleto = request.NomeCompleto.Trim();
            usuarioPendente.Telefone = request.Telefone.Trim();
            usuarioPendente.TelefoneNormalizado = telefoneNormalizado;
            usuarioPendente.Email = emailNormalizado;
            usuarioPendente.NormalizedEmail = _userManager.NormalizeEmail(emailNormalizado);
            usuarioPendente.UserName = emailNormalizado;
            usuarioPendente.NormalizedUserName = _userManager.NormalizeName(emailNormalizado);
            usuarioPendente.CadastroPendente = false;
            usuarioPendente.Ativo = true;

            // Para proprietários pré-cadastrados, o período de teste gratuito de 14 dias inicia na ativação da conta.
            var agoraAtivacao = _timeProvider.GetUtcNow().UtcDateTime;
            usuarioPendente.StatusPlano = StatusPlano.Trial;
            usuarioPendente.DataInicioTrialUtc = agoraAtivacao;
            usuarioPendente.DataFimTrialUtc = agoraAtivacao.AddDays(14);

            var updateResult = await _userManager.UpdateAsync(usuarioPendente);
            if (!updateResult.Succeeded)
            {
                return Result.Failure<AuthResponseDto>(MapearErroIdentity(updateResult));
            }

            var passwordResult = await _userManager.AddPasswordAsync(usuarioPendente, request.Senha);
            if (!passwordResult.Succeeded)
            {
                return Result.Failure<AuthResponseDto>(MapearErroIdentity(passwordResult));
            }

            if (!await _userManager.IsInRoleAsync(usuarioPendente, VetAppRoles.Proprietario))
            {
                var addRoleResult = await _userManager.AddToRoleAsync(usuarioPendente, VetAppRoles.Proprietario);
                if (!addRoleResult.Succeeded)
                {
                    return Result.Failure<AuthResponseDto>(MapearErroIdentity(addRoleResult));
                }
            }

            var perfilPendente = await _dbContext.ProprietariosPerfis
                .FirstOrDefaultAsync(p => p.UserId == usuarioPendente.Id, cancellationToken);

            if (perfilPendente is null)
            {
                _dbContext.ProprietariosPerfis.Add(new ProprietarioPerfil
                {
                    UserId = usuarioPendente.Id,
                    NomePropriedade = NullSeVazio(request.NomePropriedade),
                    EnderecoPropriedade = NullSeVazio(request.EnderecoPropriedade),
                    Cidade = NullSeVazio(request.Cidade),
                    Estado = estadoNormalizado
                });
            }
            else
            {
                // Preserva dados preenchidos pelo veterinário caso o proprietário deixe os campos opcionais em branco.
                perfilPendente.NomePropriedade = NullSeVazio(request.NomePropriedade) ?? perfilPendente.NomePropriedade;
                perfilPendente.EnderecoPropriedade = NullSeVazio(request.EnderecoPropriedade) ?? perfilPendente.EnderecoPropriedade;
                perfilPendente.Cidade = NullSeVazio(request.Cidade) ?? perfilPendente.Cidade;
                perfilPendente.Estado = estadoNormalizado ?? perfilPendente.Estado;
            }

            await _dbContext.SaveChangesAsync(cancellationToken);

            return Result.Success(CriarAuthResponse(
                usuarioPendente,
                VetAppRoles.Proprietario,
                crmv: null,
                ufCrmv: null,
                cadastroPendenteReivindicado: true));
        }

        var agoraProp = _timeProvider.GetUtcNow();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = emailNormalizado,
            Email = emailNormalizado,
            NomeCompleto = request.NomeCompleto.Trim(),
            Telefone = request.Telefone.Trim(),
            TelefoneNormalizado = telefoneNormalizado,
            TipoPerfil = TipoPerfilUsuario.Proprietario,
            DataCriacaoUtc = agoraProp,
            Ativo = true,
            CadastroPendente = false,
            StatusPlano = StatusPlano.Trial,
            DataInicioTrialUtc = agoraProp.UtcDateTime,
            DataFimTrialUtc = agoraProp.UtcDateTime.AddDays(14)
        };

        var createResult = await _userManager.CreateAsync(user, request.Senha);
        if (!createResult.Succeeded)
        {
            return Result.Failure<AuthResponseDto>(MapearErroIdentity(createResult));
        }

        var roleResult = await _userManager.AddToRoleAsync(user, VetAppRoles.Proprietario);
        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user);
            return Result.Failure<AuthResponseDto>(MapearErroIdentity(roleResult));
        }

        var perfil = new ProprietarioPerfil
        {
            UserId = user.Id,
            NomePropriedade = NullSeVazio(request.NomePropriedade),
            EnderecoPropriedade = NullSeVazio(request.EnderecoPropriedade),
            Cidade = NullSeVazio(request.Cidade),
            Estado = estadoNormalizado
        };

        _dbContext.ProprietariosPerfis.Add(perfil);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(CriarAuthResponse(user, VetAppRoles.Proprietario, crmv: null, ufCrmv: null));
    }

    /// <inheritdoc />
    public async Task<Result<AuthResponseDto>> RegistrarVeterinarioAsync(
        RegistrarVeterinarioRequest request,
        CancellationToken cancellationToken = default)
    {
        var erroValidacao = ValidarDataAnnotations(request);
        if (erroValidacao is not null)
        {
            return Result.Failure<AuthResponseDto>(erroValidacao);
        }

        if (!IdentidadeValidacoes.TryNormalizarCrmv(request.Crmv, out var crmvNormalizado))
        {
            return Result.Failure<AuthResponseDto>(
                Error.Validation("Identidade.CrmvInvalido", "O número de CRMV informado possui formato inválido."));
        }

        if (!IdentidadeValidacoes.TryNormalizarUf(request.UfCrmv, out var ufNormalizada))
        {
            return Result.Failure<AuthResponseDto>(
                Error.Validation("Identidade.UfCrmvInvalida", "A UF do CRMV informada não é uma Unidade Federativa válida."));
        }

        var emailNormalizado = request.Email.Trim();
        var existenteEmail = await _userManager.FindByEmailAsync(emailNormalizado);
        if (existenteEmail is not null)
        {
            return Result.Failure<AuthResponseDto>(
                Error.Conflict("Identidade.EmailDuplicado", "Já existe uma conta cadastrada com este endereço de e-mail."));
        }

        // Regra de negócio: o par (CRMV, UF_CRMV) deve ser único.
        var crmvJaExiste = await _dbContext.VeterinariosPerfis
            .AnyAsync(v => v.Crmv == crmvNormalizado && v.UfCrmv == ufNormalizada, cancellationToken);

        if (crmvJaExiste)
        {
            return Result.Failure<AuthResponseDto>(
                Error.Conflict("Identidade.CrmvDuplicado", $"Já existe um veterinário cadastrado com o CRMV {crmvNormalizado}/{ufNormalizada}."));
        }

        await GarantirRolesPadraoAsync();

        _ = IdentidadeValidacoes.TryNormalizarTelefone(request.Telefone, out var telefoneNormalizado);

        var agoraVet = _timeProvider.GetUtcNow();
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = emailNormalizado,
            Email = emailNormalizado,
            NomeCompleto = request.NomeCompleto.Trim(),
            Telefone = request.Telefone.Trim(),
            TelefoneNormalizado = telefoneNormalizado,
            TipoPerfil = TipoPerfilUsuario.Veterinario,
            DataCriacaoUtc = agoraVet,
            Ativo = true,
            CadastroPendente = false,
            StatusPlano = StatusPlano.Trial,
            DataInicioTrialUtc = agoraVet.UtcDateTime,
            DataFimTrialUtc = agoraVet.UtcDateTime.AddDays(14)
        };

        var createResult = await _userManager.CreateAsync(user, request.Senha);
        if (!createResult.Succeeded)
        {
            return Result.Failure<AuthResponseDto>(MapearErroIdentity(createResult));
        }

        var roleResult = await _userManager.AddToRoleAsync(user, VetAppRoles.Veterinario);
        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user);
            return Result.Failure<AuthResponseDto>(MapearErroIdentity(roleResult));
        }

        var perfil = new VeterinarioPerfil
        {
            UserId = user.Id,
            Crmv = crmvNormalizado,
            UfCrmv = ufNormalizada
        };

        _dbContext.VeterinariosPerfis.Add(perfil);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(CriarAuthResponse(user, VetAppRoles.Veterinario, crmvNormalizado, ufNormalizada));
    }

    /// <inheritdoc />
    public async Task<Result<AuthResponseDto>> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        var erroValidacao = ValidarDataAnnotations(request);
        if (erroValidacao is not null)
        {
            return Result.Failure<AuthResponseDto>(erroValidacao);
        }

        var emailNormalizado = request.Email.Trim();
        var user = await _userManager.FindByEmailAsync(emailNormalizado);
        if (user is null || !user.Ativo)
        {
            return Result.Failure<AuthResponseDto>(
                Error.Unauthorized("Identidade.CredenciaisInvalidas", "E-mail ou senha inválidos."));
        }

        var senhaValida = await _userManager.CheckPasswordAsync(user, request.Senha);
        if (!senhaValida)
        {
            return Result.Failure<AuthResponseDto>(
                Error.Unauthorized("Identidade.CredenciaisInvalidas", "E-mail ou senha inválidos."));
        }

        var roles = await _userManager.GetRolesAsync(user);
        var role = roles.FirstOrDefault() ?? VetAppRoles.FromTipoPerfil(user.TipoPerfil);

        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        if (user.StatusPlano == StatusPlano.Trial && user.ObterStatusPlanoEfetivo(agoraUtc) == StatusPlano.Expirado)
        {
            user.StatusPlano = StatusPlano.Expirado;
            await _userManager.UpdateAsync(user);
        }

        string? crmv = null;
        string? ufCrmv = null;
        if (user.TipoPerfil == TipoPerfilUsuario.Veterinario)
        {
            var vetPerfil = await _dbContext.VeterinariosPerfis
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.UserId == user.Id, cancellationToken);

            crmv = vetPerfil?.Crmv;
            ufCrmv = vetPerfil?.UfCrmv;
        }

        return Result.Success(CriarAuthResponse(user, role, crmv, ufCrmv));
    }

    /// <inheritdoc />
    public async Task<Result<UsuarioMeDto>> ObterPerfilAtualAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users
            .AsNoTracking()
            .Include(u => u.ProprietarioPerfil)
            .Include(u => u.VeterinarioPerfil)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null)
        {
            return Result.Failure<UsuarioMeDto>(
                Error.NotFound("Identidade.UsuarioNaoEncontrado", "Usuário autenticado não foi encontrado."));
        }

        var role = VetAppRoles.FromTipoPerfil(user.TipoPerfil);
        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var statusEfetivo = user.ObterStatusPlanoEfetivo(agoraUtc);
        var diasRestantes = user.ObterDiasRestantesTrial(agoraUtc);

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

        var dto = new UsuarioMeDto(
            Id: user.Id,
            NomeCompleto: user.NomeCompleto,
            Email: user.Email ?? string.Empty,
            Telefone: user.Telefone,
            TipoPerfil: user.TipoPerfil,
            Role: role,
            Ativo: user.Ativo,
            DataCriacaoUtc: user.DataCriacaoUtc,
            Proprietario: user.ProprietarioPerfil is null
                ? null
                : new ProprietarioPerfilDto(
                    user.ProprietarioPerfil.NomePropriedade,
                    user.ProprietarioPerfil.EnderecoPropriedade,
                    user.ProprietarioPerfil.Cidade,
                    user.ProprietarioPerfil.Estado),
            Veterinario: user.VeterinarioPerfil is null
                ? null
                : new VeterinarioPerfilDto(
                    user.VeterinarioPerfil.Crmv,
                    user.VeterinarioPerfil.UfCrmv,
                    !string.IsNullOrWhiteSpace(user.VeterinarioPerfil.AssinaturaStorageKey),
                    user.VeterinarioPerfil.ChavePix,
                    user.VeterinarioPerfil.NomeBeneficiarioPix,
                    user.VeterinarioPerfil.CidadePix),
            StatusPlano: statusEfetivo,
            DataInicioTrialUtc: user.DataInicioTrialUtc,
            DataFimTrialUtc: user.DataFimTrialUtc,
            DiasRestantesTrial: diasRestantes);

        return Result.Success(dto);
    }

    /// <inheritdoc />
    public async Task<Result<VeterinarioPerfilDto>> AtualizarDadosPixVeterinarioAsync(
        Guid veterinarioId,
        AtualizarDadosPixVeterinarioRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            return Result.Failure<VeterinarioPerfilDto>(Error.Validation(
                "Identidade.DadosPixObrigatorios",
                "Os dados de recebimento via Pix são obrigatórios."));
        }

        var erroValidacao = ValidarDataAnnotations(request);
        if (erroValidacao is not null)
        {
            return Result.Failure<VeterinarioPerfilDto>(erroValidacao);
        }

        var perfil = await _dbContext.VeterinariosPerfis
            .Include(v => v.Usuario)
            .FirstOrDefaultAsync(v => v.UserId == veterinarioId, cancellationToken);

        if (perfil is null)
        {
            return Result.Failure<VeterinarioPerfilDto>(Error.NotFound(
                "Identidade.VeterinarioNaoEncontrado",
                "Perfil de médico veterinário não encontrado."));
        }

        var chavePix = NullSeVazio(request.ChavePix);
        if (chavePix is null)
        {
            perfil.ChavePix = null;
            perfil.NomeBeneficiarioPix = null;
            perfil.CidadePix = null;
        }
        else
        {
            perfil.ChavePix = chavePix;
            perfil.NomeBeneficiarioPix = NullSeVazio(request.NomeBeneficiarioPix) ?? perfil.Usuario.NomeCompleto;
            perfil.CidadePix = NullSeVazio(request.CidadePix);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        return Result.Success(new VeterinarioPerfilDto(
            Crmv: perfil.Crmv,
            UfCrmv: perfil.UfCrmv,
            PossuiAssinaturaVisual: !string.IsNullOrWhiteSpace(perfil.AssinaturaStorageKey),
            ChavePix: perfil.ChavePix,
            NomeBeneficiarioPix: perfil.NomeBeneficiarioPix,
            CidadePix: perfil.CidadePix));
    }

    private AuthResponseDto CriarAuthResponse(
        ApplicationUser user,
        string role,
        string? crmv,
        string? ufCrmv,
        bool cadastroPendenteReivindicado = false)
    {
        var agoraUtc = _timeProvider.GetUtcNow().UtcDateTime;
        var statusEfetivo = user.ObterStatusPlanoEfetivo(agoraUtc);
        var diasRestantes = user.ObterDiasRestantesTrial(agoraUtc);

        var tokenResult = _jwtTokenService.GerarToken(new JwtTokenUserData(
            UserId: user.Id,
            Email: user.Email ?? string.Empty,
            NomeCompleto: user.NomeCompleto,
            Role: role,
            Crmv: crmv,
            StatusPlano: statusEfetivo,
            DataFimTrialUtc: user.DataFimTrialUtc));

        var resumo = new UsuarioResumoDto(
            Id: user.Id,
            NomeCompleto: user.NomeCompleto,
            Email: user.Email ?? string.Empty,
            TipoPerfil: user.TipoPerfil,
            Role: role,
            Crmv: crmv,
            UfCrmv: ufCrmv,
            CadastroPendente: user.CadastroPendente,
            StatusPlano: statusEfetivo,
            DataFimTrialUtc: user.DataFimTrialUtc,
            DiasRestantesTrial: diasRestantes);

        return new AuthResponseDto(
            tokenResult.AccessToken,
            tokenResult.ExpiraEmUtc,
            resumo,
            cadastroPendenteReivindicado);
    }

    private async Task GarantirRolesPadraoAsync()
    {
        foreach (var roleName in VetAppRoles.All)
        {
            if (!await _roleManager.RoleExistsAsync(roleName))
            {
                await _roleManager.CreateAsync(new IdentityRole<Guid>(roleName));
            }
        }
    }

    private static Error? ValidarDataAnnotations(object request)
    {
        var results = new List<ValidationResult>();
        var context = new ValidationContext(request);
        if (Validator.TryValidateObject(request, context, results, validateAllProperties: true))
        {
            return null;
        }

        var mensagem = string.Join(" ", results.Select(r => r.ErrorMessage).Where(m => !string.IsNullOrWhiteSpace(m)));
        return Error.Validation("Identidade.DadosInvalidos", string.IsNullOrWhiteSpace(mensagem) ? "Dados de entrada inválidos." : mensagem);
    }

    private static Error MapearErroIdentity(IdentityResult identityResult)
    {
        var erros = identityResult.Errors.ToList();
        if (erros.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
        {
            return Error.Conflict("Identidade.EmailDuplicado", "Já existe uma conta cadastrada com este endereço de e-mail.");
        }

        var mensagem = string.Join(" ", erros.Select(e => e.Description));
        return Error.Validation("Identidade.ErroIdentity", string.IsNullOrWhiteSpace(mensagem) ? "Não foi possível concluir a operação de identidade." : mensagem);
    }

    private static string? NullSeVazio(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}

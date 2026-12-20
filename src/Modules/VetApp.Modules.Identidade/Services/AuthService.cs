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

    /// <summary>
    /// Inicializa uma nova instância de <see cref="AuthService"/>.
    /// </summary>
    /// <param name="userManager">Gerenciador de usuários do ASP.NET Core Identity.</param>
    /// <param name="roleManager">Gerenciador de roles do ASP.NET Core Identity.</param>
    /// <param name="dbContext">Contexto EF Core isolado do módulo de Identidade.</param>
    /// <param name="jwtTokenService">Serviço gerador de tokens JWT.</param>
    public AuthService(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole<Guid>> roleManager,
        VetAppIdentityDbContext dbContext,
        IJwtTokenService jwtTokenService)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _dbContext = dbContext;
        _jwtTokenService = jwtTokenService;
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

        var emailNormalizado = request.Email.Trim();
        var existente = await _userManager.FindByEmailAsync(emailNormalizado);
        if (existente is not null)
        {
            return Result.Failure<AuthResponseDto>(
                Error.Conflict("Identidade.EmailDuplicado", "Já existe uma conta cadastrada com este endereço de e-mail."));
        }

        await GarantirRolesPadraoAsync();

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = emailNormalizado,
            Email = emailNormalizado,
            NomeCompleto = request.NomeCompleto.Trim(),
            Telefone = request.Telefone.Trim(),
            TipoPerfil = TipoPerfilUsuario.Proprietario,
            DataCriacaoUtc = DateTimeOffset.UtcNow,
            Ativo = true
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

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = emailNormalizado,
            Email = emailNormalizado,
            NomeCompleto = request.NomeCompleto.Trim(),
            Telefone = request.Telefone.Trim(),
            TipoPerfil = TipoPerfilUsuario.Veterinario,
            DataCriacaoUtc = DateTimeOffset.UtcNow,
            Ativo = true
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
                    user.VeterinarioPerfil.UfCrmv));

        return Result.Success(dto);
    }

    private AuthResponseDto CriarAuthResponse(
        ApplicationUser user,
        string role,
        string? crmv,
        string? ufCrmv)
    {
        var tokenResult = _jwtTokenService.GerarToken(new JwtTokenUserData(
            UserId: user.Id,
            Email: user.Email ?? string.Empty,
            NomeCompleto: user.NomeCompleto,
            Role: role,
            Crmv: crmv));

        var resumo = new UsuarioResumoDto(
            Id: user.Id,
            NomeCompleto: user.NomeCompleto,
            Email: user.Email ?? string.Empty,
            TipoPerfil: user.TipoPerfil,
            Role: role,
            Crmv: crmv,
            UfCrmv: ufCrmv);

        return new AuthResponseDto(tokenResult.AccessToken, tokenResult.ExpiraEmUtc, resumo);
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

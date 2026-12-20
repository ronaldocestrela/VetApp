using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Identidade.Data;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Results;

namespace VetApp.Modules.Identidade.Contracts;

/// <summary>
/// Implementação do contrato público <see cref="IIdentidadeModuleApi"/> consumido por outros módulos via DI.
/// </summary>
public sealed class IdentidadeModuleApi : IIdentidadeModuleApi
{
    private readonly VetAppIdentityDbContext _dbContext;

    /// <summary>
    /// Inicializa uma nova instância de <see cref="IdentidadeModuleApi"/>.
    /// </summary>
    /// <param name="dbContext">Contexto isolado do módulo de Identidade.</param>
    public IdentidadeModuleApi(VetAppIdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <inheritdoc />
    public async Task<Result<UsuarioResumoDto>> ObterResumoUsuarioAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users
            .AsNoTracking()
            .Include(u => u.VeterinarioPerfil)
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
            UfCrmv: user.VeterinarioPerfil?.UfCrmv));
    }
}

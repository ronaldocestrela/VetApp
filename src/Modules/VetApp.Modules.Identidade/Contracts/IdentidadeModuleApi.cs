using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Identidade.Data;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Modules;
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
                UfCrmv: u.VeterinarioPerfil?.UfCrmv));

        return Result.Success<IReadOnlyDictionary<Guid, UsuarioResumoDto>>(dicionario);
    }
}

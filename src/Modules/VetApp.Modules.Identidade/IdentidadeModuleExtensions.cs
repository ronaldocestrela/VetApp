using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using VetApp.Modules.Identidade.Configuration;
using VetApp.Modules.Identidade.Contracts;
using VetApp.Modules.Identidade.Data;
using VetApp.Modules.Identidade.Data.Entities;
using VetApp.Modules.Identidade.Services;
using VetApp.Shared.Contracts.Modules;
using VetApp.Shared.Database;

namespace VetApp.Modules.Identidade;

/// <summary>
/// Métodos de extensão para registro do módulo de Identidade na Injeção de Dependência padrão do .NET.
/// </summary>
public static class IdentidadeModuleExtensions
{
    /// <summary>
    /// Registra o <see cref="VetAppIdentityDbContext"/> (schema <c>identity</c>), ASP.NET Core Identity,
    /// autenticação JWT Bearer e os serviços/contratos públicos do módulo de Identidade.
    /// </summary>
    /// <param name="services">Coleção de serviços da aplicação.</param>
    /// <param name="connectionStringFactory">Função que resolve a connection string do SQL Server 2025 a partir do container DI.</param>
    /// <param name="jwtSettingsFactory">Função que resolve <see cref="JwtSettings"/> validado a partir do container DI.</param>
    /// <returns>A própria <see cref="IServiceCollection"/> para encadeamento.</returns>
    public static IServiceCollection AddIdentidadeModule(
        this IServiceCollection services,
        Func<IServiceProvider, string> connectionStringFactory,
        Func<IServiceProvider, JwtSettings> jwtSettingsFactory)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(jwtSettingsFactory);

        services.AddDbContext<VetAppIdentityDbContext>((sp, options) =>
        {
            var connectionString = connectionStringFactory(sp);
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsHistoryTable("__EFMigrationsHistory", DatabaseSchemas.Identity));
        });

        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                // Permite pré-cadastro de proprietários pendentes sem e-mail; unicidade de e-mail é validada explicitamente em AuthService e IdentidadeModuleApi.
                options.User.RequireUniqueEmail = false;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<VetAppIdentityDbContext>()
            .AddDefaultTokenProviders();

        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer();

        // Configura JwtBearerOptions de forma lazy via DI para respeitar a validação fail-fast do .env.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<JwtSettings>((options, jwtSettings) =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtSettings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtSettings.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SecretKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero,
                    NameClaimType = "name",
                    RoleClaimType = "role"
                };
            });

        services.AddAuthorization();

        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IVeterinarioAssinaturaService, VeterinarioAssinaturaService>();
        services.AddScoped<IIdentidadeModuleApi, IdentidadeModuleApi>();
        services.AddScoped<IModuleDatabaseMigrator, IdentidadeDatabaseMigrator>();

        return services;
    }
}

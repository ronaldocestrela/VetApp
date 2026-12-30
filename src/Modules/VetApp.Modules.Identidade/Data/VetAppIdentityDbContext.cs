using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Identidade.Data.Entities;
using VetApp.Shared.Database;

namespace VetApp.Modules.Identidade.Data;

/// <summary>
/// Contexto EF Core isolado do módulo de Identidade, mapeado no schema <c>identity</c> do SQL Server 2025.
/// </summary>
public sealed class VetAppIdentityDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    /// <summary>
    /// Inicializa uma nova instância de <see cref="VetAppIdentityDbContext"/>.
    /// </summary>
    /// <param name="options">Opções de configuração do contexto EF Core.</param>
    public VetAppIdentityDbContext(DbContextOptions<VetAppIdentityDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Conjunto de perfis complementares de proprietários.
    /// </summary>
    public DbSet<ProprietarioPerfil> ProprietariosPerfis => Set<ProprietarioPerfil>();

    /// <summary>
    /// Conjunto de perfis complementares de médicos veterinários.
    /// </summary>
    public DbSet<VeterinarioPerfil> VeterinariosPerfis => Set<VeterinarioPerfil>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Isolamento por schema no SQL Server 2025 (ignorado apenas em provedores sem suporte a schema como SQLite em testes).
        if (!Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) ?? true)
        {
            builder.HasDefaultSchema(DatabaseSchemas.Identity);
        }

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.NomeCompleto)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(u => u.Telefone)
                .IsRequired()
                .HasMaxLength(20);

            entity.Property(u => u.TelefoneNormalizado)
                .IsRequired()
                .HasMaxLength(20)
                .HasDefaultValue(string.Empty);

            entity.Property(u => u.TipoPerfil)
                .IsRequired();

            entity.Property(u => u.DataCriacaoUtc)
                .IsRequired();

            entity.Property(u => u.Ativo)
                .IsRequired()
                .HasDefaultValue(true);

            entity.Property(u => u.CadastroPendente)
                .IsRequired()
                .HasDefaultValue(false);

            entity.Property(u => u.StatusPlano)
                .IsRequired()
                .HasDefaultValue(VetApp.Shared.Contracts.Identidade.StatusPlano.Trial);

            entity.Property(u => u.DataInicioTrialUtc)
                .IsRequired();

            entity.Property(u => u.DataFimTrialUtc)
                .IsRequired();

            entity.HasIndex(u => u.TelefoneNormalizado)
                .HasDatabaseName("IX_AspNetUsers_TelefoneNormalizado");

            entity.HasIndex(u => u.CadastradoPorVeterinarioId)
                .HasDatabaseName("IX_AspNetUsers_CadastradoPorVeterinarioId");
        });

        builder.Entity<ProprietarioPerfil>(entity =>
        {
            entity.ToTable("ProprietariosPerfis");
            entity.HasKey(p => p.UserId);

            entity.Property(p => p.NomePropriedade)
                .HasMaxLength(150);

            entity.Property(p => p.EnderecoPropriedade)
                .HasMaxLength(300);

            entity.Property(p => p.Cidade)
                .HasMaxLength(100);

            entity.Property(p => p.Estado)
                .HasMaxLength(2)
                .IsFixedLength();

            entity.HasOne(p => p.Usuario)
                .WithOne(u => u.ProprietarioPerfil)
                .HasForeignKey<ProprietarioPerfil>(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<VeterinarioPerfil>(entity =>
        {
            entity.ToTable("VeterinariosPerfis");
            entity.HasKey(v => v.UserId);

            entity.Property(v => v.Crmv)
                .IsRequired()
                .HasMaxLength(30);

            entity.Property(v => v.UfCrmv)
                .IsRequired()
                .HasMaxLength(2)
                .IsFixedLength();

            entity.Property(v => v.AssinaturaStorageKey)
                .HasMaxLength(500);

            entity.Property(v => v.ChavePix)
                .HasMaxLength(150);

            entity.Property(v => v.NomeBeneficiarioPix)
                .HasMaxLength(150);

            entity.Property(v => v.CidadePix)
                .HasMaxLength(60);

            // Regra de negócio: o número do CRMV é único por Unidade Federativa (CRMV + UF_CRMV).
            entity.HasIndex(v => new { v.Crmv, v.UfCrmv })
                .IsUnique()
                .HasDatabaseName("UX_VeterinariosPerfis_Crmv_UfCrmv");

            entity.HasOne(v => v.Usuario)
                .WithOne(u => u.VeterinarioPerfil)
                .HasForeignKey<VeterinarioPerfil>(v => v.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}

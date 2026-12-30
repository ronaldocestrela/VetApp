using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Acesso.Data.Entities;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Database;

namespace VetApp.Modules.Acesso.Data;

/// <summary>
/// Contexto EF Core isolado do módulo <c>Acesso</c>, mapeado no schema <c>acesso</c> do SQL Server 2025.
/// </summary>
public sealed class AcessoDbContext : DbContext
{
    /// <summary>
    /// Inicializa uma nova instância de <see cref="AcessoDbContext"/>.
    /// </summary>
    /// <param name="options">Opções de configuração do contexto EF Core.</param>
    public AcessoDbContext(DbContextOptions<AcessoDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Conjunto de convites temporários de acesso gerados por proprietários.
    /// </summary>
    public DbSet<ConviteAcesso> ConvitesAcesso => Set<ConviteAcesso>();

    /// <summary>
    /// Conjunto de permissões de acesso (ativas e revogadas) concedidas a médicos veterinários.
    /// </summary>
    public DbSet<AcessoVeterinario> AcessosVeterinarios => Set<AcessoVeterinario>();

    /// <summary>
    /// Conjunto de solicitações rápidas de acesso abertas por médicos veterinários para aprovação do proprietário.
    /// </summary>
    public DbSet<SolicitacaoAcesso> SolicitacoesAcesso => Set<SolicitacaoAcesso>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Isolamento por schema no SQL Server 2025 (ignorado apenas em provedores sem suporte a schema como SQLite em testes).
        if (!Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) ?? true)
        {
            modelBuilder.HasDefaultSchema(DatabaseSchemas.Acesso);
        }

        modelBuilder.Entity<ConviteAcesso>(entity =>
        {
            entity.ToTable("ConvitesAcesso");
            entity.HasKey(c => c.Id);

            entity.Property(c => c.AnimalId)
                .IsRequired();

            entity.Property(c => c.ProprietarioId)
                .IsRequired();

            entity.Property(c => c.CodigoAcesso)
                .IsRequired()
                .HasMaxLength(8);

            entity.Property(c => c.NivelPermissao)
                .IsRequired()
                .HasDefaultValue(NivelPermissaoAcesso.EdicaoTotal);

            entity.Property(c => c.DataCriacaoUtc)
                .IsRequired();

            entity.Property(c => c.ExpiraEmUtc)
                .IsRequired();

            entity.Property(c => c.Utilizado)
                .IsRequired();

            entity.HasIndex(c => c.CodigoAcesso)
                .IsUnique()
                .HasDatabaseName("UX_ConvitesAcesso_CodigoAcesso");

            entity.HasIndex(c => new { c.AnimalId, c.Utilizado, c.ExpiraEmUtc })
                .HasDatabaseName("IX_ConvitesAcesso_AnimalId_Utilizado_ExpiraEmUtc");
        });

        modelBuilder.Entity<AcessoVeterinario>(entity =>
        {
            entity.ToTable("AcessosVeterinarios");
            entity.HasKey(a => a.Id);

            entity.Property(a => a.AnimalId)
                .IsRequired();

            entity.Property(a => a.ProprietarioId)
                .IsRequired();

            entity.Property(a => a.VeterinarioId)
                .IsRequired();

            entity.Property(a => a.NivelPermissao)
                .IsRequired()
                .HasDefaultValue(NivelPermissaoAcesso.EdicaoTotal);

            entity.Property(a => a.DataConcessaoUtc)
                .IsRequired();

            entity.Property(a => a.Ativo)
                .IsRequired();

            entity.HasIndex(a => new { a.VeterinarioId, a.AnimalId, a.Ativo })
                .HasDatabaseName("IX_AcessosVeterinarios_VeterinarioId_AnimalId_Ativo");

            entity.HasIndex(a => new { a.AnimalId, a.Ativo })
                .HasDatabaseName("IX_AcessosVeterinarios_AnimalId_Ativo");

            entity.HasIndex(a => new { a.VeterinarioId, a.Ativo })
                .HasDatabaseName("IX_AcessosVeterinarios_VeterinarioId_Ativo");
        });

        modelBuilder.Entity<SolicitacaoAcesso>(entity =>
        {
            entity.ToTable("SolicitacoesAcesso");
            entity.HasKey(s => s.Id);

            entity.Property(s => s.ProprietarioId)
                .IsRequired();

            entity.Property(s => s.VeterinarioId)
                .IsRequired();

            entity.Property(s => s.NivelSolicitado)
                .IsRequired()
                .HasDefaultValue(NivelPermissaoAcesso.EdicaoTotal);

            entity.Property(s => s.Status)
                .IsRequired()
                .HasDefaultValue(StatusSolicitacaoAcesso.Pendente);

            entity.Property(s => s.DataSolicitacaoUtc)
                .IsRequired();

            entity.HasIndex(s => new { s.ProprietarioId, s.Status, s.DataSolicitacaoUtc })
                .HasDatabaseName("IX_SolicitacoesAcesso_ProprietarioId_Status_DataSolicitacaoUtc");

            entity.HasIndex(s => new { s.VeterinarioId, s.ProprietarioId, s.AnimalId, s.Status })
                .HasDatabaseName("IX_SolicitacoesAcesso_VeterinarioId_ProprietarioId_AnimalId_Status");
        });
    }
}

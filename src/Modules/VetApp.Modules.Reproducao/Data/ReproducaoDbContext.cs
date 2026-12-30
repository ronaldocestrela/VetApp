using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Reproducao.Data.Entities;
using VetApp.Shared.Database;

namespace VetApp.Modules.Reproducao.Data;

/// <summary>
/// Contexto EF Core isolado do módulo <c>Reproducao</c>, mapeado no schema <c>reproducao</c> do SQL Server 2025.
/// </summary>
public sealed class ReproducaoDbContext : DbContext
{
    /// <summary>
    /// Inicializa uma nova instância de <see cref="ReproducaoDbContext"/>.
    /// </summary>
    /// <param name="options">Opções de configuração do contexto EF Core.</param>
    public ReproducaoDbContext(DbContextOptions<ReproducaoDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Conjunto de eventos reprodutivos registrados para as fêmeas do rebanho.
    /// </summary>
    public DbSet<EventoReprodutivo> EventosReprodutivos => Set<EventoReprodutivo>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Isolamento por schema no SQL Server 2025 (ignorado em SQLite usado em testes automatizados).
        if (!Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) ?? true)
        {
            modelBuilder.HasDefaultSchema(DatabaseSchemas.Reproducao);
        }

        modelBuilder.Entity<EventoReprodutivo>(entity =>
        {
            entity.ToTable("EventosReprodutivos");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.AnimalFemeaId)
                .IsRequired();

            entity.Property(e => e.NomeSemenOuReprodutorExterno)
                .HasMaxLength(150);

            entity.Property(e => e.Tipo)
                .IsRequired();

            entity.Property(e => e.DataEvento)
                .IsRequired();

            entity.Property(e => e.MetodoDiagnostico)
                .HasMaxLength(100);

            entity.Property(e => e.Observacoes)
                .HasMaxLength(500);

            entity.Property(e => e.RegistradoPorUserId)
                .IsRequired();

            entity.Property(e => e.DataCriacaoUtc)
                .IsRequired();

            entity.HasIndex(e => new { e.AnimalFemeaId, e.DataEvento })
                .HasDatabaseName("IX_EventosReprodutivos_AnimalFemeaId_DataEvento");

            entity.HasIndex(e => e.DataPrevistaParto)
                .HasDatabaseName("IX_EventosReprodutivos_DataPrevistaParto");
        });
    }
}

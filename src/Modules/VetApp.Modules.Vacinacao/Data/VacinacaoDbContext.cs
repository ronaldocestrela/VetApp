using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Vacinacao.Data.Entities;
using VetApp.Shared.Database;

namespace VetApp.Modules.Vacinacao.Data;

/// <summary>
/// Contexto EF Core isolado do módulo <c>Vacinacao</c>, mapeado no schema <c>vacinacao</c> do SQL Server 2025.
/// </summary>
public sealed class VacinacaoDbContext : DbContext
{
    /// <summary>
    /// Inicializa uma nova instância de <see cref="VacinacaoDbContext"/>.
    /// </summary>
    /// <param name="options">Opções de configuração do contexto EF Core.</param>
    public VacinacaoDbContext(DbContextOptions<VacinacaoDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Conjunto de registros de vacinação e vermifugação dos animais.
    /// </summary>
    public DbSet<RegistroVacinaVermifugo> RegistrosVacinasVermifugos => Set<RegistroVacinaVermifugo>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Isolamento por schema no SQL Server 2025 (ignorado apenas em provedores sem suporte a schema como SQLite em testes).
        if (!Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) ?? true)
        {
            modelBuilder.HasDefaultSchema(DatabaseSchemas.Vacinacao);
        }

        modelBuilder.Entity<RegistroVacinaVermifugo>(entity =>
        {
            entity.ToTable("RegistrosVacinasVermifugos");
            entity.HasKey(r => r.Id);

            entity.Property(r => r.AnimalId)
                .IsRequired();

            entity.Property(r => r.Tipo)
                .IsRequired();

            entity.Property(r => r.NomeProduto)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(r => r.DataAplicacao)
                .IsRequired();

            entity.Property(r => r.Observacoes)
                .HasMaxLength(500);

            entity.Property(r => r.RegistradoPorUserId)
                .IsRequired();

            entity.Property(r => r.DataCadastroUtc)
                .IsRequired();

            entity.HasIndex(r => r.AnimalId)
                .HasDatabaseName("IX_RegistrosVacinasVermifugos_AnimalId");

            entity.HasIndex(r => new { r.AnimalId, r.DataAplicacao })
                .HasDatabaseName("IX_RegistrosVacinasVermifugos_AnimalId_DataAplicacao");

            entity.HasIndex(r => new { r.AnimalId, r.ClientRequestId })
                .IsUnique()
                .HasFilter("[ClientRequestId] IS NOT NULL")
                .HasDatabaseName("UX_RegistrosVacinasVermifugos_AnimalId_ClientRequestId");
        });
    }
}

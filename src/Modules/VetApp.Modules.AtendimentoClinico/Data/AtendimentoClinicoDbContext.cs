using Microsoft.EntityFrameworkCore;
using VetApp.Modules.AtendimentoClinico.Data.Entities;
using VetApp.Shared.Database;

namespace VetApp.Modules.AtendimentoClinico.Data;

/// <summary>
/// Contexto EF Core isolado do módulo <c>AtendimentoClinico</c>, mapeado no schema <c>clinico</c> do SQL Server 2025.
/// </summary>
public sealed class AtendimentoClinicoDbContext : DbContext
{
    /// <summary>
    /// Inicializa uma nova instância de <see cref="AtendimentoClinicoDbContext"/>.
    /// </summary>
    /// <param name="options">Opções de configuração do contexto EF Core.</param>
    public AtendimentoClinicoDbContext(DbContextOptions<AtendimentoClinicoDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Conjunto de fichas de atendimento clínico de grandes animais.
    /// </summary>
    public DbSet<Entities.AtendimentoClinico> AtendimentosClinicos => Set<Entities.AtendimentoClinico>();

    /// <summary>
    /// Conjunto de exames físicos por sistema corporal vinculados aos atendimentos clínicos.
    /// </summary>
    public DbSet<ExameSistema> ExamesSistemas => Set<ExameSistema>();

    /// <summary>
    /// Conjunto de documentos clínicos oficiais (receitas, laudos e atestados) emitidos pelos veterinários.
    /// </summary>
    public DbSet<DocumentoClinico> DocumentosClinicos => Set<DocumentoClinico>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Isolamento por schema no SQL Server 2025 (ignorado apenas em provedores sem suporte a schema como SQLite em testes).
        if (!Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) ?? true)
        {
            modelBuilder.HasDefaultSchema(DatabaseSchemas.Clinico);
        }

        modelBuilder.Entity<Entities.AtendimentoClinico>(entity =>
        {
            entity.ToTable("AtendimentosClinicos");
            entity.HasKey(a => a.Id);

            entity.Property(a => a.AnimalId).IsRequired();
            entity.Property(a => a.VeterinarioId).IsRequired();
            entity.Property(a => a.DataAtendimentoUtc).IsRequired();
            entity.Property(a => a.DataCadastroUtc).IsRequired();

            entity.Property(a => a.QueixaPrincipal)
                .IsRequired()
                .HasMaxLength(1000);

            entity.Property(a => a.HistoricoMedicoPregresso).HasMaxLength(2000);
            entity.Property(a => a.FormaContencao).HasMaxLength(300);

            entity.Property(a => a.TemperaturaCelsius).HasPrecision(4, 1);
            entity.Property(a => a.Hidratacao).HasMaxLength(200);
            entity.Property(a => a.Mucosa).HasMaxLength(200);
            entity.Property(a => a.GloboOcular).HasMaxLength(200);
            entity.Property(a => a.Comportamento).HasMaxLength(200);
            entity.Property(a => a.TempoPreenchimentoCapilar).HasMaxLength(100);
            entity.Property(a => a.Pulso).HasMaxLength(200);

            entity.Property(a => a.SuspeitaClinica).HasMaxLength(2000);
            entity.Property(a => a.ExamesComplementares).HasMaxLength(2000);
            entity.Property(a => a.Prognostico).HasMaxLength(1000);
            entity.Property(a => a.PrescricaoTratamentos).HasMaxLength(3000);

            entity.HasMany(a => a.ExamesSistemas)
                .WithOne(e => e.AtendimentoClinico)
                .HasForeignKey(e => e.AtendimentoClinicoId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(a => new { a.AnimalId, a.DataAtendimentoUtc })
                .HasDatabaseName("IX_AtendimentosClinicos_AnimalId_DataAtendimentoUtc");

            entity.HasIndex(a => a.VeterinarioId)
                .HasDatabaseName("IX_AtendimentosClinicos_VeterinarioId");
        });

        modelBuilder.Entity<ExameSistema>(entity =>
        {
            entity.ToTable("ExamesSistemas");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.AtendimentoClinicoId).IsRequired();
            entity.Property(e => e.Sistema).IsRequired();
            entity.Property(e => e.Inspecao).HasMaxLength(1000);
            entity.Property(e => e.Ausculta).HasMaxLength(1000);
            entity.Property(e => e.Palpacao).HasMaxLength(1000);
            entity.Property(e => e.Percussao).HasMaxLength(1000);

            // Impede que o mesmo sistema corporal seja duplicado dentro da mesma ficha clínica.
            entity.HasIndex(e => new { e.AtendimentoClinicoId, e.Sistema })
                .IsUnique()
                .HasDatabaseName("UX_ExamesSistemas_AtendimentoClinicoId_Sistema");
        });

        modelBuilder.Entity<DocumentoClinico>(entity =>
        {
            entity.ToTable("DocumentosClinicos");
            entity.HasKey(d => d.Id);

            entity.Property(d => d.AnimalId).IsRequired();
            entity.Property(d => d.VeterinarioId).IsRequired();
            entity.Property(d => d.Tipo).IsRequired();
            entity.Property(d => d.ConteudoEstruturadoJson).IsRequired();
            entity.Property(d => d.CodigoVerificacao)
                .IsRequired()
                .HasMaxLength(32);
            entity.Property(d => d.DataEmissaoUtc).IsRequired();

            entity.HasOne(d => d.AtendimentoClinico)
                .WithMany()
                .HasForeignKey(d => d.AtendimentoId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(d => d.CodigoVerificacao)
                .IsUnique()
                .HasDatabaseName("UX_DocumentosClinicos_CodigoVerificacao");

            entity.HasIndex(d => new { d.AnimalId, d.DataEmissaoUtc })
                .HasDatabaseName("IX_DocumentosClinicos_AnimalId_DataEmissaoUtc");

            entity.HasIndex(d => d.VeterinarioId)
                .HasDatabaseName("IX_DocumentosClinicos_VeterinarioId");
        });
    }
}

using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Manejo.Data.Entities;
using VetApp.Shared.Database;

namespace VetApp.Modules.Manejo.Data;

/// <summary>
/// Contexto EF Core isolado do módulo <c>Manejo</c>, operando exclusivamente no schema <c>manejo</c>.
/// </summary>
public sealed class ManejoDbContext : DbContext
{
    /// <summary>
    /// Inicializa uma nova instância de <see cref="ManejoDbContext"/>.
    /// </summary>
    /// <param name="options">Opções de configuração do EF Core.</param>
    public ManejoDbContext(DbContextOptions<ManejoDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Lotes e piquetes cadastrados pelas propriedades.
    /// </summary>
    public DbSet<Lote> Lotes => Set<Lote>();

    /// <summary>
    /// Vínculos históricos e ativos entre animais e lotes/piquetes.
    /// </summary>
    public DbSet<LoteAnimal> LotesAnimais => Set<LoteAnimal>();

    /// <summary>
    /// Histórico de operações de manejo coletivo (vacinação, vermifugação e pesagem em lote).
    /// </summary>
    public DbSet<OperacaoManejoLote> OperacoesManejoLote => Set<OperacaoManejoLote>();

    /// <summary>
    /// Histórico de pesagens individuais e em lote dos animais para cálculo de GMD.
    /// </summary>
    public DbSet<RegistroPesagem> RegistrosPesagens => Set<RegistroPesagem>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema(DatabaseSchemas.Manejo);

        modelBuilder.Entity<Lote>(entity =>
        {
            entity.ToTable("Lotes");
            entity.HasKey(l => l.Id);

            entity.Property(l => l.Nome).HasMaxLength(120).IsRequired();
            entity.Property(l => l.PiqueteLocalizacao).HasMaxLength(150);
            entity.Property(l => l.Observacoes).HasMaxLength(500);
            entity.Property(l => l.Ativo).HasDefaultValue(true);

            entity.HasIndex(l => new { l.ProprietarioId, l.Ativo });
        });

        modelBuilder.Entity<LoteAnimal>(entity =>
        {
            entity.ToTable("LotesAnimais");
            entity.HasKey(la => la.Id);

            entity.HasOne(la => la.Lote)
                .WithMany(l => l.Animais)
                .HasForeignKey(la => la.LoteId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(la => new { la.LoteId, la.DataSaidaUtc });

            // Garante em nível de banco que um animal possua no máximo um vínculo ativo (DataSaidaUtc IS NULL) por vez.
            entity.HasIndex(la => la.AnimalId)
                .IsUnique()
                .HasFilter("[DataSaidaUtc] IS NULL");
        });

        modelBuilder.Entity<OperacaoManejoLote>(entity =>
        {
            entity.ToTable("OperacoesManejoLote");
            entity.HasKey(o => o.Id);

            entity.Property(o => o.ResumoObservacoes).HasMaxLength(500);

            entity.HasOne(o => o.Lote)
                .WithMany(l => l.Operacoes)
                .HasForeignKey(o => o.LoteId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(o => new { o.LoteId, o.DataOperacao });
        });

        modelBuilder.Entity<RegistroPesagem>(entity =>
        {
            entity.ToTable("RegistrosPesagens");
            entity.HasKey(p => p.Id);

            entity.Property(p => p.PesoKg).HasPrecision(10, 2);
            entity.Property(p => p.Observacoes).HasMaxLength(500);

            // Regra de negócio: no máximo uma pesagem oficial por animal por data para evitar divisão por zero no GMD.
            entity.HasIndex(p => new { p.AnimalId, p.DataPesagem })
                .IsUnique();

            // Idempotência para sincronização offline via SQLite WASM.
            entity.HasIndex(p => p.ClientRequestId)
                .IsUnique()
                .HasFilter("[ClientRequestId] IS NOT NULL");
        });
    }
}

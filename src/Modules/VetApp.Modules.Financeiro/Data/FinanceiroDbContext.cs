using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Financeiro.Data.Entities;
using VetApp.Shared.Database;

namespace VetApp.Modules.Financeiro.Data;

/// <summary>
/// Contexto EF Core isolado do módulo <c>Financeiro</c>, mapeado exclusivamente para o schema <c>financeiro</c>.
/// </summary>
public sealed class FinanceiroDbContext : DbContext
{
    /// <summary>
    /// Inicializa uma nova instância de <see cref="FinanceiroDbContext"/>.
    /// </summary>
    /// <param name="options">Opções de configuração do contexto EF Core.</param>
    public FinanceiroDbContext(DbContextOptions<FinanceiroDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Lançamentos de custo operacional por propriedade, animal ou lote.
    /// </summary>
    public DbSet<LancamentoCusto> LancamentosCustos => Set<LancamentoCusto>();

    /// <summary>
    /// Resumos financeiros vinculados a atendimentos clínicos para cobrança e PDF com Pix.
    /// </summary>
    public DbSet<ResumoFinanceiroVisita> ResumosFinanceirosVisitas => Set<ResumoFinanceiroVisita>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema(DatabaseSchemas.Financeiro);

        modelBuilder.Entity<LancamentoCusto>(entity =>
        {
            entity.ToTable("LancamentosCustos");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.ProprietarioId).IsRequired();
            entity.Property(e => e.Categoria).IsRequired();
            entity.Property(e => e.Descricao).IsRequired().HasMaxLength(200);
            entity.Property(e => e.Valor).HasPrecision(18, 2).IsRequired();
            entity.Property(e => e.DataLancamento).IsRequired();
            entity.Property(e => e.RatearPorLote).IsRequired();
            entity.Property(e => e.RegistradoPorUserId).IsRequired();
            entity.Property(e => e.DataCriacaoUtc).IsRequired();

            entity.HasIndex(e => new { e.ProprietarioId, e.DataLancamento });
            entity.HasIndex(e => e.AnimalId);
            entity.HasIndex(e => e.LoteId);
        });

        modelBuilder.Entity<ResumoFinanceiroVisita>(entity =>
        {
            entity.ToTable("ResumosFinanceirosVisitas");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.AtendimentoId).IsRequired();
            entity.Property(e => e.VeterinarioId).IsRequired();
            entity.Property(e => e.ValorConsulta).HasPrecision(18, 2).IsRequired();
            entity.Property(e => e.ValorMedicacoes).HasPrecision(18, 2).IsRequired();
            entity.Property(e => e.ValorDeslocamento).HasPrecision(18, 2).IsRequired();
            entity.Property(e => e.Desconto).HasPrecision(18, 2).IsRequired();
            entity.Property(e => e.ValorTotal).HasPrecision(18, 2).IsRequired();
            entity.Property(e => e.ObservacoesPagamento).HasMaxLength(500);
            entity.Property(e => e.IncluirNoPdf).IsRequired();
            entity.Property(e => e.DataAtualizacaoUtc).IsRequired();

            entity.HasIndex(e => e.AtendimentoId).IsUnique();
            entity.HasIndex(e => e.VeterinarioId);
        });
    }
}

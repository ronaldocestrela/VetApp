using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Vacinacao.Data.Entities;
using VetApp.Modules.Vacinacao.Data.Seed;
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
    /// Conjunto de registros de vacinação, vermifugação e carrapaticidas dos animais.
    /// </summary>
    public DbSet<RegistroVacinaVermifugo> RegistrosVacinasVermifugos => Set<RegistroVacinaVermifugo>();

    /// <summary>
    /// Conjunto de registros de aplicação de medicamentos (antibióticos, anti-inflamatórios e antiparasitários) com controle de carência.
    /// </summary>
    public DbSet<RegistroAplicacaoMedicamento> RegistrosAplicacoesMedicamentos => Set<RegistroAplicacaoMedicamento>();

    /// <summary>
    /// Catálogo configurável de campanhas profiláticas regionais e nacionais por UF e espécie.
    /// </summary>
    public DbSet<CampanhaProfilaticaRegional> CampanhasProfilaticasRegionais => Set<CampanhaProfilaticaRegional>();

    /// <summary>
    /// Catálogo configurável de princípios ativos antiparasitários vinculados aos seus grupos químicos.
    /// </summary>
    public DbSet<PrincipioAtivoAntiparasitario> PrincipiosAtivosAntiparasitarios => Set<PrincipioAtivoAntiparasitario>();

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

            entity.Property(r => r.PrincipioAtivo)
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

        modelBuilder.Entity<RegistroAplicacaoMedicamento>(entity =>
        {
            entity.ToTable("RegistrosAplicacoesMedicamentos");
            entity.HasKey(m => m.Id);

            entity.Property(m => m.AnimalId)
                .IsRequired();

            entity.Property(m => m.NomeProduto)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(m => m.PrincipioAtivo)
                .HasMaxLength(150);

            entity.Property(m => m.DataAplicacao)
                .IsRequired();

            entity.Property(m => m.DosagemAplicada)
                .HasMaxLength(100);

            entity.Property(m => m.Observacoes)
                .HasMaxLength(500);

            entity.Property(m => m.RegistradoPorUserId)
                .IsRequired();

            entity.Property(m => m.DataCadastroUtc)
                .IsRequired();

            entity.HasIndex(m => m.AnimalId)
                .HasDatabaseName("IX_RegistrosAplicacoesMedicamentos_AnimalId");

            entity.HasIndex(m => new { m.AnimalId, m.DataAplicacao })
                .HasDatabaseName("IX_RegistrosAplicacoesMedicamentos_AnimalId_DataAplicacao");
        });

        modelBuilder.Entity<CampanhaProfilaticaRegional>(entity =>
        {
            entity.ToTable("CampanhasProfilaticasRegionais");
            entity.HasKey(c => c.Id);

            entity.Property(c => c.NomeCampanha)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(c => c.DoencaAlvo)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(c => c.Uf)
                .IsRequired()
                .HasMaxLength(2);

            entity.Property(c => c.EspecieAlvo)
                .IsRequired();

            entity.Property(c => c.MesInicio)
                .IsRequired();

            entity.Property(c => c.MesFim)
                .IsRequired();

            entity.Property(c => c.Observacoes)
                .HasMaxLength(500);

            entity.HasIndex(c => new { c.Uf, c.EspecieAlvo })
                .HasDatabaseName("IX_CampanhasProfilaticasRegionais_Uf_EspecieAlvo");

            entity.HasData(CampanhasProfilaticasSeed.ObterCampanhasIniciais());
        });

        modelBuilder.Entity<PrincipioAtivoAntiparasitario>(entity =>
        {
            entity.ToTable("PrincipiosAtivosAntiparasitarios");
            entity.HasKey(p => p.Id);

            entity.Property(p => p.Nome)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(p => p.NomeNormalizado)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(p => p.GrupoQuimico)
                .IsRequired();

            entity.Property(p => p.Descricao)
                .HasMaxLength(300);

            entity.Property(p => p.Ativo)
                .IsRequired();

            entity.HasIndex(p => p.NomeNormalizado)
                .IsUnique()
                .HasDatabaseName("UX_PrincipiosAtivosAntiparasitarios_NomeNormalizado");

            entity.HasIndex(p => p.GrupoQuimico)
                .HasDatabaseName("IX_PrincipiosAtivosAntiparasitarios_GrupoQuimico");

            entity.HasData(PrincipiosAtivosSeed.ObterIniciais());
        });
    }
}

using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Animais.Data.Entities;
using VetApp.Shared.Database;

namespace VetApp.Modules.Animais.Data;

/// <summary>
/// Contexto EF Core isolado do módulo <c>Animais</c>, mapeado no schema <c>animais</c> do SQL Server 2025.
/// </summary>
public sealed class AnimaisDbContext : DbContext
{
    /// <summary>
    /// Inicializa uma nova instância de <see cref="AnimaisDbContext"/>.
    /// </summary>
    /// <param name="options">Opções de configuração do contexto EF Core.</param>
    public AnimaisDbContext(DbContextOptions<AnimaisDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Conjunto de animais cadastrados no módulo.
    /// </summary>
    public DbSet<Animal> Animais => Set<Animal>();

    /// <summary>
    /// Conjunto de identificadores físicos (brincos, RFID, marcas, tatuagens e registros) vinculados aos animais.
    /// </summary>
    public DbSet<IdentificadorAnimal> IdentificadoresAnimais => Set<IdentificadorAnimal>();

    /// <summary>
    /// Conjunto de documentos sanitários oficiais (Mormo, AIE, certificados e GTA) anexados aos animais.
    /// </summary>
    public DbSet<DocumentoSanitarioOficial> DocumentosSanitariosOficiais => Set<DocumentoSanitarioOficial>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Isolamento por schema no SQL Server 2025 (ignorado apenas em provedores sem suporte a schema como SQLite em testes).
        if (!Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) ?? true)
        {
            modelBuilder.HasDefaultSchema(DatabaseSchemas.Animais);
        }

        modelBuilder.Entity<Animal>(entity =>
        {
            entity.ToTable("Animais");
            entity.HasKey(a => a.Id);

            entity.Property(a => a.ProprietarioId)
                .IsRequired();

            entity.Property(a => a.Nome)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(a => a.Especie)
                .IsRequired();

            entity.Property(a => a.Raca)
                .HasMaxLength(80);

            entity.Property(a => a.TamanhoCm)
                .HasPrecision(10, 2);

            entity.Property(a => a.PesoKg)
                .HasPrecision(10, 2);

            entity.Property(a => a.Alimentacao)
                .HasMaxLength(300);

            entity.Property(a => a.AmbienteVive)
                .HasMaxLength(300);

            entity.Property(a => a.NomePaiExterno)
                .HasMaxLength(120);

            entity.Property(a => a.NomeMaeExterno)
                .HasMaxLength(120);

            entity.Property(a => a.LinhagemGenetica)
                .HasMaxLength(150);

            entity.Property(a => a.PesoNascimentoKg)
                .HasPrecision(10, 2);

            entity.Property(a => a.PesoDesmamaKg)
                .HasPrecision(10, 2);

            // Auto-referências de genealogia com DeleteBehavior.NoAction para evitar múltiplos caminhos em cascata no SQL Server.
            entity.HasOne(a => a.Pai)
                .WithMany()
                .HasForeignKey(a => a.PaiId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(a => a.Mae)
                .WithMany()
                .HasForeignKey(a => a.MaeId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.Property(a => a.Ativo)
                .IsRequired()
                .HasDefaultValue(true);

            entity.Property(a => a.DataCadastroUtc)
                .IsRequired();

            entity.Property(a => a.DataAtualizacaoUtc)
                .IsRequired();

            entity.HasIndex(a => a.ProprietarioId)
                .HasDatabaseName("IX_Animais_ProprietarioId");

            entity.HasIndex(a => a.Especie)
                .HasDatabaseName("IX_Animais_Especie");

            entity.HasIndex(a => new { a.ProprietarioId, a.Ativo })
                .HasDatabaseName("IX_Animais_ProprietarioId_Ativo");

            entity.HasIndex(a => a.CadastradoPorVeterinarioId)
                .HasDatabaseName("IX_Animais_CadastradoPorVeterinarioId");

            entity.HasIndex(a => a.PaiId)
                .HasDatabaseName("IX_Animais_PaiId");

            entity.HasIndex(a => a.MaeId)
                .HasDatabaseName("IX_Animais_MaeId");
        });

        modelBuilder.Entity<IdentificadorAnimal>(entity =>
        {
            entity.ToTable("IdentificadoresAnimais");
            entity.HasKey(i => i.Id);

            entity.Property(i => i.AnimalId)
                .IsRequired();

            entity.Property(i => i.ProprietarioId)
                .IsRequired();

            entity.Property(i => i.Tipo)
                .IsRequired();

            entity.Property(i => i.Codigo)
                .IsRequired()
                .HasMaxLength(80);

            entity.Property(i => i.CodigoNormalizado)
                .IsRequired()
                .HasMaxLength(80);

            entity.Property(i => i.Ativo)
                .IsRequired()
                .HasDefaultValue(true);

            entity.Property(i => i.DataVinculoUtc)
                .IsRequired();

            entity.HasOne(i => i.Animal)
                .WithMany(a => a.Identificadores)
                .HasForeignKey(i => i.AnimalId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(i => new { i.AnimalId, i.Ativo })
                .HasDatabaseName("IX_IdentificadoresAnimais_AnimalId_Ativo");

            entity.HasIndex(i => i.CodigoNormalizado)
                .HasDatabaseName("IX_IdentificadoresAnimais_CodigoNormalizado");

            var uniqueIndex = entity.HasIndex(i => new { i.ProprietarioId, i.Tipo, i.CodigoNormalizado })
                .IsUnique()
                .HasDatabaseName("UX_IdentificadoresAnimais_Proprietario_Tipo_Codigo_Ativo");

            if (!Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) ?? true)
            {
                uniqueIndex.HasFilter("[Ativo] = 1");
            }
            else
            {
                uniqueIndex.HasFilter("\"Ativo\" = 1");
            }
        });

        modelBuilder.Entity<DocumentoSanitarioOficial>(entity =>
        {
            entity.ToTable("DocumentosSanitariosOficiais");
            entity.HasKey(d => d.Id);

            entity.Property(d => d.AnimalId)
                .IsRequired();

            entity.Property(d => d.Tipo)
                .IsRequired();

            entity.Property(d => d.NumeroDocumento)
                .IsRequired()
                .HasMaxLength(80);

            entity.Property(d => d.LaboratorioOrgaoEmissor)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(d => d.DataEmissao)
                .IsRequired();

            entity.Property(d => d.Resultado)
                .IsRequired();

            entity.Property(d => d.ArquivoStorageKey)
                .IsRequired()
                .HasMaxLength(300);

            entity.Property(d => d.NomeArquivoOriginal)
                .IsRequired()
                .HasMaxLength(255);

            entity.Property(d => d.ContentType)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(d => d.RegistradoPorUserId)
                .IsRequired();

            entity.Property(d => d.DataCriacaoUtc)
                .IsRequired();

            entity.HasOne(d => d.Animal)
                .WithMany(a => a.DocumentosOficiais)
                .HasForeignKey(d => d.AnimalId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(d => new { d.AnimalId, d.Tipo })
                .HasDatabaseName("IX_DocumentosSanitariosOficiais_AnimalId_Tipo");
        });
    }
}

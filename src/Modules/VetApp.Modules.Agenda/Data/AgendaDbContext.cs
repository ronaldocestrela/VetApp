using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Agenda.Data.Entities;
using VetApp.Shared.Database;

namespace VetApp.Modules.Agenda.Data;

/// <summary>
/// Contexto EF Core isolado do módulo <c>Agenda</c>, mapeado exclusivamente para o schema <c>agenda</c>.
/// </summary>
public sealed class AgendaDbContext : DbContext
{
    /// <summary>
    /// Inicializa uma nova instância de <see cref="AgendaDbContext"/>.
    /// </summary>
    /// <param name="options">Opções de configuração do contexto EF Core.</param>
    public AgendaDbContext(DbContextOptions<AgendaDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Visitas e retornos agendados entre veterinários e proprietários.
    /// </summary>
    public DbSet<AgendamentoVisita> AgendamentosVisitas => Set<AgendamentoVisita>();

    /// <summary>
    /// Credenciais OAuth 2.0 criptografadas de usuários conectados ao Google Calendar.
    /// </summary>
    public DbSet<IntegracaoGoogleCalendar> IntegracoesGoogleCalendar => Set<IntegracaoGoogleCalendar>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema(DatabaseSchemas.Agenda);

        modelBuilder.Entity<AgendamentoVisita>(entity =>
        {
            entity.ToTable("AgendamentosVisitas");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.VeterinarioId).IsRequired();
            entity.Property(e => e.ProprietarioId).IsRequired();
            entity.Property(e => e.Titulo).IsRequired().HasMaxLength(150);
            entity.Property(e => e.Descricao).HasMaxLength(500);
            entity.Property(e => e.LocalPropriedade).HasMaxLength(300);
            entity.Property(e => e.InicioUtc).IsRequired();
            entity.Property(e => e.FimUtc).IsRequired();
            entity.Property(e => e.Status).IsRequired();
            entity.Property(e => e.GoogleEventId).HasMaxLength(256);
            entity.Property(e => e.DataCriacaoUtc).IsRequired();

            entity.HasIndex(e => new { e.VeterinarioId, e.InicioUtc });
            entity.HasIndex(e => new { e.ProprietarioId, e.InicioUtc });
        });

        modelBuilder.Entity<IntegracaoGoogleCalendar>(entity =>
        {
            entity.ToTable("IntegracoesGoogleCalendar");
            entity.HasKey(e => e.UserId);

            entity.Property(e => e.AccessTokenCriptografado).IsRequired().HasMaxLength(4000);
            entity.Property(e => e.RefreshTokenCriptografado).IsRequired().HasMaxLength(4000);
            entity.Property(e => e.ExpiraEmUtc).IsRequired();
            entity.Property(e => e.CalendarId).IsRequired().HasMaxLength(200);
            entity.Property(e => e.SincronizacaoAtiva).IsRequired();
            entity.Property(e => e.DataAtualizacaoUtc).IsRequired();
        });
    }
}

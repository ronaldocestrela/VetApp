using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using VetApp.Modules.AtendimentoClinico.Contracts;
using VetApp.Modules.AtendimentoClinico.Data;
using Xunit;
using AtendimentoEntity = VetApp.Modules.AtendimentoClinico.Data.Entities.AtendimentoClinico;

namespace VetApp.Tests.Unit.AtendimentoClinico;

/// <summary>
/// Testes unitários em xUnit para o contrato público <see cref="AtendimentoClinicoModuleApi"/>.
/// </summary>
public sealed class AtendimentoClinicoModuleApiXUnitTests
{
    /// <summary>
    /// Garante que o contrato retorna a data UTC do atendimento clínico mais recente por animal em lote.
    /// </summary>
    [Fact]
    public async Task ObterUltimosAtendimentosPorAnimaisAsync_DeveRetornarDataMaisRecentePorAnimal()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<AtendimentoClinicoDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var dbContext = new AtendimentoClinicoDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();

        var animal1 = Guid.NewGuid();
        var animal2 = Guid.NewGuid();
        var vetId = Guid.NewGuid();

        var antigo = new DateTime(2026, 11, 10, 10, 0, 0, DateTimeKind.Utc);
        var recente = new DateTime(2026, 12, 22, 16, 45, 0, DateTimeKind.Utc);

        dbContext.AtendimentosClinicos.AddRange(
            new AtendimentoEntity
            {
                Id = Guid.NewGuid(),
                AnimalId = animal1,
                VeterinarioId = vetId,
                DataAtendimentoUtc = antigo,
                DataCadastroUtc = antigo,
                QueixaPrincipal = "Atendimento antigo"
            },
            new AtendimentoEntity
            {
                Id = Guid.NewGuid(),
                AnimalId = animal1,
                VeterinarioId = vetId,
                DataAtendimentoUtc = recente,
                DataCadastroUtc = recente,
                QueixaPrincipal = "Atendimento recente"
            });

        await dbContext.SaveChangesAsync();

        var api = new AtendimentoClinicoModuleApi(dbContext);
        var result = await api.ObterUltimosAtendimentosPorAnimaisAsync([animal1, animal2]);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal(recente, result.Value[animal1]);
        Assert.False(result.Value.ContainsKey(animal2));
    }
}

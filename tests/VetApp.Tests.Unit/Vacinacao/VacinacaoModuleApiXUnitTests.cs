using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using VetApp.Modules.Vacinacao.Contracts;
using VetApp.Modules.Vacinacao.Data;
using VetApp.Modules.Vacinacao.Data.Entities;
using VetApp.Shared.Contracts.Vacinacao;
using Xunit;

namespace VetApp.Tests.Unit.Vacinacao;

/// <summary>
/// Testes unitários em xUnit para o contrato público <see cref="VacinacaoModuleApi"/>.
/// </summary>
public sealed class VacinacaoModuleApiXUnitTests
{
    /// <summary>
    /// Garante que doses vencidas e próximas do vencimento sejam contabilizadas em lote por animal,
    /// desconsiderando registros em dia ou sem próxima dose prevista.
    /// </summary>
    [Fact]
    public async Task ObterResumosSanitariosAnimaisAsync_DeveContabilizarVencidasEProximasEmLote()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<VacinacaoDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var dbContext = new VacinacaoDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();

        var animal1 = Guid.NewGuid();
        var animal2 = Guid.NewGuid();
        var hoje = new DateOnly(2026, 12, 23);

        dbContext.RegistrosVacinasVermifugos.AddRange(
            new RegistroVacinaVermifugo
            {
                Id = Guid.NewGuid(),
                AnimalId = animal1,
                Tipo = TipoAplicacaoSanitaria.Vacina,
                NomeProduto = "Raiva",
                DataAplicacao = hoje.AddDays(-100),
                ProximaDose = hoje.AddDays(-5), // Vencida
                RegistradoPorUserId = Guid.NewGuid(),
                DataCadastroUtc = DateTime.UtcNow
            },
            new RegistroVacinaVermifugo
            {
                Id = Guid.NewGuid(),
                AnimalId = animal1,
                Tipo = TipoAplicacaoSanitaria.Vermifugo,
                NomeProduto = "Ivermectina",
                DataAplicacao = hoje.AddDays(-20),
                ProximaDose = hoje.AddDays(15), // Próxima (<= 30 dias)
                RegistradoPorUserId = Guid.NewGuid(),
                DataCadastroUtc = DateTime.UtcNow
            },
            new RegistroVacinaVermifugo
            {
                Id = Guid.NewGuid(),
                AnimalId = animal1,
                Tipo = TipoAplicacaoSanitaria.Vacina,
                NomeProduto = "Aftosa",
                DataAplicacao = hoje.AddDays(-10),
                ProximaDose = hoje.AddDays(90), // Em dia (> 30 dias)
                RegistradoPorUserId = Guid.NewGuid(),
                DataCadastroUtc = DateTime.UtcNow
            },
            new RegistroVacinaVermifugo
            {
                Id = Guid.NewGuid(),
                AnimalId = animal2,
                Tipo = TipoAplicacaoSanitaria.Vacina,
                NomeProduto = "Tétano",
                DataAplicacao = hoje.AddDays(-10),
                ProximaDose = null, // Sem próxima dose
                RegistradoPorUserId = Guid.NewGuid(),
                DataCadastroUtc = DateTime.UtcNow
            });

        await dbContext.SaveChangesAsync();

        var api = new VacinacaoModuleApi(dbContext, new FixedTimeProvider(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero)));
        var result = await api.ObterResumosSanitariosAnimaisAsync([animal1, animal2]);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.True(result.Value.ContainsKey(animal1));
        Assert.Equal(1, result.Value[animal1].TotalVencidas);
        Assert.Equal(1, result.Value[animal1].TotalProximasDoVencimento);
        Assert.Equal(2, result.Value[animal1].TotalPendencias);
        Assert.False(result.Value.ContainsKey(animal2));
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}

using VetApp.Shared.Database;
using Xunit;

namespace VetApp.Tests.Unit.Database;

/// <summary>
/// Testes unitários em xUnit garantindo os schemas isolados do Monólito Modular no SQL Server 2025.
/// </summary>
public sealed class DatabaseSchemasXUnitTests
{
    /// <summary>
    /// Garante que todos os 7 schemas obrigatórios de módulos estão definidos com os nomes esperados.
    /// </summary>
    [Fact]
    public void Constantes_DevemDefinirOsSeteSchemasObrigatoriosDoMonolitoModular()
    {
        Assert.Equal("identity", DatabaseSchemas.Identity);
        Assert.Equal("animais", DatabaseSchemas.Animais);
        Assert.Equal("vacinacao", DatabaseSchemas.Vacinacao);
        Assert.Equal("acesso", DatabaseSchemas.Acesso);
        Assert.Equal("clinico", DatabaseSchemas.Clinico);
        Assert.Equal("manejo", DatabaseSchemas.Manejo);
        Assert.Equal("reproducao", DatabaseSchemas.Reproducao);
    }

    /// <summary>
    /// Garante que <see cref="DatabaseSchemas.All"/> contém todos os schemas sem duplicidades.
    /// </summary>
    [Fact]
    public void All_DeveConterTodosOsSchemasDistintos()
    {
        Assert.Equal(7, DatabaseSchemas.All.Count);
        Assert.Equal(7, DatabaseSchemas.All.Distinct(StringComparer.Ordinal).Count());
        Assert.Contains(DatabaseSchemas.Identity, DatabaseSchemas.All);
        Assert.Contains(DatabaseSchemas.Animais, DatabaseSchemas.All);
        Assert.Contains(DatabaseSchemas.Vacinacao, DatabaseSchemas.All);
        Assert.Contains(DatabaseSchemas.Acesso, DatabaseSchemas.All);
        Assert.Contains(DatabaseSchemas.Clinico, DatabaseSchemas.All);
        Assert.Contains(DatabaseSchemas.Manejo, DatabaseSchemas.All);
        Assert.Contains(DatabaseSchemas.Reproducao, DatabaseSchemas.All);
    }
}

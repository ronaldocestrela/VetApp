using VetApp.Shared.Contracts.Sistema;
using Xunit;

namespace VetApp.Tests.Unit.Sistema;

/// <summary>
/// Testes unitários em xUnit para o contrato <see cref="ApiHealthResponse"/>.
/// </summary>
public sealed class ApiHealthResponseXUnitTests
{
    /// <summary>
    /// Garante que o DTO preserva os valores informados na construção.
    /// </summary>
    [Fact]
    public void Construtor_DevePreservarPropriedadesInformadas()
    {
        var timestamp = new DateTimeOffset(2026, 12, 18, 22, 0, 0, TimeSpan.Zero);

        var response = new ApiHealthResponse("Healthy", "VetApp.Api", timestamp);

        Assert.Equal("Healthy", response.Status);
        Assert.Equal("VetApp.Api", response.Aplicacao);
        Assert.Equal(timestamp, response.TimestampUtc);
    }

    /// <summary>
    /// Garante igualdade estrutural por valor entre instâncias idênticas do record.
    /// </summary>
    [Fact]
    public void Igualdade_InstanciasComMesmosDadosDevemSerIguais()
    {
        var timestamp = new DateTimeOffset(2026, 12, 18, 22, 0, 0, TimeSpan.Zero);

        var a = new ApiHealthResponse("Healthy", "VetApp.Api", timestamp);
        var b = new ApiHealthResponse("Healthy", "VetApp.Api", timestamp);

        Assert.Equal(a, b);
    }
}

using VetApp.Shared.Contracts.AtendimentoClinico;
using Xunit;

namespace VetApp.Tests.Unit.AtendimentoClinico;

/// <summary>
/// Testes unitários em xUnit para <see cref="PdfArquivoHelper"/>.
/// </summary>
public sealed class PdfArquivoHelperXUnitTests
{
    /// <summary>
    /// Garante geração de nome amigável no formato <c>atendimento-{slug}-{yyyyMMdd}.pdf</c> removendo acentos e espaços.
    /// </summary>
    [Theory]
    [InlineData("Trovão Negro", 2026, 12, 20, "atendimento-trovao-negro-20261220.pdf")]
    [InlineData("  Estrela da Manhã! ", 2026, 1, 5, "atendimento-estrela-da-manha-20260105.pdf")]
    [InlineData("Pé-de-Pano_01", 2026, 7, 14, "atendimento-pe-de-pano-01-20260714.pdf")]
    [InlineData("   ", 2026, 12, 20, "atendimento-animal-20261220.pdf")]
    [InlineData(null, 2026, 12, 20, "atendimento-animal-20261220.pdf")]
    [InlineData("@@###", 2026, 12, 20, "atendimento-animal-20261220.pdf")]
    public void GerarNomeArquivo_DeveNormalizarNomeEFormatarData(
        string? nomeAnimal,
        int ano,
        int mes,
        int dia,
        string esperado)
    {
        var data = new DateTime(ano, mes, dia, 15, 30, 0, DateTimeKind.Utc);

        var resultado = PdfArquivoHelper.GerarNomeArquivo(nomeAnimal, data);

        Assert.Equal(esperado, resultado);
    }
}

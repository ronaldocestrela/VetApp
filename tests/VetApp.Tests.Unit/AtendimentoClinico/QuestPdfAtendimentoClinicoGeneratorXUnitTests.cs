using System.Text;
using VetApp.Modules.AtendimentoClinico.Services;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.AtendimentoClinico;
using Xunit;

namespace VetApp.Tests.Unit.AtendimentoClinico;

/// <summary>
/// Testes unitários em xUnit para o gerador de PDF <see cref="QuestPdfAtendimentoClinicoGenerator"/>.
/// </summary>
public sealed class QuestPdfAtendimentoClinicoGeneratorXUnitTests
{
    /// <summary>
    /// Garante geração de documento PDF válido (cabeçalho mágico <c>%PDF-</c>) para uma ficha clínica completa.
    /// </summary>
    [Fact]
    public void GerarPdf_FichaCompleta_DeveRetornarDocumentoPdfValido()
    {
        var generator = new QuestPdfAtendimentoClinicoGenerator();
        var detalhe = new AtendimentoClinicoDetalheDto(
            Id: Guid.NewGuid(),
            AnimalId: Guid.NewGuid(),
            NomeAnimal: "Trovão",
            EspecieAnimal: EspecieAnimal.Equino,
            RacaAnimal: "Mangalarga Marchador",
            NomeProprietario: "Carlos Fazenda",
            VeterinarioId: Guid.NewGuid(),
            NomeVeterinario: "Dra. Marina Silva",
            CrmvVeterinario: "12345",
            UfCrmvVeterinario: "MG",
            DataAtendimentoUtc: new DateTime(2026, 12, 20, 14, 30, 0, DateTimeKind.Utc),
            DataCadastroUtc: new DateTime(2026, 12, 20, 14, 35, 0, DateTimeKind.Utc),
            QueixaPrincipal: "Cólica equina aguda iniciada há 3 horas.",
            HistoricoMedicoPregresso: "Mudança recente na dieta de concentrado.",
            FormaContencao: "Cabresto e brete de contenção.",
            Temperamento: Temperamento.Inseguro,
            NivelConsciencia: NivelConsciencia.Alerta,
            Postura: Postura.Quadrupedal,
            EstadoNutricional: EstadoNutricional.Regular,
            FrequenciaCardiacaBpm: 58,
            ClassificacaoFC: ClassificacaoFrequenciaCardiaca.Taquicardia,
            FrequenciaRespiratoriaMpm: 24,
            ClassificacaoFR: ClassificacaoFrequenciaRespiratoria.Taquipneia,
            TemperaturaCelsius: 38.4m,
            ClassificacaoTemp: ClassificacaoTemperatura.Normotermia,
            Hidratacao: "Desidratação leve (5%)",
            Mucosa: "Rósea congesta",
            GloboOcular: "Normal",
            Comportamento: "Inquieto, raspando o solo",
            TempoPreenchimentoCapilar: "2 segundos",
            Pulso: "Forte e regular",
            ExamesSistemas:
            [
                new ExameSistemaDto(
                    Guid.NewGuid(),
                    SistemaCorporal.Digestorio,
                    "Distensão leve de flanco direito",
                    "Hipomotilidade em quadrante ventral direito",
                    "Sensibilidade abdominal discreta",
                    "Timpanismo discreto"),
                new ExameSistemaDto(
                    Guid.NewGuid(),
                    SistemaCorporal.Cardiaco,
                    null,
                    "Bulhas normofonéticas sem sopros",
                    null,
                    null),
                new ExameSistemaDto(
                    Guid.NewGuid(),
                    SistemaCorporal.Reprodutor,
                    "Genitália externa íntegra",
                    null,
                    "Palpação retal sem alterações",
                    null)
            ],
            SuspeitaClinica: "Compactação de cólon maior.",
            ExamesComplementares: "Hemograma completo e dosagem de lactato sérico.",
            Prognostico: "Favorável com fluidoterapia e analgesia.",
            PrescricaoTratamentos: "1) Flunixin meglumine 1,1 mg/kg IV.\n2) Fluidoterapia Ringer Lactato 20L IV.");

        var pdfBytes = generator.GerarPdf(detalhe);

        Assert.NotNull(pdfBytes);
        Assert.True(pdfBytes.Length > 1000, "O PDF gerado deve possuir conteúdo substancial.");
        var cabecalho = Encoding.ASCII.GetString(pdfBytes, 0, 5);
        Assert.Equal("%PDF-", cabecalho);
    }

    /// <summary>
    /// Garante que fichas mínimas (somente queixa principal, sem campos opcionais ou exames por sistema) geram PDF sem erro.
    /// </summary>
    [Fact]
    public void GerarPdf_FichaMinima_DeveGerarSemExcecao()
    {
        var generator = new QuestPdfAtendimentoClinicoGenerator();
        var detalhe = new AtendimentoClinicoDetalheDto(
            Id: Guid.NewGuid(),
            AnimalId: Guid.NewGuid(),
            NomeAnimal: "Mimosa",
            EspecieAnimal: EspecieAnimal.Bovino,
            RacaAnimal: null,
            NomeProprietario: "João Produtor",
            VeterinarioId: Guid.NewGuid(),
            NomeVeterinario: "Dr. Pedro Campo",
            CrmvVeterinario: null,
            UfCrmvVeterinario: null,
            DataAtendimentoUtc: new DateTime(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc),
            DataCadastroUtc: new DateTime(2026, 12, 20, 9, 5, 0, DateTimeKind.Utc),
            QueixaPrincipal: "Avaliação de rotina no pasto.",
            HistoricoMedicoPregresso: null,
            FormaContencao: null,
            Temperamento: null,
            NivelConsciencia: null,
            Postura: null,
            EstadoNutricional: null,
            FrequenciaCardiacaBpm: null,
            ClassificacaoFC: null,
            FrequenciaRespiratoriaMpm: null,
            ClassificacaoFR: null,
            TemperaturaCelsius: null,
            ClassificacaoTemp: null,
            Hidratacao: null,
            Mucosa: null,
            GloboOcular: null,
            Comportamento: null,
            TempoPreenchimentoCapilar: null,
            Pulso: null,
            ExamesSistemas: [],
            SuspeitaClinica: null,
            ExamesComplementares: null,
            Prognostico: null,
            PrescricaoTratamentos: null);

        var pdfBytes = generator.GerarPdf(detalhe);

        Assert.NotNull(pdfBytes);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));
    }
}

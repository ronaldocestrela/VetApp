using System.Text;
using VetApp.Modules.AtendimentoClinico.Services;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.AtendimentoClinico;
using Xunit;

namespace VetApp.Tests.Unit.AtendimentoClinico;

/// <summary>
/// Testes unitários em xUnit para geração de PDFs de Receita, Laudo e Atestado com rubrica e QR Code via QuestPDF.
/// </summary>
public sealed class QuestPdfDocumentoClinicoGeneratorXUnitTests
{
    private static readonly byte[] Png1x1Valido =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0A, 0x49, 0x44, 0x41,
        0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00,
        0x05, 0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00,
        0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE,
        0x42, 0x60, 0x82
    ];

    private readonly QuestPdfDocumentoClinicoGenerator _generator = new();

    /// <summary>
    /// Garante que PDFs de Receita, Laudo e Atestado são gerados com cabeçalho binário <c>%PDF-</c>,
    /// tanto com rubrica PNG quanto sem rubrica.
    /// </summary>
    [Theory]
    [InlineData(TipoDocumentoClinico.Receita, true)]
    [InlineData(TipoDocumentoClinico.Laudo, true)]
    [InlineData(TipoDocumentoClinico.Atestado, false)]
    public void GerarPdf_DeveProduzirPdfValidoParaTodosOsTipos(TipoDocumentoClinico tipo, bool comRubrica)
    {
        var detalhe = CriarDetalhe(tipo);
        var bytes = _generator.GerarPdf(detalhe, comRubrica ? Png1x1Valido : null);

        Assert.NotNull(bytes);
        Assert.True(bytes.Length > 1000, "O PDF gerado deve conter conteúdo substancial.");
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
    }

    /// <summary>
    /// Garante que a Ficha Clínica existente também gera PDF válido ao receber a rubrica PNG do veterinário.
    /// </summary>
    [Fact]
    public void QuestPdfAtendimentoClinicoGenerator_ComRubricaPng_DeveGerarPdfValido()
    {
        var fichaGenerator = new QuestPdfAtendimentoClinicoGenerator();
        var atendimento = new AtendimentoClinicoDetalheDto(
            Id: Guid.NewGuid(),
            AnimalId: Guid.NewGuid(),
            NomeAnimal: "Trovão",
            EspecieAnimal: EspecieAnimal.Equino,
            RacaAnimal: "Mangalarga",
            NomeProprietario: "Fazenda Esperança",
            VeterinarioId: Guid.NewGuid(),
            NomeVeterinario: "Dra. Helena",
            CrmvVeterinario: "12345",
            UfCrmvVeterinario: "MG",
            DataAtendimentoUtc: DateTime.UtcNow,
            DataCadastroUtc: DateTime.UtcNow,
            QueixaPrincipal: "Avaliação de rotina.",
            HistoricoMedicoPregresso: null,
            FormaContencao: "Cabresto",
            Temperamento: null,
            NivelConsciencia: null,
            Postura: null,
            EstadoNutricional: null,
            TemperaturaCelsius: 37.8m,
            ClassificacaoTemp: ClassificacaoTemperatura.Normotermia,
            FrequenciaCardiacaBpm: 36,
            ClassificacaoFC: ClassificacaoFrequenciaCardiaca.Normocardia,
            FrequenciaRespiratoriaMpm: 14,
            ClassificacaoFR: ClassificacaoFrequenciaRespiratoria.Normopneia,
            Hidratacao: null,
            Mucosa: null,
            GloboOcular: null,
            Comportamento: null,
            TempoPreenchimentoCapilar: null,
            Pulso: null,
            SuspeitaClinica: "Animal saudável",
            ExamesComplementares: null,
            Prognostico: "Favorável",
            PrescricaoTratamentos: null,
            ExamesSistemas: []);

        var bytes = fichaGenerator.GerarPdf(atendimento, Png1x1Valido);

        Assert.NotNull(bytes);
        Assert.True(bytes.Length > 1000);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
    }

    private static DocumentoClinicoDetalheDto CriarDetalhe(TipoDocumentoClinico tipo) => new(
        Id: Guid.NewGuid(),
        AnimalId: Guid.NewGuid(),
        NomeAnimal: "Estrela",
        EspecieAnimal: EspecieAnimal.Bovino,
        RacaAnimal: "Nelore",
        NomeProprietario: "João Produtor",
        AtendimentoId: null,
        VeterinarioId: Guid.NewGuid(),
        NomeVeterinario: "Dr. Carlos Mendes",
        CrmvVeterinario: "98765",
        UfCrmvVeterinario: "GO",
        Tipo: tipo,
        CodigoVerificacao: "ABCD-EFGH-2345",
        DataEmissaoUtc: DateTimeOffset.UtcNow,
        Receita: tipo == TipoDocumentoClinico.Receita
            ? new ConteudoReceitaDto
            {
                Itens =
                [
                    new ItemPrescricaoReceitaDto
                    {
                        Medicamento = "Oxitetraciclina LA",
                        Dosagem = "20 mL",
                        ViaAdministracao = "Intramuscular",
                        Frequencia = "Dose única",
                        Duracao = "1 dia"
                    }
                ],
                OrientacoesGerais = "Respeitar carência de 28 dias para abate.",
                ValidadeDias = 30
            }
            : null,
        Laudo: tipo == TipoDocumentoClinico.Laudo
            ? new ConteudoLaudoDto
            {
                Titulo = "Laudo Clínico Ortopédico",
                HistoricoAchados = "Claudicação discreta em membro pélvico direito.",
                ExamesRealizados = "Palpação e teste de flexão.",
                ConclusaoTecnica = "Tendinite leve sem ruptura.",
                Recomendacoes = "Repouso em piquete plano por 15 dias."
            }
            : null,
        Atestado: tipo == TipoDocumentoClinico.Atestado
            ? new ConteudoAtestadoDto
            {
                Finalidade = "Atestado de Sanidade",
                TextoDeclaratorio = "Atesto para os devidos fins que o animal encontra-se apto e livre de sinais clínicos infectocontagiosos.",
                ValidadeAte = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30))
            }
            : null);
}

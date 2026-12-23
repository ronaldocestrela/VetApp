using System.Globalization;
using System.Reflection;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.QrCode;

namespace VetApp.Modules.AtendimentoClinico.Services;

/// <summary>
/// Implementação de <see cref="IAtendimentoClinicoPdfGenerator"/> utilizando <c>QuestPDF</c> (Community License)
/// com cabeçalho institucional (<c>logo.jpeg</c> embutido), seções clínicas estruturadas e bloco de assinatura/CRMV.
/// </summary>
public sealed class QuestPdfAtendimentoClinicoGenerator : IAtendimentoClinicoPdfGenerator
{
    private const string CorPrimaria = "#03173D";
    private const string CorSecundaria = "#1E3A5F";
    private const string CorFundoSuave = "#F4F6FA";
    private const string CorBorda = "#D6DCE8";
    private const string CorTexto = "#1F2937";
    private const string CorTextoSuave = "#4B5563";
    private const string NomeRecursoLogo = "VetApp.Modules.AtendimentoClinico.Assets.logo.jpeg";

    private static readonly Lazy<byte[]?> LogoBytesLazy = new(CarregarLogoEmbutido);

    static QuestPdfAtendimentoClinicoGenerator()
    {
        // Licença Community do QuestPDF conforme ADR-0009.
        QuestPDF.Settings.License = LicenseType.Community;
    }

    /// <inheritdoc />
    public byte[] GerarPdf(
        AtendimentoClinicoDetalheDto atendimento,
        byte[]? assinaturaRubricaPng = null,
        ResumoFinanceiroVisitaDto? resumoFinanceiro = null)
    {
        ArgumentNullException.ThrowIfNull(atendimento);

        var cultura = CultureInfo.GetCultureInfo("pt-BR");
        var dataAtendimentoTexto = atendimento.DataAtendimentoUtc.ToLocalTime().ToString("dd/MM/yyyy 'às' HH:mm", cultura);
        var logoBytes = LogoBytesLazy.Value;

        var documento = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.6f, Unit.Centimetre);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(9.5f).FontColor(CorTexto));

                page.Header().Column(header =>
                {
                    header.Spacing(8);
                    header.Item().Row(row =>
                    {
                        if (logoBytes is { Length: > 0 })
                        {
                            row.ConstantItem(52)
                                .Height(52)
                                .AlignMiddle()
                                .Image(logoBytes)
                                .FitArea();
                            row.ConstantItem(10);
                        }

                        row.RelativeItem().AlignMiddle().Column(col =>
                        {
                            col.Item().Text("VetPorte")
                                .FontSize(16)
                                .Bold()
                                .FontColor(CorPrimaria);

                            col.Item().Text("Ficha de Atendimento Clínico de Grandes Animais")
                                .FontSize(11)
                                .SemiBold()
                                .FontColor(CorSecundaria);

                            col.Item().Text($"Atendimento em {dataAtendimentoTexto} · Prontuário #{atendimento.Id.ToString()[..8].ToUpperInvariant()}")
                                .FontSize(8.5f)
                                .FontColor(CorTextoSuave);
                        });
                    });

                    header.Item().LineHorizontal(1.5f).LineColor(CorPrimaria);
                });

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Spacing(10);

                    // 1. Identificação do Animal, Proprietário e Veterinário
                    AdicionarSecao(col, "1. Identificação", secao =>
                    {
                        secao.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(1);
                                cols.RelativeColumn(1);
                            });

                            AdicionarCelulaCampo(table, "Animal", $"{atendimento.NomeAnimal} ({ObterRotuloEspecie(atendimento.EspecieAnimal)})");
                            AdicionarCelulaCampo(table, "Raça", string.IsNullOrWhiteSpace(atendimento.RacaAnimal) ? "Não informada" : atendimento.RacaAnimal);
                            AdicionarCelulaCampo(table, "Proprietário", atendimento.NomeProprietario);
                            AdicionarCelulaCampo(table, "Médico Veterinário", FormatarVeterinario(atendimento));
                        });
                    });

                    // 2. Anamnese Geral
                    AdicionarSecao(col, "2. Anamnese Geral", secao =>
                    {
                        AdicionarBlocoTexto(secao, "Queixa Principal", atendimento.QueixaPrincipal);
                        AdicionarBlocoTextoOpcional(secao, "Histórico Médico Pregresso", atendimento.HistoricoMedicoPregresso);
                        AdicionarBlocoTextoOpcional(secao, "Forma de Contenção", atendimento.FormaContencao);
                    });

                    // 3. Avaliação Geral
                    if (atendimento.Temperamento.HasValue
                        || atendimento.NivelConsciencia.HasValue
                        || atendimento.Postura.HasValue
                        || atendimento.EstadoNutricional.HasValue)
                    {
                        AdicionarSecao(col, "3. Avaliação Geral", secao =>
                        {
                            secao.Item().Table(table =>
                            {
                                table.ColumnsDefinition(cols =>
                                {
                                    cols.RelativeColumn(1);
                                    cols.RelativeColumn(1);
                                    cols.RelativeColumn(1);
                                    cols.RelativeColumn(1);
                                });

                                AdicionarCelulaCampo(table, "Temperamento", ObterRotuloTemperamento(atendimento.Temperamento));
                                AdicionarCelulaCampo(table, "Nível de Consciência", ObterRotuloConsciencia(atendimento.NivelConsciencia));
                                AdicionarCelulaCampo(table, "Postura", ObterRotuloPostura(atendimento.Postura));
                                AdicionarCelulaCampo(table, "Estado Nutricional", ObterRotuloEstadoNutricional(atendimento.EstadoNutricional));
                            });
                        });
                    }

                    // 4. Funções Vitais
                    var funcoesVitais = MontarParesFuncoesVitais(atendimento, cultura);
                    if (funcoesVitais.Count > 0)
                    {
                        AdicionarSecao(col, "4. Funções Vitais", secao =>
                        {
                            secao.Item().Table(table =>
                            {
                                table.ColumnsDefinition(cols =>
                                {
                                    cols.RelativeColumn(1);
                                    cols.RelativeColumn(1);
                                    cols.RelativeColumn(1);
                                });

                                foreach (var (rotulo, valor) in funcoesVitais)
                                {
                                    AdicionarCelulaCampo(table, rotulo, valor);
                                }

                                // Completa células finais da linha para manter grade alinhada.
                                var resto = funcoesVitais.Count % 3;
                                if (resto != 0)
                                {
                                    for (var i = 0; i < 3 - resto; i++)
                                    {
                                        table.Cell().Padding(3);
                                    }
                                }
                            });
                        });
                    }

                    // 5. Exame Físico por Sistemas (apenas sistemas preenchidos)
                    if (atendimento.ExamesSistemas.Count > 0)
                    {
                        AdicionarSecao(col, "5. Exame Físico por Sistemas", secao =>
                        {
                            secao.Spacing(6);
                            foreach (var exame in atendimento.ExamesSistemas)
                            {
                                secao.Item()
                                    .Border(0.75f)
                                    .BorderColor(CorBorda)
                                    .Background(CorFundoSuave)
                                    .Padding(6)
                                    .Column(exCol =>
                                    {
                                        exCol.Spacing(3);
                                        exCol.Item().Text(ObterRotuloSistema(exame.Sistema))
                                            .Bold()
                                            .FontSize(9.5f)
                                            .FontColor(CorPrimaria);

                                        AdicionarBlocoTextoOpcional(exCol, "Inspeção", exame.Inspecao);
                                        AdicionarBlocoTextoOpcional(exCol, "Ausculta", exame.Ausculta);
                                        AdicionarBlocoTextoOpcional(exCol, "Palpação", exame.Palpacao);
                                        AdicionarBlocoTextoOpcional(exCol, "Percussão", exame.Percussao);
                                    });
                            }
                        });
                    }

                    // 6. Conclusão e Prescrição
                    if (!string.IsNullOrWhiteSpace(atendimento.SuspeitaClinica)
                        || !string.IsNullOrWhiteSpace(atendimento.ExamesComplementares)
                        || !string.IsNullOrWhiteSpace(atendimento.Prognostico)
                        || !string.IsNullOrWhiteSpace(atendimento.PrescricaoTratamentos))
                    {
                        AdicionarSecao(col, "6. Conclusão e Prescrição", secao =>
                        {
                            AdicionarBlocoTextoOpcional(secao, "Suspeita Clínica", atendimento.SuspeitaClinica);
                            AdicionarBlocoTextoOpcional(secao, "Exames Complementares", atendimento.ExamesComplementares);
                            AdicionarBlocoTextoOpcional(secao, "Prognóstico", atendimento.Prognostico);

                            if (!string.IsNullOrWhiteSpace(atendimento.PrescricaoTratamentos))
                            {
                                secao.Item()
                                    .PaddingTop(4)
                                    .Border(1)
                                    .BorderColor(CorPrimaria)
                                    .Background(CorFundoSuave)
                                    .Padding(8)
                                    .Column(presc =>
                                    {
                                        presc.Spacing(3);
                                        presc.Item().Text("Prescrição / Tratamentos")
                                            .Bold()
                                            .FontColor(CorPrimaria);
                                        presc.Item().Text(atendimento.PrescricaoTratamentos);
                                    });
                            }
                        });
                    }

                    // 7. Resumo Financeiro da Visita + Pagamento via Pix (opcional)
                    if (resumoFinanceiro is { IncluirNoPdf: true })
                    {
                        AdicionarSecaoResumoFinanceiro(col, resumoFinanceiro, cultura);
                    }

                    // Bloco de Assinatura / CRMV do Veterinário (com rubrica visual quando cadastrada)
                    col.Item().PaddingTop(18).AlignCenter().Column(assinatura =>
                    {
                        assinatura.Spacing(3);

                        if (assinaturaRubricaPng is { Length: > 0 })
                        {
                            assinatura.Item()
                                .AlignCenter()
                                .MaxWidth(180)
                                .MaxHeight(64)
                                .Image(assinaturaRubricaPng)
                                .FitArea();
                        }

                        assinatura.Item().Width(240).LineHorizontal(0.8f).LineColor(CorTexto);
                        assinatura.Item().AlignCenter().Text(atendimento.NomeVeterinario).Bold().FontSize(9.5f);

                        if (!string.IsNullOrWhiteSpace(atendimento.CrmvVeterinario))
                        {
                            var uf = string.IsNullOrWhiteSpace(atendimento.UfCrmvVeterinario)
                                ? string.Empty
                                : $"/{atendimento.UfCrmvVeterinario}";
                            assinatura.Item().AlignCenter().Text($"CRMV {atendimento.CrmvVeterinario}{uf}")
                                .FontSize(8.5f)
                                .FontColor(CorTextoSuave);
                        }

                        assinatura.Item().AlignCenter().Text("Médico Veterinário Responsável")
                            .FontSize(8)
                            .FontColor(CorTextoSuave);
                    });
                });

                page.Footer().Column(footer =>
                {
                    footer.Item().LineHorizontal(0.5f).LineColor(CorBorda);
                    footer.Item().PaddingTop(4).Row(row =>
                    {
                        row.RelativeItem().Text($"Documento gerado pelo VetPorte em {DateTime.Now.ToString("dd/MM/yyyy HH:mm", cultura)}")
                            .FontSize(7.5f)
                            .FontColor(CorTextoSuave);

                        row.ConstantItem(90).AlignRight().Text(texto =>
                        {
                            texto.DefaultTextStyle(s => s.FontSize(7.5f).FontColor(CorTextoSuave));
                            texto.Span("Página ");
                            texto.CurrentPageNumber();
                            texto.Span(" de ");
                            texto.TotalPages();
                        });
                    });
                });
            });
        });

        return documento.GeneratePdf();
    }

    private static void AdicionarSecaoResumoFinanceiro(
        ColumnDescriptor col,
        ResumoFinanceiroVisitaDto resumo,
        CultureInfo cultura)
    {
        AdicionarSecao(col, "7. Resumo Financeiro da Visita", secao =>
        {
            secao.Item().Table(table =>
            {
                table.ColumnsDefinition(cols =>
                {
                    cols.RelativeColumn(3);
                    cols.RelativeColumn(1);
                });

                void LinhaItem(string rotulo, decimal valor, bool destaque = false)
                {
                    var cellDesc = table.Cell().BorderBottom(0.5f).BorderColor(CorBorda).PaddingVertical(4).PaddingHorizontal(4);
                    var cellVal = table.Cell().BorderBottom(0.5f).BorderColor(CorBorda).PaddingVertical(4).PaddingHorizontal(4).AlignRight();

                    if (destaque)
                    {
                        cellDesc.Text(rotulo).Bold().FontColor(CorPrimaria);
                        cellVal.Text(valor.ToString("C", cultura)).Bold().FontColor(CorPrimaria);
                    }
                    else
                    {
                        cellDesc.Text(rotulo);
                        cellVal.Text(valor.ToString("C", cultura));
                    }
                }

                LinhaItem("Honorários / Consulta Veterinária", resumo.ValorConsulta);
                LinhaItem("Medicações e Insumos", resumo.ValorMedicacoes);
                LinhaItem("Deslocamento", resumo.ValorDeslocamento);

                if (resumo.Desconto > 0m)
                {
                    LinhaItem("Desconto", -resumo.Desconto);
                }

                LinhaItem("Valor Total", resumo.ValorTotal, destaque: true);
            });

            if (!string.IsNullOrWhiteSpace(resumo.ObservacoesPagamento))
            {
                AdicionarBlocoTextoOpcional(secao, "Observações de Pagamento", resumo.ObservacoesPagamento);
            }

            if (resumo.DadosPix is { ChavePix.Length: > 0 } pix)
            {
                var qrSvg = !string.IsNullOrWhiteSpace(pix.PayloadCopiaECola)
                    ? QrCodeSvgGenerator.GerarSvg(pix.PayloadCopiaECola, CorPrimaria, "#FFFFFF")
                    : VetApp.Shared.Results.Result.Failure<string>(VetApp.Shared.Results.Error.None);

                secao.Item()
                    .PaddingTop(6)
                    .Border(1)
                    .BorderColor(CorBorda)
                    .Background(CorFundoSuave)
                    .Padding(8)
                    .Row(row =>
                    {
                        row.RelativeItem().Column(pixCol =>
                        {
                            pixCol.Spacing(3);
                            pixCol.Item().Text("Pagamento via Pix")
                                .Bold()
                                .FontColor(CorPrimaria);
                            pixCol.Item().Text($"Chave Pix: {pix.ChavePix}").FontSize(8.5f);
                            pixCol.Item().Text($"Beneficiário: {pix.NomeBeneficiarioPix}").FontSize(8.5f);

                            if (!string.IsNullOrWhiteSpace(pix.PayloadCopiaECola))
                            {
                                pixCol.Item().PaddingTop(3).Text("Pix Copia e Cola:")
                                    .SemiBold()
                                    .FontSize(7.5f)
                                    .FontColor(CorTextoSuave);
                                pixCol.Item().Text(pix.PayloadCopiaECola)
                                    .FontSize(6.5f)
                                    .FontColor(CorTextoSuave);
                            }
                        });

                        if (qrSvg.IsSuccess && !string.IsNullOrWhiteSpace(qrSvg.Value))
                        {
                            row.ConstantItem(10);
                            row.ConstantItem(84).AlignMiddle().AlignCenter().Column(qrCol =>
                            {
                                qrCol.Item().Width(80).Height(80).Svg(qrSvg.Value);
                                qrCol.Item().AlignCenter().Text("QR Code Pix")
                                    .FontSize(7)
                                    .FontColor(CorTextoSuave);
                            });
                        }
                    });
            }
        });
    }

    private static byte[]? CarregarLogoEmbutido()
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(NomeRecursoLogo);
        if (stream is null)
        {
            return null;
        }

        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    private static void AdicionarSecao(ColumnDescriptor parent, string titulo, Action<ColumnDescriptor> conteudo)
    {
        parent.Item().Column(col =>
        {
            col.Spacing(4);
            col.Item()
                .Background(CorPrimaria)
                .PaddingVertical(4)
                .PaddingHorizontal(7)
                .Text(titulo)
                .Bold()
                .FontSize(9.5f)
                .FontColor(Colors.White);

            col.Item()
                .Border(0.75f)
                .BorderColor(CorBorda)
                .Padding(7)
                .Column(inner =>
                {
                    inner.Spacing(4);
                    conteudo(inner);
                });
        });
    }

    private static void AdicionarCelulaCampo(TableDescriptor table, string rotulo, string valor)
    {
        table.Cell().Padding(3).Column(c =>
        {
            c.Item().Text(rotulo).FontSize(7.5f).Bold().FontColor(CorTextoSuave);
            c.Item().Text(valor).FontSize(9f).FontColor(CorTexto);
        });
    }

    private static void AdicionarBlocoTexto(ColumnDescriptor col, string rotulo, string valor)
    {
        col.Item().Column(c =>
        {
            c.Item().Text(rotulo).FontSize(8f).Bold().FontColor(CorSecundaria);
            c.Item().Text(valor).FontSize(9.2f);
        });
    }

    private static void AdicionarBlocoTextoOpcional(ColumnDescriptor col, string rotulo, string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return;
        }

        AdicionarBlocoTexto(col, rotulo, valor);
    }

    private static List<(string Rotulo, string Valor)> MontarParesFuncoesVitais(
        AtendimentoClinicoDetalheDto atendimento,
        CultureInfo cultura)
    {
        var pares = new List<(string, string)>();

        if (atendimento.FrequenciaCardiacaBpm.HasValue || atendimento.ClassificacaoFC.HasValue)
        {
            var valor = atendimento.FrequenciaCardiacaBpm.HasValue
                ? $"{atendimento.FrequenciaCardiacaBpm.Value} bpm"
                : string.Empty;
            if (atendimento.ClassificacaoFC.HasValue)
            {
                valor = string.IsNullOrEmpty(valor)
                    ? ObterRotuloFC(atendimento.ClassificacaoFC.Value)
                    : $"{valor} ({ObterRotuloFC(atendimento.ClassificacaoFC.Value)})";
            }

            pares.Add(("Freq. Cardíaca", valor));
        }

        if (atendimento.FrequenciaRespiratoriaMpm.HasValue || atendimento.ClassificacaoFR.HasValue)
        {
            var valor = atendimento.FrequenciaRespiratoriaMpm.HasValue
                ? $"{atendimento.FrequenciaRespiratoriaMpm.Value} mpm"
                : string.Empty;
            if (atendimento.ClassificacaoFR.HasValue)
            {
                valor = string.IsNullOrEmpty(valor)
                    ? ObterRotuloFR(atendimento.ClassificacaoFR.Value)
                    : $"{valor} ({ObterRotuloFR(atendimento.ClassificacaoFR.Value)})";
            }

            pares.Add(("Freq. Respiratória", valor));
        }

        if (atendimento.TemperaturaCelsius.HasValue || atendimento.ClassificacaoTemp.HasValue)
        {
            var valor = atendimento.TemperaturaCelsius.HasValue
                ? $"{atendimento.TemperaturaCelsius.Value.ToString("0.0", cultura)} °C"
                : string.Empty;
            if (atendimento.ClassificacaoTemp.HasValue)
            {
                valor = string.IsNullOrEmpty(valor)
                    ? ObterRotuloTemp(atendimento.ClassificacaoTemp.Value)
                    : $"{valor} ({ObterRotuloTemp(atendimento.ClassificacaoTemp.Value)})";
            }

            pares.Add(("Temperatura", valor));
        }

        if (!string.IsNullOrWhiteSpace(atendimento.Hidratacao))
        {
            pares.Add(("Hidratação", atendimento.Hidratacao));
        }

        if (!string.IsNullOrWhiteSpace(atendimento.Mucosa))
        {
            pares.Add(("Mucosa", atendimento.Mucosa));
        }

        if (!string.IsNullOrWhiteSpace(atendimento.GloboOcular))
        {
            pares.Add(("Globo Ocular", atendimento.GloboOcular));
        }

        if (!string.IsNullOrWhiteSpace(atendimento.Comportamento))
        {
            pares.Add(("Comportamento", atendimento.Comportamento));
        }

        if (!string.IsNullOrWhiteSpace(atendimento.TempoPreenchimentoCapilar))
        {
            pares.Add(("TPC", atendimento.TempoPreenchimentoCapilar));
        }

        if (!string.IsNullOrWhiteSpace(atendimento.Pulso))
        {
            pares.Add(("Pulso", atendimento.Pulso));
        }

        return pares;
    }

    private static string FormatarVeterinario(AtendimentoClinicoDetalheDto atendimento)
    {
        if (string.IsNullOrWhiteSpace(atendimento.CrmvVeterinario))
        {
            return atendimento.NomeVeterinario;
        }

        var uf = string.IsNullOrWhiteSpace(atendimento.UfCrmvVeterinario)
            ? string.Empty
            : $"/{atendimento.UfCrmvVeterinario}";

        return $"{atendimento.NomeVeterinario} (CRMV {atendimento.CrmvVeterinario}{uf})";
    }

    private static string ObterRotuloEspecie(EspecieAnimal especie) => especie switch
    {
        EspecieAnimal.Bovino => "Bovino",
        EspecieAnimal.Equino => "Equino",
        EspecieAnimal.Caprino => "Caprino",
        _ => "Outro"
    };

    private static string ObterRotuloTemperamento(Temperamento? valor) => valor switch
    {
        Temperamento.Docil => "Dócil",
        Temperamento.Agressivo => "Agressivo",
        Temperamento.Inseguro => "Inseguro",
        _ => "Não informado"
    };

    private static string ObterRotuloConsciencia(NivelConsciencia? valor) => valor switch
    {
        NivelConsciencia.Apatico => "Apático",
        NivelConsciencia.Alerta => "Alerta",
        NivelConsciencia.Excitado => "Excitado",
        NivelConsciencia.Coma => "Coma",
        _ => "Não informado"
    };

    private static string ObterRotuloPostura(Postura? valor) => valor switch
    {
        Postura.Quadrupedal => "Quadrupedal",
        Postura.Decubito => "Decúbito",
        Postura.Anormal => "Anormal",
        _ => "Não informado"
    };

    private static string ObterRotuloEstadoNutricional(EstadoNutricional? valor) => valor switch
    {
        EstadoNutricional.Caquetico => "Caquético",
        EstadoNutricional.Magro => "Magro",
        EstadoNutricional.Regular => "Regular",
        EstadoNutricional.Gordo => "Gordo",
        _ => "Não informado"
    };

    private static string ObterRotuloFC(ClassificacaoFrequenciaCardiaca valor) => valor switch
    {
        ClassificacaoFrequenciaCardiaca.Bradicardia => "Bradicardia",
        ClassificacaoFrequenciaCardiaca.Normocardia => "Normocardia",
        ClassificacaoFrequenciaCardiaca.Taquicardia => "Taquicardia",
        _ => valor.ToString()
    };

    private static string ObterRotuloFR(ClassificacaoFrequenciaRespiratoria valor) => valor switch
    {
        ClassificacaoFrequenciaRespiratoria.Bradipneia => "Bradipneia",
        ClassificacaoFrequenciaRespiratoria.Normopneia => "Normopneia",
        ClassificacaoFrequenciaRespiratoria.Taquipneia => "Taquipneia",
        _ => valor.ToString()
    };

    private static string ObterRotuloTemp(ClassificacaoTemperatura valor) => valor switch
    {
        ClassificacaoTemperatura.Hipotermia => "Hipotermia",
        ClassificacaoTemperatura.Normotermia => "Normotermia",
        ClassificacaoTemperatura.Hipertermia => "Hipertermia",
        _ => valor.ToString()
    };

    private static string ObterRotuloSistema(SistemaCorporal sistema) => sistema switch
    {
        SistemaCorporal.Respiratorio => "Sistema Respiratório",
        SistemaCorporal.Cardiaco => "Sistema Cardíaco",
        SistemaCorporal.Digestorio => "Sistema Digestório",
        SistemaCorporal.GenitoUrinario => "Sistema Gênito-urinário",
        SistemaCorporal.Locomotor => "Sistema Locomotor",
        SistemaCorporal.Neurologico => "Sistema Neurológico",
        SistemaCorporal.Reprodutor => "Sistema Reprodutor",
        _ => sistema.ToString()
    };
}

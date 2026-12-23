using System.Globalization;
using System.Reflection;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.QrCode;

namespace VetApp.Modules.AtendimentoClinico.Services;

/// <summary>
/// Implementação de <see cref="IDocumentoClinicoPdfGenerator"/> utilizando <c>QuestPDF</c> (Community License)
/// para emissão de Receitas, Laudos e Atestados com rubrica visual do veterinário e QR Code de verificação.
/// </summary>
public sealed class QuestPdfDocumentoClinicoGenerator : IDocumentoClinicoPdfGenerator
{
    private const string CorPrimaria = "#03173D";
    private const string CorSecundaria = "#1E3A5F";
    private const string CorFundoSuave = "#F4F6FA";
    private const string CorBorda = "#D6DCE8";
    private const string CorTexto = "#1F2937";
    private const string CorTextoSuave = "#4B5563";
    private const string NomeRecursoLogo = "VetApp.Modules.AtendimentoClinico.Assets.logo.jpeg";

    private static readonly Lazy<byte[]?> LogoBytesLazy = new(CarregarLogoEmbutido);

    static QuestPdfDocumentoClinicoGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    /// <inheritdoc />
    public byte[] GerarPdf(DocumentoClinicoDetalheDto documento, byte[]? assinaturaRubricaPng = null)
    {
        ArgumentNullException.ThrowIfNull(documento);

        var cultura = CultureInfo.GetCultureInfo("pt-BR");
        var dataUtcTexto = documento.DataEmissaoUtc.ToUniversalTime().ToString("dd/MM/yyyy 'às' HH:mm 'UTC'", cultura);
        var logoBytes = LogoBytesLazy.Value;
        var tituloDocumento = ObterTituloDocumento(documento.Tipo);

        // Gera QR Code SVG offline contendo o caminho de verificação pública do documento.
        var qrResult = QrCodeSvgGenerator.GerarSvg($"/verificar/{documento.CodigoVerificacao}", CorPrimaria, "#FFFFFF");
        var qrSvg = qrResult.IsSuccess ? qrResult.Value : null;

        var pdf = Document.Create(container =>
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

                            col.Item().Text(tituloDocumento)
                                .FontSize(11.5f)
                                .SemiBold()
                                .FontColor(CorSecundaria);

                            col.Item().Text($"Emitido em {dataUtcTexto} · Código {documento.CodigoVerificacao}")
                                .FontSize(8.5f)
                                .FontColor(CorTextoSuave);
                        });
                    });

                    header.Item().LineHorizontal(1.5f).LineColor(CorPrimaria);
                });

                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Spacing(12);

                    // 1. Identificação do Animal e Proprietário
                    AdicionarSecao(col, "Identificação do Paciente e Proprietário", secao =>
                    {
                        secao.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(1);
                                cols.RelativeColumn(1);
                            });

                            AdicionarCelulaCampo(table, "Animal", $"{documento.NomeAnimal} ({ObterRotuloEspecie(documento.EspecieAnimal)})");
                            AdicionarCelulaCampo(table, "Raça", string.IsNullOrWhiteSpace(documento.RacaAnimal) ? "Não informada" : documento.RacaAnimal);
                            AdicionarCelulaCampo(table, "Proprietário", documento.NomeProprietario);
                            AdicionarCelulaCampo(table, "Médico Veterinário", FormatarVeterinario(documento));
                        });
                    });

                    // 2. Corpo específico conforme o tipo de documento
                    switch (documento.Tipo)
                    {
                        case TipoDocumentoClinico.Receita:
                            RenderizarReceita(col, documento.Receita);
                            break;
                        case TipoDocumentoClinico.Laudo:
                            RenderizarLaudo(col, documento.Laudo);
                            break;
                        case TipoDocumentoClinico.Atestado:
                            RenderizarAtestado(col, documento.Atestado, cultura);
                            break;
                    }

                    // 3. Assinatura visual (rubrica) + Identificação profissional + Verificação QR Code
                    col.Item().PaddingTop(14).Row(row =>
                    {
                        row.RelativeItem(3).AlignMiddle().AlignCenter().Column(assinatura =>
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
                            else
                            {
                                assinatura.Item().Height(28);
                            }

                            assinatura.Item().Width(230).LineHorizontal(0.8f).LineColor(CorTexto);
                            assinatura.Item().AlignCenter().Text(documento.NomeVeterinario).Bold().FontSize(9.5f);

                            if (!string.IsNullOrWhiteSpace(documento.CrmvVeterinario))
                            {
                                var uf = string.IsNullOrWhiteSpace(documento.UfCrmvVeterinario)
                                    ? string.Empty
                                    : $"/{documento.UfCrmvVeterinario}";
                                assinatura.Item().AlignCenter().Text($"CRMV {documento.CrmvVeterinario}{uf}")
                                    .FontSize(8.5f)
                                    .FontColor(CorTextoSuave);
                            }

                            assinatura.Item().AlignCenter().Text($"Emitido em {dataUtcTexto}")
                                .FontSize(7.5f)
                                .FontColor(CorTextoSuave);
                        });

                        row.ConstantItem(12);

                        row.RelativeItem(2)
                            .Border(0.75f)
                            .BorderColor(CorBorda)
                            .Background(CorFundoSuave)
                            .Padding(8)
                            .Column(verif =>
                            {
                                verif.Spacing(4);
                                verif.Item().AlignCenter().Text("Verificação de Autenticidade")
                                    .FontSize(8)
                                    .Bold()
                                    .FontColor(CorPrimaria);

                                if (!string.IsNullOrWhiteSpace(qrSvg))
                                {
                                    verif.Item().AlignCenter().Width(74).Height(74).Svg(qrSvg);
                                }

                                verif.Item().AlignCenter().Text(documento.CodigoVerificacao)
                                    .FontSize(8.5f)
                                    .Bold()
                                    .FontColor(CorSecundaria);

                                verif.Item().AlignCenter().Text("Consulte em /verificar/" + documento.CodigoVerificacao)
                                    .FontSize(7)
                                    .FontColor(CorTextoSuave);
                            });
                    });
                });

                page.Footer().Column(footer =>
                {
                    footer.Item().LineHorizontal(0.5f).LineColor(CorBorda);
                    footer.Item().PaddingTop(4).Row(row =>
                    {
                        row.RelativeItem().Text($"VetPorte · Documento {documento.CodigoVerificacao} · Emitido em {dataUtcTexto}")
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

        return pdf.GeneratePdf();
    }

    private static void RenderizarReceita(ColumnDescriptor col, ConteudoReceitaDto? receita)
    {
        if (receita is null)
        {
            return;
        }

        AdicionarSecao(col, "Prescrição Medicamentosa", secao =>
        {
            for (var i = 0; i < receita.Itens.Count; i++)
            {
                var item = receita.Itens[i];
                var numero = i + 1;

                secao.Item()
                    .Border(0.6f)
                    .BorderColor(CorBorda)
                    .Background(CorFundoSuave)
                    .Padding(8)
                    .Column(card =>
                    {
                        card.Spacing(3);
                        card.Item().Text($"{numero}. {item.Medicamento}")
                            .Bold()
                            .FontSize(10)
                            .FontColor(CorPrimaria);

                        var detalhes = new List<string> { $"Dosagem: {item.Dosagem}" };
                        if (!string.IsNullOrWhiteSpace(item.ViaAdministracao))
                        {
                            detalhes.Add($"Via: {item.ViaAdministracao}");
                        }

                        if (!string.IsNullOrWhiteSpace(item.Frequencia))
                        {
                            detalhes.Add($"Frequência: {item.Frequencia}");
                        }

                        if (!string.IsNullOrWhiteSpace(item.Duracao))
                        {
                            detalhes.Add($"Duração: {item.Duracao}");
                        }

                        card.Item().Text(string.Join("  ·  ", detalhes)).FontSize(9);

                        if (!string.IsNullOrWhiteSpace(item.Observacoes))
                        {
                            card.Item().Text($"Obs.: {item.Observacoes}")
                                .FontSize(8.5f)
                                .FontColor(CorTextoSuave);
                        }
                    });
            }

            if (!string.IsNullOrWhiteSpace(receita.OrientacoesGerais))
            {
                AdicionarBlocoTexto(secao, "Orientações Gerais", receita.OrientacoesGerais);
            }

            if (receita.ValidadeDias.HasValue)
            {
                secao.Item().Text($"Validade desta receita: {receita.ValidadeDias.Value} dia(s) a partir da data de emissão.")
                    .FontSize(8.5f)
                    .Italic()
                    .FontColor(CorTextoSuave);
            }
        });
    }

    private static void RenderizarLaudo(ColumnDescriptor col, ConteudoLaudoDto? laudo)
    {
        if (laudo is null)
        {
            return;
        }

        AdicionarSecao(col, laudo.Titulo, secao =>
        {
            AdicionarBlocoTexto(secao, "Histórico e Achados Clínicos", laudo.HistoricoAchados);

            if (!string.IsNullOrWhiteSpace(laudo.ExamesRealizados))
            {
                AdicionarBlocoTexto(secao, "Exames Complementares Realizados", laudo.ExamesRealizados);
            }

            AdicionarBlocoTexto(secao, "Conclusão Técnica", laudo.ConclusaoTecnica);

            if (!string.IsNullOrWhiteSpace(laudo.Recomendacoes))
            {
                AdicionarBlocoTexto(secao, "Recomendações e Conduta", laudo.Recomendacoes);
            }
        });
    }

    private static void RenderizarAtestado(ColumnDescriptor col, ConteudoAtestadoDto? atestado, CultureInfo cultura)
    {
        if (atestado is null)
        {
            return;
        }

        AdicionarSecao(col, atestado.Finalidade, secao =>
        {
            secao.Item()
                .Border(0.6f)
                .BorderColor(CorBorda)
                .Background(CorFundoSuave)
                .Padding(12)
                .Text(atestado.TextoDeclaratorio)
                .FontSize(10)
                .LineHeight(1.35f);

            if (atestado.ValidadeAte.HasValue)
            {
                secao.Item().Text($"Atestado válido até: {atestado.ValidadeAte.Value.ToString("dd/MM/yyyy", cultura)}.")
                    .FontSize(9)
                    .SemiBold()
                    .FontColor(CorSecundaria);
            }

            if (!string.IsNullOrWhiteSpace(atestado.Observacoes))
            {
                AdicionarBlocoTexto(secao, "Observações Adicionais", atestado.Observacoes);
            }
        });
    }

    private static void AdicionarSecao(ColumnDescriptor parent, string titulo, Action<ColumnDescriptor> conteudo)
    {
        parent.Item().Column(col =>
        {
            col.Spacing(6);
            col.Item()
                .Background(CorPrimaria)
                .PaddingVertical(4)
                .PaddingHorizontal(8)
                .Text(titulo)
                .Bold()
                .FontSize(10)
                .FontColor(Colors.White);

            conteudo(col);
        });
    }

    private static void AdicionarCelulaCampo(TableDescriptor table, string rotulo, string valor)
    {
        table.Cell()
            .BorderBottom(0.5f)
            .BorderColor(CorBorda)
            .PaddingVertical(4)
            .PaddingHorizontal(6)
            .Column(c =>
            {
                c.Item().Text(rotulo).FontSize(7.5f).FontColor(CorTextoSuave);
                c.Item().Text(valor).SemiBold().FontSize(9.5f);
            });
    }

    private static void AdicionarBlocoTexto(ColumnDescriptor parent, string rotulo, string texto)
    {
        parent.Item().Column(c =>
        {
            c.Spacing(2);
            c.Item().Text(rotulo).Bold().FontSize(9).FontColor(CorSecundaria);
            c.Item().Text(texto).FontSize(9.5f).LineHeight(1.25f);
        });
    }

    private static string ObterTituloDocumento(TipoDocumentoClinico tipo) => tipo switch
    {
        TipoDocumentoClinico.Receita => "Receituário Veterinário",
        TipoDocumentoClinico.Laudo => "Laudo Clínico Veterinário",
        TipoDocumentoClinico.Atestado => "Atestado Veterinário",
        _ => "Documento Clínico Veterinário"
    };

    private static string ObterRotuloEspecie(EspecieAnimal especie) => especie switch
    {
        EspecieAnimal.Bovino => "Bovino",
        EspecieAnimal.Equino => "Equino",
        EspecieAnimal.Caprino => "Caprino",
        _ => "Outro"
    };

    private static string FormatarVeterinario(DocumentoClinicoDetalheDto documento)
    {
        if (string.IsNullOrWhiteSpace(documento.CrmvVeterinario))
        {
            return documento.NomeVeterinario;
        }

        var uf = string.IsNullOrWhiteSpace(documento.UfCrmvVeterinario)
            ? string.Empty
            : $"/{documento.UfCrmvVeterinario}";
        return $"{documento.NomeVeterinario} (CRMV {documento.CrmvVeterinario}{uf})";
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
}

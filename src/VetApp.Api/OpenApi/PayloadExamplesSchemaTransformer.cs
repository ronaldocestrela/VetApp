using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using VetApp.Shared.Contracts.Acesso;
using VetApp.Shared.Contracts.Agenda;
using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.Contracts.Identidade;
using VetApp.Shared.Contracts.Manejo;
using VetApp.Shared.Contracts.Reproducao;
using VetApp.Shared.Contracts.Sistema;
using VetApp.Shared.Contracts.Vacinacao;

namespace VetApp.Api.OpenApi;

/// <summary>
/// Transformador de schemas OpenAPI responsável por anexar exemplos realistas de payload
/// aos contratos de requisição e resposta exibidos na interface do Scalar.
/// </summary>
public sealed class PayloadExamplesSchemaTransformer : IOpenApiSchemaTransformer
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private static readonly Guid ExemploUsuarioId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ExemploVeterinarioId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid ExemploAnimalId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid ExemploRegistroId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid ExemploAtendimentoId = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly Guid ExemploExameSistemaId = Guid.Parse("66666666-6666-6666-6666-666666666666");
    private static readonly DateTime ExemploDataUtc = new(2026, 6, 15, 14, 30, 0, DateTimeKind.Utc);
    private static readonly DateTimeOffset ExemploDataOffsetUtc = new(2026, 6, 15, 14, 30, 0, TimeSpan.Zero);

    private static readonly IReadOnlyDictionary<Type, Func<object>> ExemplosPorTipo =
        new Dictionary<Type, Func<object>>
        {
            [typeof(RegistrarProprietarioRequest)] = () => new RegistrarProprietarioRequest
            {
                NomeCompleto = "João da Silva",
                Email = "joao.silva@exemplo.com",
                Telefone = "(31) 99999-0001",
                Senha = "SenhaExemplo123",
                NomePropriedade = "Fazenda Boa Vista",
                EnderecoPropriedade = "Estrada Rural Km 12",
                Cidade = "Uberaba",
                Estado = "MG"
            },
            [typeof(RegistrarVeterinarioRequest)] = () => new RegistrarVeterinarioRequest
            {
                NomeCompleto = "Dra. Maria Oliveira",
                Email = "maria.vet@exemplo.com",
                Telefone = "(31) 98888-0002",
                Senha = "SenhaExemplo123",
                Crmv = "12345",
                UfCrmv = "MG"
            },
            [typeof(LoginRequest)] = () => new LoginRequest
            {
                Email = "maria.vet@exemplo.com",
                Senha = "SenhaExemplo123"
            },
            [typeof(AuthResponseDto)] = () => new AuthResponseDto(
                AccessToken: "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.exemplo-payload.assinatura",
                ExpiraEmUtc: ExemploDataOffsetUtc.AddHours(2),
                Usuario: new UsuarioResumoDto(
                    Id: ExemploVeterinarioId,
                    NomeCompleto: "Dra. Maria Oliveira",
                    Email: "maria.vet@exemplo.com",
                    TipoPerfil: TipoPerfilUsuario.Veterinario,
                    Role: VetAppRoles.Veterinario,
                    Crmv: "12345",
                    UfCrmv: "MG")),
            [typeof(UsuarioMeDto)] = () => new UsuarioMeDto(
                Id: ExemploUsuarioId,
                NomeCompleto: "João da Silva",
                Email: "joao.silva@exemplo.com",
                Telefone: "(31) 99999-0001",
                TipoPerfil: TipoPerfilUsuario.Proprietario,
                Role: VetAppRoles.Proprietario,
                Ativo: true,
                DataCriacaoUtc: ExemploDataOffsetUtc,
                Proprietario: new ProprietarioPerfilDto(
                    NomePropriedade: "Fazenda Boa Vista",
                    EnderecoPropriedade: "Estrada Rural Km 12",
                    Cidade: "Uberaba",
                    Estado: "MG")),
            [typeof(ApiHealthResponse)] = () => new ApiHealthResponse(
                Status: "Healthy",
                Aplicacao: "VetApp.Api",
                TimestampUtc: ExemploDataOffsetUtc),
            [typeof(VeterinarioAssinaturaStatusDto)] = () => new VeterinarioAssinaturaStatusDto(
                PossuiAssinaturaVisual: true,
                TamanhoBytes: 18432,
                ContentType: "image/png"),
            [typeof(AtualizarDadosPixVeterinarioRequest)] = () => new AtualizarDadosPixVeterinarioRequest
            {
                ChavePix = "maria.vet@exemplo.com",
                NomeBeneficiarioPix = "Dra. Maria Oliveira",
                CidadePix = "Uberaba"
            },
            [typeof(VeterinarioPerfilDto)] = () => new VeterinarioPerfilDto(
                Crmv: "12345",
                UfCrmv: "MG",
                PossuiAssinaturaVisual: true,
                ChavePix: "maria.vet@exemplo.com",
                NomeBeneficiarioPix: "Dra. Maria Oliveira",
                CidadePix: "Uberaba"),
            [typeof(CriarLancamentoCustoRequest)] = () => new CriarLancamentoCustoRequest
            {
                AnimalId = ExemploAnimalId,
                Categoria = CategoriaCusto.Medicamento,
                Descricao = "Antibiótico injetável 50 mL",
                Valor = 185.50m,
                DataLancamento = new DateOnly(2026, 6, 15),
                RatearPorLote = false
            },
            [typeof(AtualizarLancamentoCustoRequest)] = () => new AtualizarLancamentoCustoRequest
            {
                AnimalId = ExemploAnimalId,
                Categoria = CategoriaCusto.Medicamento,
                Descricao = "Antibiótico injetável 50 mL (revisado)",
                Valor = 190.00m,
                DataLancamento = new DateOnly(2026, 6, 15),
                RatearPorLote = false
            },
            [typeof(LancamentoCustoDto)] = () => new LancamentoCustoDto(
                Id: ExemploRegistroId,
                ProprietarioId: ExemploUsuarioId,
                AnimalId: ExemploAnimalId,
                LoteId: null,
                AtendimentoId: null,
                Categoria: CategoriaCusto.Medicamento,
                Descricao: "Antibiótico injetável 50 mL",
                Valor: 185.50m,
                DataLancamento: new DateOnly(2026, 6, 15),
                RatearPorLote: false,
                ValorRateadoPorCabeca: null,
                TotalAnimaisNoLote: null,
                RegistradoPorUserId: ExemploUsuarioId,
                DataCriacaoUtc: ExemploDataOffsetUtc),
            [typeof(CustoAnimalResumoDto)] = () => new CustoAnimalResumoDto(
                AnimalId: ExemploAnimalId,
                NomeAnimal: "Égua Aurora",
                TotalCustosDiretos: 185.50m,
                TotalCustosRateadosLote: 120.00m,
                CustoTotal: 305.50m,
                PorCategoria: [new CustoPorCategoriaDto(CategoriaCusto.Medicamento, 185.50m, 1)],
                LancamentosDiretos: []),
            [typeof(ResumoPropriedadeFinanceiroDto)] = () => new ResumoPropriedadeFinanceiroDto(
                DataInicio: new DateOnly(2026, 6, 1),
                DataFim: new DateOnly(2026, 6, 30),
                TotalGeral: 1250.00m,
                QuantidadeLancamentos: 4,
                PorCategoria: [new CustoPorCategoriaDto(CategoriaCusto.RacaoAlimentacao, 1250.00m, 4)],
                Lancamentos: []),
            [typeof(SalvarResumoFinanceiroVisitaRequest)] = () => new SalvarResumoFinanceiroVisitaRequest
            {
                ValorConsulta = 350.00m,
                ValorMedicacoes = 120.00m,
                ValorDeslocamento = 80.00m,
                Desconto = 20.00m,
                ObservacoesPagamento = "Pagamento via Pix na entrega do laudo.",
                IncluirNoPdf = true
            },
            [typeof(ResumoFinanceiroVisitaDto)] = () => new ResumoFinanceiroVisitaDto(
                Id: ExemploRegistroId,
                AtendimentoId: ExemploAtendimentoId,
                VeterinarioId: ExemploVeterinarioId,
                ValorConsulta: 350.00m,
                ValorMedicacoes: 120.00m,
                ValorDeslocamento: 80.00m,
                Desconto: 20.00m,
                ValorTotal: 530.00m,
                ObservacoesPagamento: "Pagamento via Pix na entrega do laudo.",
                IncluirNoPdf: true,
                DadosPix: new DadosPixVeterinarioDto("maria.vet@exemplo.com", "Dra. Maria Oliveira", "Uberaba", "000201...")),
            [typeof(CriarAgendamentoVisitaRequest)] = () => new CriarAgendamentoVisitaRequest
            {
                ProprietarioId = ExemploUsuarioId,
                AnimalId = ExemploAnimalId,
                Titulo = "Retorno pós-operatório",
                Descricao = "Avaliar cicatrização e retirar pontos.",
                LocalPropriedade = "Fazenda Boa Vista",
                InicioUtc = ExemploDataUtc,
                FimUtc = ExemploDataUtc.AddHours(1)
            },
            [typeof(AtualizarAgendamentoVisitaRequest)] = () => new AtualizarAgendamentoVisitaRequest
            {
                AnimalId = ExemploAnimalId,
                Titulo = "Retorno pós-operatório (reagendado)",
                Descricao = "Avaliar cicatrização e retirar pontos.",
                LocalPropriedade = "Fazenda Boa Vista",
                InicioUtc = ExemploDataUtc.AddDays(1),
                FimUtc = ExemploDataUtc.AddDays(1).AddHours(1)
            },
            [typeof(AtualizarStatusVisitaRequest)] = () => new AtualizarStatusVisitaRequest
            {
                Status = StatusVisita.Confirmada
            },
            [typeof(AgendamentoVisitaDto)] = () => new AgendamentoVisitaDto(
                Id: ExemploRegistroId,
                VeterinarioId: ExemploVeterinarioId,
                NomeVeterinario: "Dra. Maria Oliveira",
                ProprietarioId: ExemploUsuarioId,
                NomeProprietario: "João da Silva",
                AnimalId: ExemploAnimalId,
                NomeAnimal: "Égua Aurora",
                Titulo: "Retorno pós-operatório",
                Descricao: "Avaliar cicatrização e retirar pontos.",
                LocalPropriedade: "Fazenda Boa Vista",
                InicioUtc: ExemploDataUtc,
                FimUtc: ExemploDataUtc.AddHours(1),
                Status: StatusVisita.Agendada,
                GoogleEventId: null,
                DataCriacaoUtc: ExemploDataOffsetUtc),
            [typeof(StatusIntegracaoGoogleDto)] = () => new StatusIntegracaoGoogleDto(
                GoogleOAuthConfigurado: true,
                Conectado: false),
            [typeof(GoogleConectarResponseDto)] = () => new GoogleConectarResponseDto(
                AuthorizationUrl: "https://accounts.google.com/o/oauth2/v2/auth?client_id=exemplo"),
            [typeof(CriarIdentificadorAnimalRequest)] = () => new CriarIdentificadorAnimalRequest(
                Tipo: TipoIdentificadorFisico.ChipRfid,
                Codigo: "982000123456789"),
            [typeof(IdentificadorAnimalDto)] = () => new IdentificadorAnimalDto(
                Id: ExemploRegistroId,
                AnimalId: ExemploAnimalId,
                Tipo: TipoIdentificadorFisico.ChipRfid,
                Codigo: "982000123456789",
                Ativo: true,
                DataVinculoUtc: ExemploDataUtc),
            [typeof(BuscaAnimalPorIdentificadorDto)] = () => new BuscaAnimalPorIdentificadorDto(
                AnimalId: ExemploAnimalId,
                NomeAnimal: "Égua Aurora",
                Especie: EspecieAnimal.Equino,
                Raca: "Mangalarga",
                TipoIdentificador: TipoIdentificadorFisico.ChipRfid,
                CodigoIdentificador: "982000123456789"),
            [typeof(QrCodeAcessoAnimalDto)] = () => new QrCodeAcessoAnimalDto(
                AnimalId: ExemploAnimalId,
                Status: StatusAcessoQrAnimal.AcessoPermitido,
                NomeAnimal: "Égua Aurora",
                Mensagem: "Acesso liberado ao proprietário do animal."),
            [typeof(DocumentoSanitarioOficialDto)] = () => new DocumentoSanitarioOficialDto(
                Id: ExemploRegistroId,
                AnimalId: ExemploAnimalId,
                Tipo: TipoDocumentoSanitarioOficial.ExameAie,
                NumeroDocumento: "AIE-2026-001",
                LaboratorioOrgaoEmissor: "Laboratório Oficial Credenciado",
                DataEmissao: new DateOnly(2026, 6, 1),
                DataValidade: new DateOnly(2026, 7, 31),
                Resultado: ResultadoExameOficial.Negativo,
                NomeArquivoOriginal: "laudo-aie.pdf",
                ContentType: "application/pdf",
                StatusValidade: StatusValidadeDocumentoOficial.Valido,
                DiasParaVencimento: 46,
                RegistradoPorUserId: ExemploVeterinarioId,
                DataCriacaoUtc: ExemploDataUtc),
            [typeof(ResumoGtaAnimalDto)] = () => new ResumoGtaAnimalDto(
                AnimalId: ExemploAnimalId,
                NomeAnimal: "Égua Aurora",
                Especie: EspecieAnimal.Equino,
                Raca: "Mangalarga",
                NomeProprietario: "João da Silva",
                NomePropriedade: "Fazenda Boa Vista",
                Cidade: "Uberaba",
                Estado: "MG",
                AptoParaTransito: true,
                IdentificadoresAtivos: [],
                DocumentosOficiais: [],
                VacinasVigentes: [],
                CarenciasAtivas: [],
                Pendencias: []),
            [typeof(PedigreeAnimalDto)] = () => new PedigreeAnimalDto(
                AnimalId: ExemploAnimalId,
                Profundidade: 3,
                Raiz: new NoPedigreeDto(ExemploAnimalId, "Égua Aurora", EspecieAnimal.Equino, "Mangalarga", "MM Elite", "BR-001", 0, null, null),
                Prole: []),
            [typeof(CriarEventoReprodutivoRequest)] = () => new CriarEventoReprodutivoRequest(
                AnimalFemeaId: ExemploAnimalId,
                Tipo: TipoEventoReprodutivo.InseminacaoArtificial,
                DataEvento: new DateOnly(2026, 6, 15),
                NomeSemenOuReprodutorExterno: "Sêmen Garanhão Campeão #42",
                Observacoes: "Inseminação em cio induzido."),
            [typeof(EventoReprodutivoDto)] = () => new EventoReprodutivoDto(
                Id: ExemploRegistroId,
                AnimalFemeaId: ExemploAnimalId,
                AnimalReprodutorId: null,
                NomeReprodutor: "Sêmen Garanhão Campeão #42",
                NomeSemenOuReprodutorExterno: "Sêmen Garanhão Campeão #42",
                Tipo: TipoEventoReprodutivo.InseminacaoArtificial,
                DataEvento: new DateOnly(2026, 6, 15),
                MetodoDiagnostico: null,
                ResultadoGestacao: null,
                DataPrevistaParto: new DateOnly(2027, 5, 21),
                AnimalCriaId: null,
                Observacoes: "Inseminação em cio induzido.",
                RegistradoPorUserId: ExemploVeterinarioId,
                DataCriacaoUtc: ExemploDataUtc),
            [typeof(PartoPrevistoDto)] = () => new PartoPrevistoDto(
                EventoId: ExemploRegistroId,
                AnimalFemeaId: ExemploAnimalId,
                NomeFemea: "Égua Aurora",
                Especie: EspecieAnimal.Equino,
                Raca: "Mangalarga",
                TipoEventoOrigem: TipoEventoReprodutivo.InseminacaoArtificial,
                DataEventoOrigem: new DateOnly(2026, 6, 15),
                DataPrevistaParto: new DateOnly(2027, 5, 21),
                DiasParaParto: 45,
                NomeReprodutor: "Sêmen Garanhão Campeão #42"),
            [typeof(EmitirDocumentoClinicoRequest)] = () => new EmitirDocumentoClinicoRequest
            {
                AnimalId = ExemploAnimalId,
                AtendimentoId = ExemploAtendimentoId,
                Tipo = TipoDocumentoClinico.Receita,
                Receita = new ConteudoReceitaDto
                {
                    Itens =
                    [
                        new ItemPrescricaoReceitaDto
                        {
                            Medicamento = "Oxitetraciclina LA 20%",
                            Dosagem = "20 mL",
                            ViaAdministracao = "Intramuscular profunda",
                            Frequencia = "Dose única",
                            Duracao = "1 dia",
                            Observacoes = "Carência de 28 dias para abate."
                        }
                    ],
                    OrientacoesGerais = "Manter o animal em piquete sombreado e observar evolução em 48h.",
                    ValidadeDias = 30
                }
            },
            [typeof(DocumentoClinicoResumoDto)] = () => new DocumentoClinicoResumoDto(
                Id: ExemploRegistroId,
                AnimalId: ExemploAnimalId,
                AtendimentoId: ExemploAtendimentoId,
                Tipo: TipoDocumentoClinico.Receita,
                TituloResumo: "Oxitetraciclina LA 20%",
                CodigoVerificacao: "ABCD-EFGH-2345",
                DataEmissaoUtc: ExemploDataOffsetUtc,
                NomeVeterinario: "Dra. Maria Oliveira",
                CrmvVeterinario: "12345",
                UfCrmvVeterinario: "MG"),
            [typeof(DocumentoClinicoDetalheDto)] = () => new DocumentoClinicoDetalheDto(
                Id: ExemploRegistroId,
                AnimalId: ExemploAnimalId,
                NomeAnimal: "Trovão",
                EspecieAnimal: EspecieAnimal.Equino,
                RacaAnimal: "Mangalarga Marchador",
                NomeProprietario: "João da Silva",
                AtendimentoId: ExemploAtendimentoId,
                VeterinarioId: ExemploVeterinarioId,
                NomeVeterinario: "Dra. Maria Oliveira",
                CrmvVeterinario: "12345",
                UfCrmvVeterinario: "MG",
                Tipo: TipoDocumentoClinico.Receita,
                CodigoVerificacao: "ABCD-EFGH-2345",
                DataEmissaoUtc: ExemploDataOffsetUtc,
                Receita: new ConteudoReceitaDto
                {
                    Itens =
                    [
                        new ItemPrescricaoReceitaDto
                        {
                            Medicamento = "Oxitetraciclina LA 20%",
                            Dosagem = "20 mL",
                            ViaAdministracao = "Intramuscular profunda"
                        }
                    ],
                    ValidadeDias = 30
                }),
            [typeof(VerificacaoDocumentoPublicoDto)] = () => new VerificacaoDocumentoPublicoDto(
                Valido: true,
                CodigoVerificacao: "ABCD-EFGH-2345",
                Tipo: TipoDocumentoClinico.Receita,
                DataEmissaoUtc: ExemploDataOffsetUtc,
                NomeVeterinario: "Dra. Maria Oliveira",
                CrmvVeterinario: "12345",
                UfCrmvVeterinario: "MG",
                NomeAnimal: "Trovão",
                EspecieAnimal: EspecieAnimal.Equino),
            [typeof(CriarAnimalRequest)] = () => new CriarAnimalRequest(
                Nome: "Trovão",
                Especie: EspecieAnimal.Equino,
                Raca: "Mangalarga Marchador",
                IdadeMeses: 48,
                TamanhoCm: 152.5m,
                PesoKg: 460.0m,
                Alimentacao: "Capim braquiária, feno de tifton e ração balanceada",
                AmbienteVive: "Baia ventilada com piquete diurno"),
            [typeof(ProprietarioPendenteRequest)] = () => new ProprietarioPendenteRequest(
                NomeCompleto: "João da Silva",
                Telefone: "(31) 99999-0001",
                Email: "joao.silva@exemplo.com",
                NomePropriedade: "Fazenda Boa Vista",
                EnderecoPropriedade: "Estrada Rural Km 12",
                Cidade: "Uberaba",
                Estado: "MG"),
            [typeof(ProprietarioPendenteDto)] = () => new ProprietarioPendenteDto(
                Id: ExemploUsuarioId,
                NomeCompleto: "João da Silva",
                Telefone: "(31) 99999-0001",
                Email: "joao.silva@exemplo.com",
                NomePropriedade: "Fazenda Boa Vista",
                Cidade: "Uberaba",
                Estado: "MG",
                CadastroPendente: true),
            [typeof(CriarAnimalPeloVeterinarioRequest)] = () => new CriarAnimalPeloVeterinarioRequest(
                Nome: "Trovão",
                Especie: EspecieAnimal.Equino,
                Raca: "Mangalarga Marchador",
                IdadeMeses: 48,
                TamanhoCm: 152.5m,
                PesoKg: 460.0m,
                Alimentacao: "Capim braquiária, feno de tifton e ração balanceada",
                AmbienteVive: "Baia ventilada com piquete diurno",
                ProprietarioId: null,
                Proprietario: new ProprietarioPendenteRequest(
                    NomeCompleto: "João da Silva",
                    Telefone: "(31) 99999-0001",
                    Email: null,
                    NomePropriedade: "Fazenda Boa Vista",
                    Cidade: "Uberaba",
                    Estado: "MG")),
            [typeof(AtualizarAnimalRequest)] = () => new AtualizarAnimalRequest(
                Nome: "Trovão",
                Especie: EspecieAnimal.Equino,
                Raca: "Mangalarga Marchador",
                IdadeMeses: 50,
                TamanhoCm: 153.0m,
                PesoKg: 472.0m,
                Alimentacao: "Feno de tifton, sal mineral e ração equina",
                AmbienteVive: "Piquete rotacionado com abrigo coberto"),
            [typeof(AnimalDto)] = () => new AnimalDto(
                Id: ExemploAnimalId,
                ProprietarioId: ExemploUsuarioId,
                Nome: "Trovão",
                Especie: EspecieAnimal.Equino,
                Raca: "Mangalarga Marchador",
                IdadeMeses: 48,
                TamanhoCm: 152.5m,
                PesoKg: 460.0m,
                Alimentacao: "Capim braquiária, feno de tifton e ração balanceada",
                AmbienteVive: "Baia ventilada com piquete diurno",
                Ativo: true,
                DataCadastroUtc: ExemploDataUtc,
                DataAtualizacaoUtc: ExemploDataUtc),
            [typeof(CriarRegistroVacinaRequest)] = () => new CriarRegistroVacinaRequest(
                Tipo: TipoAplicacaoSanitaria.Vacina,
                NomeProduto: "Vacina Antirrábica Bovina/Equina",
                DataAplicacao: new DateOnly(2026, 6, 1),
                ProximaDose: new DateOnly(2027, 6, 1),
                Observacoes: "Lote 2026-A, aplicação intramuscular sem intercorrências."),
            [typeof(AtualizarRegistroVacinaRequest)] = () => new AtualizarRegistroVacinaRequest(
                Tipo: TipoAplicacaoSanitaria.Vermifugo,
                NomeProduto: "Ivermectina Pasta Oral",
                DataAplicacao: new DateOnly(2026, 6, 10),
                ProximaDose: new DateOnly(2026, 9, 10),
                Observacoes: "Dose ajustada para 460 kg."),
            [typeof(RegistroVacinaDto)] = () => new RegistroVacinaDto(
                Id: ExemploRegistroId,
                AnimalId: ExemploAnimalId,
                Tipo: TipoAplicacaoSanitaria.Vacina,
                NomeProduto: "Vacina Antirrábica Bovina/Equina",
                DataAplicacao: new DateOnly(2026, 6, 1),
                ProximaDose: new DateOnly(2027, 6, 1),
                Observacoes: "Lote 2026-A, aplicação intramuscular sem intercorrências.",
                RegistradoPorUserId: ExemploUsuarioId,
                Vencida: false,
                ProximaDoVencimento: false,
                Status: StatusSanitario.EmDia),
            [typeof(CriarAplicacaoMedicamentoRequest)] = () => new CriarAplicacaoMedicamentoRequest(
                NomeProduto: "Oxitetraciclina LA 20%",
                PrincipioAtivo: "Oxitetraciclina",
                GrupoQuimico: null,
                DataAplicacao: new DateOnly(2026, 6, 10),
                DosagemAplicada: "20 mL IM profunda",
                CarenciaCarneDias: 28,
                CarenciaLeiteDias: 7,
                Observacoes: "Dose única conforme prescrição."),
            [typeof(RegistroAplicacaoMedicamentoDto)] = () => new RegistroAplicacaoMedicamentoDto(
                Id: ExemploRegistroId,
                AnimalId: ExemploAnimalId,
                NomeProduto: "Oxitetraciclina LA 20%",
                PrincipioAtivo: "Oxitetraciclina",
                GrupoQuimico: null,
                DataAplicacao: new DateOnly(2026, 6, 10),
                DosagemAplicada: "20 mL IM profunda",
                CarenciaCarneDias: 28,
                CarenciaLeiteDias: 7,
                DataLiberacaoCarne: new DateOnly(2026, 7, 8),
                DataLiberacaoLeite: new DateOnly(2026, 6, 17),
                CarenciaCarneAtiva: true,
                CarenciaLeiteAtiva: true,
                Observacoes: "Dose única conforme prescrição.",
                RegistradoPorUserId: ExemploVeterinarioId),
            [typeof(CarenciaAtivaDto)] = () => new CarenciaAtivaDto(
                Origem: "Medicamento",
                RegistroId: ExemploRegistroId,
                AnimalId: ExemploAnimalId,
                NomeProduto: "Oxitetraciclina LA 20%",
                PrincipioAtivo: "Oxitetraciclina",
                DataAplicacao: new DateOnly(2026, 6, 10),
                CarenciaCarneDias: 28,
                DataLiberacaoCarne: new DateOnly(2026, 7, 8),
                DiasRestantesCarne: 23,
                CarenciaLeiteDias: 7,
                DataLiberacaoLeite: new DateOnly(2026, 6, 17),
                DiasRestantesLeite: 2),
            [typeof(RodizioAntiparasitarioDto)] = () => new RodizioAntiparasitarioDto(
                AnimalId: ExemploAnimalId,
                AlertaResistencia: true,
                GrupoQuimicoRepetido: GrupoQuimicoAntiparasitario.Avermectinas,
                AplicacoesConsecutivasMesmoGrupo: 2,
                MensagemAlerta: "Atenção: o grupo químico Avermectinas foi utilizado 2 vezes consecutivas.",
                GruposSugeridos: [GrupoQuimicoAntiparasitario.Benzimidazois, GrupoQuimicoAntiparasitario.Imidazotiazois],
                UltimasAplicacoes:
                [
                    new HistoricoAntiparasitarioItemDto("VacinaVermifugo", ExemploRegistroId, "Ivermectina 1%", "Ivermectina", GrupoQuimicoAntiparasitario.Avermectinas, new DateOnly(2026, 6, 10))
                ]),
            [typeof(CalendarioRegionalResponseDto)] = () => new CalendarioRegionalResponseDto(
                UfReferencia: "MG",
                AnoReferencia: 2026,
                Campanhas: []),
            [typeof(GerarConviteAcessoRequest)] = () => new GerarConviteAcessoRequest(
                AnimalId: ExemploAnimalId),
            [typeof(ConviteAcessoDto)] = () => new ConviteAcessoDto(
                Id: ExemploRegistroId,
                AnimalId: ExemploAnimalId,
                NomeAnimal: "Trovão",
                CodigoAcesso: "VET8K9P2",
                DataCriacaoUtc: ExemploDataUtc,
                ExpiraEmUtc: ExemploDataUtc.AddHours(24),
                Utilizado: false),
            [typeof(ResgatarConviteAcessoRequest)] = () => new ResgatarConviteAcessoRequest(
                CodigoAcesso: "VET8K9P2"),
            [typeof(AtualizarPermissaoAcessoRequest)] = () => new AtualizarPermissaoAcessoRequest(
                NivelPermissao: NivelPermissaoAcesso.SomenteLeitura),
            [typeof(VeterinarioBuscaDto)] = () => new VeterinarioBuscaDto(
                VeterinarioId: ExemploVeterinarioId,
                NomeCompleto: "Dra. Maria Oliveira",
                Email: "maria.vet@exemplo.com",
                Crmv: "12345",
                UfCrmv: "MG"),
            [typeof(ConcederAcessoDiretoRequest)] = () => new ConcederAcessoDiretoRequest(
                AnimalId: ExemploAnimalId,
                VeterinarioId: ExemploVeterinarioId,
                NivelPermissao: NivelPermissaoAcesso.EdicaoTotal),
            [typeof(CriarSolicitacaoAcessoRequest)] = () => new CriarSolicitacaoAcessoRequest(
                IdentificadorProprietario: "joao.silva@exemplo.com",
                AnimalId: null,
                NivelSolicitado: NivelPermissaoAcesso.EdicaoTotal),
            [typeof(AprovarSolicitacaoAcessoRequest)] = () => new AprovarSolicitacaoAcessoRequest(
                AnimalIds: [ExemploAnimalId],
                LiberarTodosAnimais: false,
                NivelPermissaoAprovado: NivelPermissaoAcesso.EdicaoTotal),
            [typeof(SolicitacaoAcessoDto)] = () => new SolicitacaoAcessoDto(
                Id: ExemploRegistroId,
                AnimalId: null,
                NomeAnimal: null,
                ProprietarioId: ExemploUsuarioId,
                VeterinarioId: ExemploVeterinarioId,
                NomeVeterinario: "Dra. Maria Oliveira",
                EmailVeterinario: "maria.vet@exemplo.com",
                Crmv: "12345",
                UfCrmv: "MG",
                NivelSolicitado: NivelPermissaoAcesso.EdicaoTotal,
                Status: StatusSolicitacaoAcesso.Pendente,
                DataSolicitacaoUtc: ExemploDataUtc,
                DataDecisaoUtc: null),
            [typeof(AcessoVeterinarioDto)] = () => new AcessoVeterinarioDto(
                Id: ExemploRegistroId,
                AnimalId: ExemploAnimalId,
                VeterinarioId: ExemploVeterinarioId,
                NomeVeterinario: "Dra. Maria Oliveira",
                EmailVeterinario: "maria.vet@exemplo.com",
                Crmv: "12345",
                UfCrmv: "MG",
                DataConcessaoUtc: ExemploDataUtc,
                DataRevogacaoUtc: null,
                Ativo: true),
            [typeof(PacienteAutorizadoDto)] = () => new PacienteAutorizadoDto(
                AcessoId: ExemploRegistroId,
                AnimalId: ExemploAnimalId,
                NomeAnimal: "Trovão",
                Especie: EspecieAnimal.Equino,
                Raca: "Mangalarga Marchador",
                ProprietarioId: ExemploUsuarioId,
                NomeProprietario: "João da Silva",
                DataConcessaoUtc: ExemploDataUtc),
            [typeof(CriarAtendimentoClinicoRequest)] = () => new CriarAtendimentoClinicoRequest(
                AnimalId: ExemploAnimalId,
                DataAtendimentoUtc: ExemploDataUtc,
                QueixaPrincipal: "Claudicação em membro anterior direito há 2 dias.",
                HistoricoMedicoPregresso: "Vacinação e vermifugação em dia.",
                FormaContencao: "Cabresto em tronco de contenção.",
                Temperamento: Temperamento.Docil,
                NivelConsciencia: NivelConsciencia.Alerta,
                Postura: Postura.Quadrupedal,
                EstadoNutricional: EstadoNutricional.Regular,
                FrequenciaCardiacaBpm: 38,
                ClassificacaoFC: ClassificacaoFrequenciaCardiaca.Normocardia,
                FrequenciaRespiratoriaMpm: 16,
                ClassificacaoFR: ClassificacaoFrequenciaRespiratoria.Normopneia,
                TemperaturaCelsius: 37.8m,
                ClassificacaoTemp: ClassificacaoTemperatura.Normotermia,
                Hidratacao: "Normal",
                Mucosa: "Rósea brilhante",
                GloboOcular: "Sem retração",
                Comportamento: "Atento ao ambiente",
                TempoPreenchimentoCapilar: "2 segundos",
                Pulso: "Forte e regular",
                ExamesSistemas:
                [
                    new ExameSistemaRequest(
                        Sistema: SistemaCorporal.Locomotor,
                        Inspecao: "Aumento de volume discreto em boleto anterior direito.",
                        Ausculta: null,
                        Palpacao: "Sensibilidade leve e aumento local de temperatura.",
                        Percussao: "Pinçamento de casco negativo.")
                ],
                SuspeitaClinica: "Entorse leve de articulação metacarpofalangeana.",
                ExamesComplementares: "Ultrassonografia tendínea caso não haja melhora em 5 dias.",
                Prognostico: "Favorável",
                PrescricaoTratamentos: "Repouso em baia por 7 dias, ducha fria 2x/dia e anti-inflamatório conforme bula."),
            [typeof(AtendimentoClinicoResumoDto)] = () => new AtendimentoClinicoResumoDto(
                Id: ExemploAtendimentoId,
                AnimalId: ExemploAnimalId,
                NomeAnimal: "Trovão",
                VeterinarioId: ExemploVeterinarioId,
                NomeVeterinario: "Dra. Maria Oliveira",
                CrmvVeterinario: "12345",
                UfCrmvVeterinario: "MG",
                DataAtendimentoUtc: ExemploDataUtc,
                QueixaPrincipal: "Claudicação em membro anterior direito há 2 dias.",
                SuspeitaClinica: "Entorse leve de articulação metacarpofalangeana.",
                Prognostico: "Favorável",
                QuantidadeSistemasAvaliados: 1),
            [typeof(AtendimentoClinicoDetalheDto)] = () => new AtendimentoClinicoDetalheDto(
                Id: ExemploAtendimentoId,
                AnimalId: ExemploAnimalId,
                NomeAnimal: "Trovão",
                EspecieAnimal: EspecieAnimal.Equino,
                RacaAnimal: "Mangalarga Marchador",
                NomeProprietario: "João da Silva",
                VeterinarioId: ExemploVeterinarioId,
                NomeVeterinario: "Dra. Maria Oliveira",
                CrmvVeterinario: "12345",
                UfCrmvVeterinario: "MG",
                DataAtendimentoUtc: ExemploDataUtc,
                DataCadastroUtc: ExemploDataUtc,
                QueixaPrincipal: "Claudicação em membro anterior direito há 2 dias.",
                HistoricoMedicoPregresso: "Vacinação e vermifugação em dia.",
                FormaContencao: "Cabresto em tronco de contenção.",
                Temperamento: Temperamento.Docil,
                NivelConsciencia: NivelConsciencia.Alerta,
                Postura: Postura.Quadrupedal,
                EstadoNutricional: EstadoNutricional.Regular,
                FrequenciaCardiacaBpm: 38,
                ClassificacaoFC: ClassificacaoFrequenciaCardiaca.Normocardia,
                FrequenciaRespiratoriaMpm: 16,
                ClassificacaoFR: ClassificacaoFrequenciaRespiratoria.Normopneia,
                TemperaturaCelsius: 37.8m,
                ClassificacaoTemp: ClassificacaoTemperatura.Normotermia,
                Hidratacao: "Normal",
                Mucosa: "Rósea brilhante",
                GloboOcular: "Sem retração",
                Comportamento: "Atento ao ambiente",
                TempoPreenchimentoCapilar: "2 segundos",
                Pulso: "Forte e regular",
                ExamesSistemas:
                [
                    new ExameSistemaDto(
                        Id: ExemploExameSistemaId,
                        Sistema: SistemaCorporal.Locomotor,
                        Inspecao: "Aumento de volume discreto em boleto anterior direito.",
                        Ausculta: null,
                        Palpacao: "Sensibilidade leve e aumento local de temperatura.",
                        Percussao: "Pinçamento de casco negativo.")
                ],
                SuspeitaClinica: "Entorse leve de articulação metacarpofalangeana.",
                ExamesComplementares: "Ultrassonografia tendínea caso não haja melhora em 5 dias.",
                Prognostico: "Favorável",
                PrescricaoTratamentos: "Repouso em baia por 7 dias, ducha fria 2x/dia e anti-inflamatório conforme bula."),
            [typeof(CriarLoteRequest)] = () => new CriarLoteRequest(
                Nome: "Lote Engorda 01",
                PiqueteLocalizacao: "Pasto Norte — Piquete 3",
                EspeciePredominante: EspecieAnimal.Bovino,
                Observacoes: "Lote de novilhos em terminação."),
            [typeof(AtualizarLoteRequest)] = () => new AtualizarLoteRequest(
                Nome: "Lote Engorda 01",
                PiqueteLocalizacao: "Pasto Norte — Piquete 4",
                EspeciePredominante: EspecieAnimal.Bovino,
                Observacoes: "Rotacionado para pastagem vedada."),
            [typeof(LoteDto)] = () => new LoteDto(
                Id: ExemploRegistroId,
                ProprietarioId: ExemploUsuarioId,
                Nome: "Lote Engorda 01",
                PiqueteLocalizacao: "Pasto Norte — Piquete 3",
                EspeciePredominante: EspecieAnimal.Bovino,
                Observacoes: "Lote de novilhos em terminação.",
                Ativo: true,
                DataCriacaoUtc: ExemploDataUtc,
                TotalAnimaisAtivos: 25),
            [typeof(LoteDetalheDto)] = () => new LoteDetalheDto(
                Lote: new LoteDto(
                    Id: ExemploRegistroId,
                    ProprietarioId: ExemploUsuarioId,
                    Nome: "Lote Engorda 01",
                    PiqueteLocalizacao: "Pasto Norte — Piquete 3",
                    EspeciePredominante: EspecieAnimal.Bovino,
                    Observacoes: null,
                    Ativo: true,
                    DataCriacaoUtc: ExemploDataUtc,
                    TotalAnimaisAtivos: 1),
                Animais:
                [
                    new LoteAnimalItemDto(
                        AnimalId: ExemploAnimalId,
                        NomeAnimal: "Boi Nelore 01",
                        Especie: EspecieAnimal.Bovino,
                        Raca: "Nelore",
                        PesoAtualKg: 430m,
                        DataEntradaUtc: ExemploDataUtc)
                ],
                UltimasOperacoes:
                [
                    new OperacaoManejoLoteDto(
                        Id: ExemploAtendimentoId,
                        LoteId: ExemploRegistroId,
                        TipoOperacao: TipoOperacaoManejo.Pesagem,
                        ExecutadoPorUserId: ExemploUsuarioId,
                        DataOperacao: new DateOnly(2026, 6, 15),
                        TotalAnimaisAfetados: 1,
                        ResumoObservacoes: "Pesagem coletiva de 1 animal(is)",
                        RegistradoEmUtc: ExemploDataUtc)
                ]),
            [typeof(GerenciarAnimaisLoteRequest)] = () => new GerenciarAnimaisLoteRequest([ExemploAnimalId]),
            [typeof(TransferirAnimaisLoteRequest)] = () => new TransferirAnimaisLoteRequest(
                LoteDestinoId: ExemploAtendimentoId,
                AnimalIds: [ExemploAnimalId]),
            [typeof(ResultadoMovimentacaoLoteDto)] = () => new ResultadoMovimentacaoLoteDto(
                LoteId: ExemploRegistroId,
                TotalMovimentados: 1,
                TotalEncerradosEmOutrosLotes: 1),
            [typeof(AplicarSanitarioLoteRequest)] = () => new AplicarSanitarioLoteRequest(
                Tipo: TipoAplicacaoSanitaria.Vermifugo,
                NomeProduto: "Ivermectina 1%",
                DataAplicacao: new DateOnly(2026, 6, 15),
                ProximaDose: new DateOnly(2026, 9, 15),
                PrincipioAtivo: "Ivermectina",
                GrupoQuimico: GrupoQuimicoAntiparasitario.Avermectinas,
                CarenciaCarneDias: 28,
                CarenciaLeiteDias: null,
                Observacoes: "Aplicação subcutânea no curral."),
            [typeof(RegistrarPesagensLoteRequest)] = () => new RegistrarPesagensLoteRequest(
                DataPesagem: new DateOnly(2026, 6, 15),
                PesoMedioEstimadoKg: null,
                PesagensIndividuais:
                [
                    new PesagemAnimalLoteItemRequest(ExemploAnimalId, 435m, "Pesagem em jejum")
                ],
                Observacoes: "Pesagem mensal do lote."),
            [typeof(OperacaoManejoLoteDto)] = () => new OperacaoManejoLoteDto(
                Id: ExemploAtendimentoId,
                LoteId: ExemploRegistroId,
                TipoOperacao: TipoOperacaoManejo.Pesagem,
                ExecutadoPorUserId: ExemploUsuarioId,
                DataOperacao: new DateOnly(2026, 6, 15),
                TotalAnimaisAfetados: 25,
                ResumoObservacoes: "Pesagem coletiva de 25 animal(is)",
                RegistradoEmUtc: ExemploDataUtc),
            [typeof(RegistrarPesagemRequest)] = () => new RegistrarPesagemRequest(
                PesoKg: 435m,
                DataPesagem: new DateOnly(2026, 6, 15),
                Observacoes: "Pesagem individual na balança eletrônica.",
                LoteId: ExemploRegistroId,
                ClientRequestId: ExemploExameSistemaId),
            [typeof(AtualizarPesagemRequest)] = () => new AtualizarPesagemRequest(
                PesoKg: 438.5m,
                DataPesagem: new DateOnly(2026, 6, 15),
                Observacoes: "Peso revisado após conferência na balança eletrônica."),
            [typeof(RegistroPesagemDto)] = () => new RegistroPesagemDto(
                Id: ExemploRegistroId,
                AnimalId: ExemploAnimalId,
                LoteId: ExemploAtendimentoId,
                PesoKg: 435m,
                DataPesagem: new DateOnly(2026, 6, 15),
                Observacoes: "Pesagem individual na balança eletrônica.",
                RegistradoPorUserId: ExemploUsuarioId),
            [typeof(CurvaGmdResponseDto)] = () => new CurvaGmdResponseDto(
                AnimalId: ExemploAnimalId,
                NomeAnimal: "Boi Nelore 01",
                PesoInicialKg: 400m,
                PesoAtualKg: 435m,
                GanhoTotalKg: 35m,
                DiasTotais: 30,
                GmdMedioPeriodoKgPorDia: 1.167m,
                LimiarPerdaPercentual: 5m,
                PossuiAlertaPerdaAtiva: false,
                Pontos:
                [
                    new PontoCurvaGmdDto(
                        PesagemId: ExemploRegistroId,
                        DataPesagem: new DateOnly(2026, 5, 16),
                        PesoKg: 400m,
                        DiasDesdeAnterior: null,
                        VariacaoKg: null,
                        VariacaoPercentual: null,
                        GmdKgPorDia: null,
                        AlertaPerdaPeso: false,
                        MotivoAlerta: null),
                    new PontoCurvaGmdDto(
                        PesagemId: ExemploAtendimentoId,
                        DataPesagem: new DateOnly(2026, 6, 15),
                        PesoKg: 435m,
                        DiasDesdeAnterior: 30,
                        VariacaoKg: 35m,
                        VariacaoPercentual: 8.75m,
                        GmdKgPorDia: 1.167m,
                        AlertaPerdaPeso: false,
                        MotivoAlerta: null)
                ])
        };

    /// <summary>
    /// Anexa um exemplo JSON padronizado ao schema OpenAPI quando o tipo CLR corresponde a um contrato público conhecido.
    /// </summary>
    /// <param name="schema">Schema OpenAPI em construção.</param>
    /// <param name="context">Contexto com metadados do tipo JSON/CLR sendo transformado.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns>Tarefa concluída após a aplicação do exemplo.</returns>
    public Task TransformAsync(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken)
    {
        var tipo = context.JsonTypeInfo.Type;
        if (ExemplosPorTipo.TryGetValue(tipo, out var exemploFactory))
        {
            var exemplo = exemploFactory();
            var exemploNode = JsonSerializer.SerializeToNode(exemplo, tipo, SerializerOptions);
            if (exemploNode is not null)
            {
                schema.Examples = [exemploNode];
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Retorna o conjunto de tipos CLR que possuem exemplos de payload registrados para o OpenAPI/Scalar.
    /// </summary>
    /// <returns>Coleção somente leitura dos tipos configurados.</returns>
    public static IReadOnlyCollection<Type> ObterTiposComExemplo() => ExemplosPorTipo.Keys.ToArray();
}

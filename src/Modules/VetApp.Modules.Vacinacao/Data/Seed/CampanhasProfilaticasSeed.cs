using VetApp.Modules.Vacinacao.Data.Entities;
using VetApp.Shared.Contracts.Animais;

namespace VetApp.Modules.Vacinacao.Data.Seed;

/// <summary>
/// Catálogo inicial de campanhas profiláticas regionais e nacionais brasileiras de referência
/// para semeadura determinística do módulo <c>Vacinacao</c>.
/// </summary>
public static class CampanhasProfilaticasSeed
{
    /// <summary>
    /// Retorna a lista determinística de campanhas profiláticas brasileiras de referência por UF/espécie.
    /// </summary>
    /// <returns>Coleção somente leitura de <see cref="CampanhaProfilaticaRegional"/>.</returns>
    public static IReadOnlyList<CampanhaProfilaticaRegional> ObterCampanhasIniciais() =>
    [
        new CampanhaProfilaticaRegional
        {
            Id = Guid.Parse("11111111-1111-4111-8111-000000000001"),
            NomeCampanha = "Vacinação Obrigatória contra Brucelose (PNCEBT)",
            DoencaAlvo = "Brucelose",
            Uf = "BR",
            EspecieAlvo = EspecieAnimal.Bovino,
            MesInicio = 1,
            MesFim = 12,
            FaixaEtariaMinMeses = 3,
            FaixaEtariaMaxMeses = 8,
            Obrigatoria = true,
            Observacoes = "Dose única obrigatória em fêmeas bovinas entre 3 e 8 meses de idade (vacina B19 ou RB51) sob responsabilidade de médico veterinário cadastrado.",
            Ativa = true
        },
        new CampanhaProfilaticaRegional
        {
            Id = Guid.Parse("11111111-1111-4111-8111-000000000002"),
            NomeCampanha = "Campanha Preventiva contra Raiva dos Herbívoros (Bovinos)",
            DoencaAlvo = "Raiva",
            Uf = "BR",
            EspecieAlvo = EspecieAnimal.Bovino,
            MesInicio = 1,
            MesFim = 12,
            FaixaEtariaMinMeses = 3,
            FaixaEtariaMaxMeses = null,
            Obrigatoria = false,
            Observacoes = "Reforço anual recomendado em todo o rebanho bovino a partir de 3 meses, obrigatório em áreas de foco conforme defesa sanitária estadual.",
            Ativa = true
        },
        new CampanhaProfilaticaRegional
        {
            Id = Guid.Parse("11111111-1111-4111-8111-000000000003"),
            NomeCampanha = "Imunização contra Clostridioses (Bovinos)",
            DoencaAlvo = "Clostridiose",
            Uf = "BR",
            EspecieAlvo = EspecieAnimal.Bovino,
            MesInicio = 1,
            MesFim = 12,
            FaixaEtariaMinMeses = 3,
            FaixaEtariaMaxMeses = null,
            Obrigatoria = false,
            Observacoes = "Vacinação anual contra carbúnculo sintomático, botulismo e enterotoxemias, com reforço em 30 dias para primovacinados.",
            Ativa = true
        },
        new CampanhaProfilaticaRegional
        {
            Id = Guid.Parse("11111111-1111-4111-8111-000000000004"),
            NomeCampanha = "Calendário Sanitário — Febre Aftosa (Etapa Maio - MG)",
            DoencaAlvo = "Aftosa",
            Uf = "MG",
            EspecieAlvo = EspecieAnimal.Bovino,
            MesInicio = 5,
            MesFim = 5,
            FaixaEtariaMinMeses = 0,
            FaixaEtariaMaxMeses = null,
            Obrigatoria = false,
            Observacoes = "Referência histórica/sanitária para acompanhamento em Minas Gerais (observar status vigente de zona livre sem vacinação do MAPA).",
            Ativa = true
        },
        new CampanhaProfilaticaRegional
        {
            Id = Guid.Parse("11111111-1111-4111-8111-000000000005"),
            NomeCampanha = "Calendário Sanitário — Febre Aftosa (Etapa Maio - SP)",
            DoencaAlvo = "Aftosa",
            Uf = "SP",
            EspecieAlvo = EspecieAnimal.Bovino,
            MesInicio = 5,
            MesFim = 5,
            FaixaEtariaMinMeses = 0,
            FaixaEtariaMaxMeses = null,
            Obrigatoria = false,
            Observacoes = "Referência histórica/sanitária para acompanhamento em São Paulo (observar status vigente de zona livre sem vacinação do MAPA).",
            Ativa = true
        },
        new CampanhaProfilaticaRegional
        {
            Id = Guid.Parse("11111111-1111-4111-8111-000000000006"),
            NomeCampanha = "Calendário Sanitário — Febre Aftosa (Etapa Novembro - GO)",
            DoencaAlvo = "Aftosa",
            Uf = "GO",
            EspecieAlvo = EspecieAnimal.Bovino,
            MesInicio = 11,
            MesFim = 11,
            FaixaEtariaMinMeses = 0,
            FaixaEtariaMaxMeses = 24,
            Obrigatoria = false,
            Observacoes = "Referência histórica/sanitária de bovinos até 24 meses em Goiás (observar status vigente de zona livre sem vacinação do MAPA).",
            Ativa = true
        },
        new CampanhaProfilaticaRegional
        {
            Id = Guid.Parse("11111111-1111-4111-8111-000000000007"),
            NomeCampanha = "Vacinação Preventiva contra Influenza Equina e Tétano",
            DoencaAlvo = "Influenza",
            Uf = "BR",
            EspecieAlvo = EspecieAnimal.Equino,
            MesInicio = 1,
            MesFim = 12,
            FaixaEtariaMinMeses = 4,
            FaixaEtariaMaxMeses = null,
            Obrigatoria = true,
            Observacoes = "Exigida para trânsito, provas e aglomerações equestres; reforço semestral/anual conforme regulamento estadual.",
            Ativa = true
        },
        new CampanhaProfilaticaRegional
        {
            Id = Guid.Parse("11111111-1111-4111-8111-000000000008"),
            NomeCampanha = "Vacinação Preventiva contra Encefalomielite Equina",
            DoencaAlvo = "Encefalomielite",
            Uf = "BR",
            EspecieAlvo = EspecieAnimal.Equino,
            MesInicio = 8,
            MesFim = 11,
            FaixaEtariaMinMeses = 4,
            FaixaEtariaMaxMeses = null,
            Obrigatoria = false,
            Observacoes = "Recomendada antes do período chuvoso devido à maior circulação de vetores.",
            Ativa = true
        },
        new CampanhaProfilaticaRegional
        {
            Id = Guid.Parse("11111111-1111-4111-8111-000000000009"),
            NomeCampanha = "Campanha Preventiva contra Raiva dos Herbívoros (Equinos)",
            DoencaAlvo = "Raiva",
            Uf = "BR",
            EspecieAlvo = EspecieAnimal.Equino,
            MesInicio = 1,
            MesFim = 12,
            FaixaEtariaMinMeses = 4,
            FaixaEtariaMaxMeses = null,
            Obrigatoria = false,
            Observacoes = "Reforço anual recomendado em todo o plantel equino.",
            Ativa = true
        },
        new CampanhaProfilaticaRegional
        {
            Id = Guid.Parse("11111111-1111-4111-8111-000000000010"),
            NomeCampanha = "Imunização contra Clostridioses e Linfadenite (Caprinos)",
            DoencaAlvo = "Clostridiose",
            Uf = "BR",
            EspecieAlvo = EspecieAnimal.Caprino,
            MesInicio = 1,
            MesFim = 12,
            FaixaEtariaMinMeses = 2,
            FaixaEtariaMaxMeses = null,
            Obrigatoria = false,
            Observacoes = "Reforço anual em caprinos adultos e pré-parto em matrizes.",
            Ativa = true
        },
        new CampanhaProfilaticaRegional
        {
            Id = Guid.Parse("11111111-1111-4111-8111-000000000011"),
            NomeCampanha = "Campanha Preventiva contra Raiva dos Herbívoros (Caprinos)",
            DoencaAlvo = "Raiva",
            Uf = "BR",
            EspecieAlvo = EspecieAnimal.Caprino,
            MesInicio = 1,
            MesFim = 12,
            FaixaEtariaMinMeses = 3,
            FaixaEtariaMaxMeses = null,
            Obrigatoria = false,
            Observacoes = "Reforço anual em regiões endêmicas para raiva dos herbívoros.",
            Ativa = true
        }
    ];
}

using VetApp.Modules.Manejo.Data.Entities;
using VetApp.Modules.Manejo.Validation;
using VetApp.Shared.Contracts.Manejo;

namespace VetApp.Modules.Manejo.Services;

/// <summary>
/// Implementação determinística do cálculo de Ganho de Peso Médio Diário (GMD) e alertas de perda de peso.
/// </summary>
public sealed class CalculadoraGmdService : ICalculadoraGmdService
{
    /// <inheritdoc />
    public CurvaGmdResponseDto Calcular(
        Guid animalId,
        string nomeAnimal,
        IReadOnlyCollection<RegistroPesagem> pesagens,
        decimal limiarPerdaPercentual = ManejoValidacoes.LimiarPerdaPercentualPadrao)
    {
        var limiar = limiarPerdaPercentual > 0m
            ? limiarPerdaPercentual
            : ManejoValidacoes.LimiarPerdaPercentualPadrao;

        if (pesagens.Count == 0)
        {
            return new CurvaGmdResponseDto(
                AnimalId: animalId,
                NomeAnimal: nomeAnimal,
                PesoInicialKg: null,
                PesoAtualKg: null,
                GanhoTotalKg: null,
                DiasTotais: 0,
                GmdMedioPeriodoKgPorDia: null,
                LimiarPerdaPercentual: limiar,
                PossuiAlertaPerdaAtiva: false,
                Pontos: []);
        }

        var ordenadas = pesagens
            .OrderBy(p => p.DataPesagem)
            .ThenBy(p => p.RegistradoEmUtc)
            .ToList();

        var pontos = new List<PontoCurvaGmdDto>(ordenadas.Count);
        RegistroPesagem? anterior = null;

        foreach (var atual in ordenadas)
        {
            if (anterior is null)
            {
                pontos.Add(new PontoCurvaGmdDto(
                    PesagemId: atual.Id,
                    DataPesagem: atual.DataPesagem,
                    PesoKg: atual.PesoKg,
                    DiasDesdeAnterior: null,
                    VariacaoKg: null,
                    VariacaoPercentual: null,
                    GmdKgPorDia: null,
                    AlertaPerdaPeso: false,
                    MotivoAlerta: null,
                    Observacoes: atual.Observacoes,
                    LoteId: atual.LoteId));
                anterior = atual;
                continue;
            }

            var dias = atual.DataPesagem.DayNumber - anterior.DataPesagem.DayNumber;
            var variacaoKg = Math.Round(atual.PesoKg - anterior.PesoKg, 2, MidpointRounding.AwayFromZero);
            var variacaoPercentual = anterior.PesoKg > 0m
                ? Math.Round((atual.PesoKg - anterior.PesoKg) / anterior.PesoKg * 100m, 2, MidpointRounding.AwayFromZero)
                : 0m;

            decimal? gmd = dias > 0
                ? Math.Round((atual.PesoKg - anterior.PesoKg) / dias, 3, MidpointRounding.AwayFromZero)
                : null;

            // Regra de negócio: sinaliza alerta quando há GMD negativo ou queda percentual igual/superior ao limiar configurado.
            var quedaAtipica = variacaoPercentual <= -limiar;
            var gmdNegativo = gmd.HasValue && gmd.Value < 0m;
            var alerta = gmdNegativo || quedaAtipica;

            string? motivoAlerta = null;
            if (quedaAtipica)
            {
                motivoAlerta = $"Perda de peso atípica de {Math.Abs(variacaoPercentual):N2}% ({variacaoKg:N2} kg em {dias} dia(s), acima do limiar de {limiar:N1}%).";
            }
            else if (gmdNegativo)
            {
                motivoAlerta = $"GMD negativo de {gmd!.Value:N3} kg/dia ({variacaoKg:N2} kg em {dias} dia(s)).";
            }

            pontos.Add(new PontoCurvaGmdDto(
                PesagemId: atual.Id,
                DataPesagem: atual.DataPesagem,
                PesoKg: atual.PesoKg,
                DiasDesdeAnterior: dias,
                VariacaoKg: variacaoKg,
                VariacaoPercentual: variacaoPercentual,
                GmdKgPorDia: gmd,
                AlertaPerdaPeso: alerta,
                MotivoAlerta: motivoAlerta,
                Observacoes: atual.Observacoes,
                LoteId: atual.LoteId));

            anterior = atual;
        }

        var primeira = ordenadas[0];
        var ultima = ordenadas[^1];
        var diasTotais = ultima.DataPesagem.DayNumber - primeira.DataPesagem.DayNumber;
        decimal? ganhoTotal = ordenadas.Count >= 2
            ? Math.Round(ultima.PesoKg - primeira.PesoKg, 2, MidpointRounding.AwayFromZero)
            : null;
        decimal? gmdMedioPeriodo = ordenadas.Count >= 2 && diasTotais > 0
            ? Math.Round((ultima.PesoKg - primeira.PesoKg) / diasTotais, 3, MidpointRounding.AwayFromZero)
            : null;

        var alertaAtivo = pontos[^1].AlertaPerdaPeso;

        return new CurvaGmdResponseDto(
            AnimalId: animalId,
            NomeAnimal: nomeAnimal,
            PesoInicialKg: primeira.PesoKg,
            PesoAtualKg: ultima.PesoKg,
            GanhoTotalKg: ganhoTotal,
            DiasTotais: diasTotais,
            GmdMedioPeriodoKgPorDia: gmdMedioPeriodo,
            LimiarPerdaPercentual: limiar,
            PossuiAlertaPerdaAtiva: alertaAtivo,
            Pontos: pontos);
    }
}

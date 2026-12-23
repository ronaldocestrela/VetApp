using VetApp.Shared.Results;

namespace VetApp.Shared.Contracts.Vacinacao;

/// <summary>
/// Unidade de medida da concentração informada no rótulo do produto veterinário.
/// </summary>
public enum UnidadeConcentracaoDosagem
{
    /// <summary>
    /// Concentração expressa diretamente em miligramas por mililitro (mg/mL).
    /// </summary>
    MgPorMl = 1,

    /// <summary>
    /// Concentração expressa em percentual peso/volume (%), convertida usando 1% = 10 mg/mL.
    /// </summary>
    Percentual = 2
}

/// <summary>
/// Parâmetros de entrada para o cálculo de dosagem de medicamentos veterinários.
/// </summary>
/// <param name="PesoKg">Peso vivo do animal em quilogramas (obrigatório, maior que zero).</param>
/// <param name="DoseRecomendadaMgPorKg">Dose terapêutica recomendada em mg/kg (obrigatório, maior que zero).</param>
/// <param name="ConcentracaoProduto">Valor numérico da concentração do produto (obrigatório, maior que zero).</param>
/// <param name="UnidadeConcentracao">Unidade da concentração informada (<c>MgPorMl</c> ou <c>Percentual</c>).</param>
/// <param name="CasasDecimais">Quantidade de casas decimais para arredondamento do volume final (0 a 4, padrão 2).</param>
public sealed record CalculoDosagemRequest(
    decimal PesoKg,
    decimal DoseRecomendadaMgPorKg,
    decimal ConcentracaoProduto,
    UnidadeConcentracaoDosagem UnidadeConcentracao = UnidadeConcentracaoDosagem.MgPorMl,
    int CasasDecimais = 2);

/// <summary>
/// Resultado do cálculo de dosagem com dose total em miligramas e volume a administrar em mililitros.
/// </summary>
/// <param name="PesoKg">Peso vivo considerado no cálculo (kg).</param>
/// <param name="DoseRecomendadaMgPorKg">Dose terapêutica considerada (mg/kg).</param>
/// <param name="ConcentracaoEfetivaMgPorMl">Concentração efetiva do produto convertida para mg/mL.</param>
/// <param name="DoseTotalMg">Dose total de princípio ativo necessária para o animal (mg).</param>
/// <param name="VolumeExatoMl">Volume exato calculado sem arredondamento comercial (mL).</param>
/// <param name="VolumeArredondadoMl">Volume final arredondado conforme a precisão configurada (mL).</param>
/// <param name="CasasDecimais">Quantidade de casas decimais aplicada ao volume arredondado.</param>
public sealed record ResultadoDosagemDto(
    decimal PesoKg,
    decimal DoseRecomendadaMgPorKg,
    decimal ConcentracaoEfetivaMgPorMl,
    decimal DoseTotalMg,
    decimal VolumeExatoMl,
    decimal VolumeArredondadoMl,
    int CasasDecimais);

/// <summary>
/// Contrato do serviço puro de cálculo de dosagem veterinária, reutilizável no backend e 100% offline no Blazor WASM.
/// </summary>
public interface ICalculadoraDosagemService
{
    /// <summary>
    /// Calcula a dose total (mg) e o volume a administrar (mL) com suporte à conversão de concentração percentual (% → mg/mL).
    /// </summary>
    /// <param name="request">Parâmetros de peso, dose recomendada, concentração e arredondamento.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="ResultadoDosagemDto"/> ou <see cref="ErrorType.Validation"/>.</returns>
    Result<ResultadoDosagemDto> Calcular(CalculoDosagemRequest? request);
}

/// <summary>
/// Implementação pura da calculadora de dosagem veterinária (100% offline, sem dependências externas).
/// </summary>
public sealed class CalculadoraDosagemService : ICalculadoraDosagemService
{
    /// <summary>
    /// Fator farmacotécnico padrão para conversão de concentração percentual (p/v) em mg/mL: 1% = 10 mg/mL.
    /// </summary>
    public const decimal FatorPercentualParaMgPorMl = 10m;

    /// <inheritdoc />
    public Result<ResultadoDosagemDto> Calcular(CalculoDosagemRequest? request)
    {
        if (request is null)
        {
            return Result.Failure<ResultadoDosagemDto>(
                Error.Validation("Dosagem.RequisicaoObrigatoria", "Os parâmetros do cálculo de dosagem são obrigatórios."));
        }

        if (request.PesoKg <= 0)
        {
            return Result.Failure<ResultadoDosagemDto>(
                Error.Validation("Dosagem.PesoInvalido", "O peso do animal deve ser maior que zero."));
        }

        if (request.DoseRecomendadaMgPorKg <= 0)
        {
            return Result.Failure<ResultadoDosagemDto>(
                Error.Validation("Dosagem.DoseInvalida", "A dose recomendada (mg/kg) deve ser maior que zero."));
        }

        if (request.ConcentracaoProduto <= 0)
        {
            return Result.Failure<ResultadoDosagemDto>(
                Error.Validation("Dosagem.ConcentracaoInvalida", "A concentração do produto deve ser maior que zero."));
        }

        if (!Enum.IsDefined(request.UnidadeConcentracao))
        {
            return Result.Failure<ResultadoDosagemDto>(
                Error.Validation("Dosagem.UnidadeConcentracaoInvalida", "A unidade de concentração informada é inválida."));
        }

        if (request.CasasDecimais is < 0 or > 4)
        {
            return Result.Failure<ResultadoDosagemDto>(
                Error.Validation("Dosagem.CasasDecimaisInvalidas", "O número de casas decimais deve estar entre 0 e 4."));
        }

        // Conversão padrão: solução a 1% p/v contém 1 g em 100 mL = 1000 mg / 100 mL = 10 mg/mL.
        var concentracaoEfetivaMgPorMl = request.UnidadeConcentracao == UnidadeConcentracaoDosagem.Percentual
            ? request.ConcentracaoProduto * FatorPercentualParaMgPorMl
            : request.ConcentracaoProduto;

        var doseTotalMg = request.PesoKg * request.DoseRecomendadaMgPorKg;
        var volumeExatoMl = doseTotalMg / concentracaoEfetivaMgPorMl;
        var volumeArredondadoMl = Math.Round(volumeExatoMl, request.CasasDecimais, MidpointRounding.AwayFromZero);

        return Result.Success(new ResultadoDosagemDto(
            PesoKg: request.PesoKg,
            DoseRecomendadaMgPorKg: request.DoseRecomendadaMgPorKg,
            ConcentracaoEfetivaMgPorMl: concentracaoEfetivaMgPorMl,
            DoseTotalMg: doseTotalMg,
            VolumeExatoMl: volumeExatoMl,
            VolumeArredondadoMl: volumeArredondadoMl,
            CasasDecimais: request.CasasDecimais));
    }
}

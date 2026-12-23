using VetApp.Shared.Results;

namespace VetApp.Shared.Contracts.Vacinacao;

/// <summary>
/// Unidade da dose terapêutica recomendada por quilograma de peso vivo.
/// </summary>
public enum UnidadeDoseDosagem
{
    /// <summary>
    /// Dose expressa em miligramas por quilograma (mg/kg).
    /// </summary>
    MgPorKg = 1,

    /// <summary>
    /// Dose expressa em microgramas por quilograma (mcg/kg ou µg/kg), convertida usando 1 mg = 1000 mcg.
    /// </summary>
    McgPorKg = 2
}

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
/// Parâmetros de entrada para o cálculo de dosagem de medicamentos veterinários por concentração.
/// </summary>
/// <param name="PesoKg">Peso vivo do animal em quilogramas (obrigatório, maior que zero).</param>
/// <param name="DoseRecomendadaMgPorKg">Valor numérico da dose terapêutica recomendada na unidade informada em <paramref name="UnidadeDose"/> (obrigatório, maior que zero).</param>
/// <param name="ConcentracaoProduto">Valor numérico da concentração do produto (obrigatório, maior que zero).</param>
/// <param name="UnidadeConcentracao">Unidade da concentração informada (<c>MgPorMl</c> ou <c>Percentual</c>).</param>
/// <param name="CasasDecimais">Quantidade de casas decimais para arredondamento do volume final (0 a 4, padrão 2).</param>
/// <param name="UnidadeDose">Unidade da dose recomendada (<c>MgPorKg</c> ou <c>McgPorKg</c>, padrão <c>MgPorKg</c>).</param>
public sealed record CalculoDosagemRequest(
    decimal PesoKg,
    decimal DoseRecomendadaMgPorKg,
    decimal ConcentracaoProduto,
    UnidadeConcentracaoDosagem UnidadeConcentracao = UnidadeConcentracaoDosagem.MgPorMl,
    int CasasDecimais = 2,
    UnidadeDoseDosagem UnidadeDose = UnidadeDoseDosagem.MgPorKg);

/// <summary>
/// Resultado do cálculo de dosagem por concentração com dose total em miligramas e volume a administrar em mililitros.
/// </summary>
/// <param name="PesoKg">Peso vivo considerado no cálculo (kg).</param>
/// <param name="DoseRecomendadaMgPorKg">Dose terapêutica efetiva normalizada para mg/kg.</param>
/// <param name="ConcentracaoEfetivaMgPorMl">Concentração efetiva do produto convertida para mg/mL.</param>
/// <param name="DoseTotalMg">Dose total de princípio ativo necessária para o animal (mg).</param>
/// <param name="VolumeExatoMl">Volume exato calculado sem arredondamento comercial (mL).</param>
/// <param name="VolumeArredondadoMl">Volume final arredondado conforme a precisão configurada (mL).</param>
/// <param name="CasasDecimais">Quantidade de casas decimais aplicada ao volume arredondado.</param>
/// <param name="UnidadeDose">Unidade original da dose informada pelo usuário (<c>MgPorKg</c> ou <c>McgPorKg</c>).</param>
/// <param name="DoseInformada">Valor original da dose informada antes da normalização para mg/kg.</param>
public sealed record ResultadoDosagemDto(
    decimal PesoKg,
    decimal DoseRecomendadaMgPorKg,
    decimal ConcentracaoEfetivaMgPorMl,
    decimal DoseTotalMg,
    decimal VolumeExatoMl,
    decimal VolumeArredondadoMl,
    int CasasDecimais,
    UnidadeDoseDosagem UnidadeDose = UnidadeDoseDosagem.MgPorKg,
    decimal? DoseInformada = null);

/// <summary>
/// Parâmetros de entrada para cálculo direto pela regra proporcional de bula (ex.: 1 mL para cada 50 kg).
/// </summary>
/// <param name="PesoKg">Peso vivo do animal em quilogramas (obrigatório, maior que zero).</param>
/// <param name="VolumeReferenciaMl">Volume indicado na bula em mililitros (obrigatório, maior que zero).</param>
/// <param name="PesoReferenciaKg">Faixa de peso de referência indicada na bula em quilogramas (obrigatório, maior que zero).</param>
/// <param name="CasasDecimais">Quantidade de casas decimais para arredondamento do volume final (0 a 4, padrão 2).</param>
public sealed record CalculoDosagemProporcionalRequest(
    decimal PesoKg,
    decimal VolumeReferenciaMl,
    decimal PesoReferenciaKg,
    int CasasDecimais = 2);

/// <summary>
/// Resultado do cálculo direto de dosagem pela regra proporcional de bula (<c>mL por X kg</c>).
/// </summary>
/// <param name="PesoKg">Peso vivo considerado no cálculo (kg).</param>
/// <param name="VolumeReferenciaMl">Volume de referência informado pela bula (mL).</param>
/// <param name="PesoReferenciaKg">Peso de referência informado pela bula (kg).</param>
/// <param name="VolumePorKgMl">Proporção unitária equivalente em mililitros por quilograma (mL/kg).</param>
/// <param name="VolumeExatoMl">Volume exato calculado sem arredondamento comercial (mL).</param>
/// <param name="VolumeArredondadoMl">Volume final arredondado conforme a precisão configurada (mL).</param>
/// <param name="CasasDecimais">Quantidade de casas decimais aplicada ao volume arredondado.</param>
public sealed record ResultadoDosagemProporcionalDto(
    decimal PesoKg,
    decimal VolumeReferenciaMl,
    decimal PesoReferenciaKg,
    decimal VolumePorKgMl,
    decimal VolumeExatoMl,
    decimal VolumeArredondadoMl,
    int CasasDecimais);

/// <summary>
/// Contrato do serviço puro de cálculo de dosagem veterinária, reutilizável no backend e 100% offline no Blazor WASM.
/// </summary>
public interface ICalculadoraDosagemService
{
    /// <summary>
    /// Calcula a dose total (mg) e o volume a administrar (mL) com suporte a dose em mg/kg ou mcg/kg
    /// e concentração em mg/mL ou percentual (% → mg/mL).
    /// </summary>
    /// <param name="request">Parâmetros de peso, dose recomendada, concentração e arredondamento.</param>
    /// <returns><see cref="Result{T}"/> com <see cref="ResultadoDosagemDto"/> ou <see cref="ErrorType.Validation"/>.</returns>
    Result<ResultadoDosagemDto> Calcular(CalculoDosagemRequest? request);

    /// <summary>
    /// Calcula o volume a administrar (mL) pela regra proporcional direta da bula (ex.: 1 mL para cada 50 kg).
    /// </summary>
    /// <param name="request">Parâmetros de peso do animal, volume de referência (mL) e peso de referência (kg).</param>
    /// <returns><see cref="Result{T}"/> com <see cref="ResultadoDosagemProporcionalDto"/> ou <see cref="ErrorType.Validation"/>.</returns>
    Result<ResultadoDosagemProporcionalDto> CalcularPorProporcaoBula(CalculoDosagemProporcionalRequest? request);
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

    /// <summary>
    /// Fator de conversão de microgramas para miligramas: 1 mg = 1000 mcg.
    /// </summary>
    public const decimal FatorMcgParaMg = 1000m;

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
                Error.Validation("Dosagem.DoseInvalida", "A dose recomendada deve ser maior que zero."));
        }

        if (request.ConcentracaoProduto <= 0)
        {
            return Result.Failure<ResultadoDosagemDto>(
                Error.Validation("Dosagem.ConcentracaoInvalida", "A concentração do produto deve ser maior que zero."));
        }

        if (!Enum.IsDefined(request.UnidadeDose))
        {
            return Result.Failure<ResultadoDosagemDto>(
                Error.Validation("Dosagem.UnidadeDoseInvalida", "A unidade de dose informada é inválida."));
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

        // Conversão padrão: 1 mg = 1000 mcg (ex.: 200 mcg/kg = 0,2 mg/kg).
        var doseEfetivaMgPorKg = request.UnidadeDose == UnidadeDoseDosagem.McgPorKg
            ? request.DoseRecomendadaMgPorKg / FatorMcgParaMg
            : request.DoseRecomendadaMgPorKg;

        // Conversão padrão: solução a 1% p/v contém 1 g em 100 mL = 1000 mg / 100 mL = 10 mg/mL.
        var concentracaoEfetivaMgPorMl = request.UnidadeConcentracao == UnidadeConcentracaoDosagem.Percentual
            ? request.ConcentracaoProduto * FatorPercentualParaMgPorMl
            : request.ConcentracaoProduto;

        var doseTotalMg = request.PesoKg * doseEfetivaMgPorKg;
        var volumeExatoMl = doseTotalMg / concentracaoEfetivaMgPorMl;
        var volumeArredondadoMl = Math.Round(volumeExatoMl, request.CasasDecimais, MidpointRounding.AwayFromZero);

        return Result.Success(new ResultadoDosagemDto(
            PesoKg: request.PesoKg,
            DoseRecomendadaMgPorKg: doseEfetivaMgPorKg,
            ConcentracaoEfetivaMgPorMl: concentracaoEfetivaMgPorMl,
            DoseTotalMg: doseTotalMg,
            VolumeExatoMl: volumeExatoMl,
            VolumeArredondadoMl: volumeArredondadoMl,
            CasasDecimais: request.CasasDecimais,
            UnidadeDose: request.UnidadeDose,
            DoseInformada: request.DoseRecomendadaMgPorKg));
    }

    /// <inheritdoc />
    public Result<ResultadoDosagemProporcionalDto> CalcularPorProporcaoBula(CalculoDosagemProporcionalRequest? request)
    {
        if (request is null)
        {
            return Result.Failure<ResultadoDosagemProporcionalDto>(
                Error.Validation("Dosagem.RequisicaoObrigatoria", "Os parâmetros do cálculo de dosagem são obrigatórios."));
        }

        if (request.PesoKg <= 0)
        {
            return Result.Failure<ResultadoDosagemProporcionalDto>(
                Error.Validation("Dosagem.PesoInvalido", "O peso do animal deve ser maior que zero."));
        }

        if (request.VolumeReferenciaMl <= 0)
        {
            return Result.Failure<ResultadoDosagemProporcionalDto>(
                Error.Validation("Dosagem.VolumeReferenciaInvalido", "O volume de referência da bula (mL) deve ser maior que zero."));
        }

        if (request.PesoReferenciaKg <= 0)
        {
            return Result.Failure<ResultadoDosagemProporcionalDto>(
                Error.Validation("Dosagem.PesoReferenciaInvalido", "O peso de referência da bula (kg) deve ser maior que zero."));
        }

        if (request.CasasDecimais is < 0 or > 4)
        {
            return Result.Failure<ResultadoDosagemProporcionalDto>(
                Error.Validation("Dosagem.CasasDecimaisInvalidas", "O número de casas decimais deve estar entre 0 e 4."));
        }

        // Multiplica antes de dividir para preservar a máxima precisão decimal (ex.: 100 kg * 1 mL / 30 kg).
        var volumePorKgMl = request.VolumeReferenciaMl / request.PesoReferenciaKg;
        var volumeExatoMl = (request.PesoKg * request.VolumeReferenciaMl) / request.PesoReferenciaKg;
        var volumeArredondadoMl = Math.Round(volumeExatoMl, request.CasasDecimais, MidpointRounding.AwayFromZero);

        return Result.Success(new ResultadoDosagemProporcionalDto(
            PesoKg: request.PesoKg,
            VolumeReferenciaMl: request.VolumeReferenciaMl,
            PesoReferenciaKg: request.PesoReferenciaKg,
            VolumePorKgMl: volumePorKgMl,
            VolumeExatoMl: volumeExatoMl,
            VolumeArredondadoMl: volumeArredondadoMl,
            CasasDecimais: request.CasasDecimais));
    }
}

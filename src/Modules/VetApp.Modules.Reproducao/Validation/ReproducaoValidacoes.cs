using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Reproducao;
using VetApp.Shared.Results;

namespace VetApp.Modules.Reproducao.Validation;

/// <summary>
/// Regras puras de validação e cálculo fisiológico de gestação por espécie do módulo <c>Reproducao</c>.
/// </summary>
public static class ReproducaoValidacoes
{
    /// <summary>
    /// Duração média fisiológica da gestação bovina em dias.
    /// </summary>
    public const int DiasGestacaoBovino = 285;

    /// <summary>
    /// Duração média fisiológica da gestação equina em dias.
    /// </summary>
    public const int DiasGestacaoEquino = 340;

    /// <summary>
    /// Duração média fisiológica da gestação caprina em dias.
    /// </summary>
    public const int DiasGestacaoCaprino = 150;

    /// <summary>
    /// Calcula automaticamente a data prevista de parto a partir da data de cobertura ou inseminação artificial,
    /// considerando o período gestacional médio da espécie.
    /// </summary>
    /// <param name="especie">Espécie da fêmea.</param>
    /// <param name="dataCoberturaOuIa">Data da cobertura natural ou inseminação artificial.</param>
    /// <returns>Data prevista para o parto ou <see langword="null"/> quando a espécie não possui período padrão (<see cref="EspecieAnimal.Outro"/>).</returns>
    public static DateOnly? CalcularDataPrevistaParto(EspecieAnimal especie, DateOnly dataCoberturaOuIa) => especie switch
    {
        EspecieAnimal.Bovino => dataCoberturaOuIa.AddDays(DiasGestacaoBovino),
        EspecieAnimal.Equino => dataCoberturaOuIa.AddDays(DiasGestacaoEquino),
        EspecieAnimal.Caprino => dataCoberturaOuIa.AddDays(DiasGestacaoCaprino),
        _ => null
    };

    /// <summary>
    /// Valida os campos de uma requisição de registro de evento reprodutivo.
    /// </summary>
    /// <param name="request">Requisição de criação do evento reprodutivo.</param>
    /// <returns><see cref="Result.Success()"/> quando válido; caso contrário, <see cref="ErrorType.Validation"/>.</returns>
    public static Result ValidarCriacaoEvento(CriarEventoReprodutivoRequest request)
    {
        if (request.AnimalFemeaId == Guid.Empty)
        {
            return Result.Failure(Error.Validation("Reproducao.FemeaObrigatoria", "O identificador da fêmea é obrigatório."));
        }

        if (!Enum.IsDefined(request.Tipo))
        {
            return Result.Failure(Error.Validation("Reproducao.TipoEventoInvalido", "O tipo de evento reprodutivo informado é inválido."));
        }

        if (request.AnimalReprodutorId.HasValue && request.AnimalReprodutorId.Value == request.AnimalFemeaId)
        {
            return Result.Failure(Error.Validation("Reproducao.ReprodutorIgualFemea", "O reprodutor não pode ser o mesmo animal que a fêmea."));
        }

        if (request.AnimalCriaId.HasValue && request.AnimalCriaId.Value == request.AnimalFemeaId)
        {
            return Result.Failure(Error.Validation("Reproducao.CriaIgualFemea", "A cria vinculada não pode ser a própria fêmea."));
        }

        if (!string.IsNullOrWhiteSpace(request.NomeSemenOuReprodutorExterno) && request.NomeSemenOuReprodutorExterno.Trim().Length > 150)
        {
            return Result.Failure(Error.Validation("Reproducao.ReprodutorExternoMuitoLongo", "O nome do sêmen ou reprodutor externo deve ter no máximo 150 caracteres."));
        }

        if (!string.IsNullOrWhiteSpace(request.MetodoDiagnostico) && request.MetodoDiagnostico.Trim().Length > 100)
        {
            return Result.Failure(Error.Validation("Reproducao.MetodoDiagnosticoMuitoLongo", "O método de diagnóstico deve ter no máximo 100 caracteres."));
        }

        if (!string.IsNullOrWhiteSpace(request.Observacoes) && request.Observacoes.Trim().Length > 500)
        {
            return Result.Failure(Error.Validation("Reproducao.ObservacoesMuitoLongas", "As observações devem ter no máximo 500 caracteres."));
        }

        if (request.Tipo == TipoEventoReprodutivo.DiagnosticoGestacao)
        {
            if (!request.ResultadoGestacao.HasValue || !Enum.IsDefined(request.ResultadoGestacao.Value))
            {
                return Result.Failure(Error.Validation(
                    "Reproducao.ResultadoGestacaoObrigatorio",
                    "Informe o resultado do diagnóstico de gestação (Positivo, Negativo ou Inconclusivo)."));
            }
        }
        else if (request.ResultadoGestacao.HasValue && !Enum.IsDefined(request.ResultadoGestacao.Value))
        {
            return Result.Failure(Error.Validation("Reproducao.ResultadoGestacaoInvalido", "O resultado de gestação informado é inválido."));
        }

        if (request.DataPrevistaParto.HasValue && request.DataPrevistaParto.Value < request.DataEvento)
        {
            return Result.Failure(Error.Validation(
                "Reproducao.DataPrevistaInvalida",
                "A data prevista para o parto não pode ser anterior à data do evento."));
        }

        return Result.Success();
    }
}

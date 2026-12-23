using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Contracts.Manejo;
using VetApp.Shared.Results;

namespace VetApp.Modules.Manejo.Validation;

/// <summary>
/// Regras de validação puras do módulo <c>Manejo</c> para lotes, piquetes, ações coletivas e pesagens.
/// </summary>
public static class ManejoValidacoes
{
    /// <summary>
    /// Limiar percentual padrão de queda de peso entre pesagens consecutivas para disparo de alerta de perda atípica.
    /// </summary>
    public const decimal LimiarPerdaPercentualPadrao = 5m;

    /// <summary>
    /// Valida os campos de criação ou atualização de um lote/piquete.
    /// </summary>
    /// <param name="nome">Nome do lote.</param>
    /// <param name="piqueteLocalizacao">Descrição do piquete ou localização (opcional).</param>
    /// <param name="especiePredominante">Espécie predominante (opcional).</param>
    /// <param name="observacoes">Observações complementares (opcional).</param>
    /// <returns><see cref="Result.Success()"/> quando válido; caso contrário, <see cref="ErrorType.Validation"/>.</returns>
    public static Result ValidarLote(
        string? nome,
        string? piqueteLocalizacao,
        EspecieAnimal? especiePredominante,
        string? observacoes)
    {
        var nomeNormalizado = nome?.Trim();
        if (string.IsNullOrWhiteSpace(nomeNormalizado))
        {
            return Result.Failure(Error.Validation("Manejo.NomeLoteObrigatorio", "O nome do lote é obrigatório."));
        }

        if (nomeNormalizado.Length > 120)
        {
            return Result.Failure(Error.Validation("Manejo.NomeLoteMuitoLongo", "O nome do lote deve ter no máximo 120 caracteres."));
        }

        if (!string.IsNullOrWhiteSpace(piqueteLocalizacao) && piqueteLocalizacao.Trim().Length > 150)
        {
            return Result.Failure(Error.Validation("Manejo.PiqueteMuitoLongo", "A descrição do piquete/localização deve ter no máximo 150 caracteres."));
        }

        if (especiePredominante.HasValue && !Enum.IsDefined(especiePredominante.Value))
        {
            return Result.Failure(Error.Validation("Manejo.EspeciePredominanteInvalida", "A espécie predominante informada é inválida."));
        }

        if (!string.IsNullOrWhiteSpace(observacoes) && observacoes.Trim().Length > 500)
        {
            return Result.Failure(Error.Validation("Manejo.ObservacoesMuitoLongas", "As observações devem ter no máximo 500 caracteres."));
        }

        return Result.Success();
    }

    /// <summary>
    /// Valida os dados de uma pesagem individual de animal.
    /// </summary>
    /// <param name="pesoKg">Peso informado em quilogramas.</param>
    /// <param name="dataPesagem">Data da pesagem.</param>
    /// <param name="observacoes">Observações opcionais.</param>
    /// <param name="hoje">Data atual de referência para bloquear datas futuras.</param>
    /// <returns><see cref="Result.Success()"/> quando válido; caso contrário, <see cref="ErrorType.Validation"/>.</returns>
    public static Result ValidarPesagem(
        decimal pesoKg,
        DateOnly dataPesagem,
        string? observacoes,
        DateOnly hoje)
    {
        if (pesoKg <= 0m)
        {
            return Result.Failure(Error.Validation("Manejo.PesoInvalido", "O peso da pesagem deve ser maior que zero."));
        }

        if (dataPesagem == default)
        {
            return Result.Failure(Error.Validation("Manejo.DataPesagemObrigatoria", "A data da pesagem é obrigatória."));
        }

        if (dataPesagem > hoje)
        {
            return Result.Failure(Error.Validation("Manejo.DataPesagemFutura", "A data da pesagem não pode ser futura."));
        }

        if (!string.IsNullOrWhiteSpace(observacoes) && observacoes.Trim().Length > 500)
        {
            return Result.Failure(Error.Validation("Manejo.ObservacoesMuitoLongas", "As observações devem ter no máximo 500 caracteres."));
        }

        return Result.Success();
    }

    /// <summary>
    /// Valida a requisição de pesagem coletiva de um lote (peso individual por animal ou peso médio estimado).
    /// </summary>
    /// <param name="request">Payload de pesagem em lote.</param>
    /// <param name="hoje">Data atual de referência.</param>
    /// <returns><see cref="Result.Success()"/> quando válido; caso contrário, <see cref="ErrorType.Validation"/>.</returns>
    public static Result ValidarPesagensLote(RegistrarPesagensLoteRequest? request, DateOnly hoje)
    {
        if (request is null)
        {
            return Result.Failure(Error.Validation("Manejo.RequisicaoObrigatoria", "Os dados da pesagem em lote são obrigatórios."));
        }

        if (request.DataPesagem == default)
        {
            return Result.Failure(Error.Validation("Manejo.DataPesagemObrigatoria", "A data da pesagem é obrigatória."));
        }

        if (request.DataPesagem > hoje)
        {
            return Result.Failure(Error.Validation("Manejo.DataPesagemFutura", "A data da pesagem não pode ser futura."));
        }

        if (!string.IsNullOrWhiteSpace(request.Observacoes) && request.Observacoes.Trim().Length > 500)
        {
            return Result.Failure(Error.Validation("Manejo.ObservacoesMuitoLongas", "As observações devem ter no máximo 500 caracteres."));
        }

        var possuiIndividuais = request.PesagensIndividuais is { Count: > 0 };
        var possuiPesoMedio = request.PesoMedioEstimadoKg.HasValue;

        if (!possuiIndividuais && !possuiPesoMedio)
        {
            return Result.Failure(Error.Validation(
                "Manejo.PesagemLoteSemValores",
                "Informe pesagens individuais ou um peso médio estimado para o lote."));
        }

        if (possuiPesoMedio && request.PesoMedioEstimadoKg!.Value <= 0m)
        {
            return Result.Failure(Error.Validation("Manejo.PesoInvalido", "O peso médio estimado deve ser maior que zero."));
        }

        if (possuiIndividuais)
        {
            foreach (var item in request.PesagensIndividuais!)
            {
                if (item.AnimalId == Guid.Empty)
                {
                    return Result.Failure(Error.Validation("Manejo.AnimalIdInvalido", "Todos os itens da pesagem em lote devem informar um animal válido."));
                }

                if (item.PesoKg <= 0m)
                {
                    return Result.Failure(Error.Validation("Manejo.PesoInvalido", "Todos os pesos individuais devem ser maiores que zero."));
                }

                if (!string.IsNullOrWhiteSpace(item.Observacoes) && item.Observacoes.Trim().Length > 500)
                {
                    return Result.Failure(Error.Validation("Manejo.ObservacoesMuitoLongas", "As observações individuais devem ter no máximo 500 caracteres."));
                }
            }
        }

        return Result.Success();
    }
}

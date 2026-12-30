using VetApp.Shared.Contracts.Agenda;
using VetApp.Shared.Results;

namespace VetApp.Modules.Agenda.Validation;

/// <summary>
/// Regras puras de validação do módulo <c>Agenda</c>.
/// </summary>
public static class AgendaValidacoes
{
    /// <summary>
    /// Valida título, descrição, local e intervalo temporal de um agendamento de visita.
    /// </summary>
    /// <param name="titulo">Título da visita.</param>
    /// <param name="descricao">Descrição opcional.</param>
    /// <param name="localPropriedade">Local opcional.</param>
    /// <param name="inicioUtc">Data/hora UTC de início.</param>
    /// <param name="fimUtc">Data/hora UTC de término.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou erro de validação.</returns>
    public static Result ValidarVisita(
        string? titulo,
        string? descricao,
        string? localPropriedade,
        DateTime inicioUtc,
        DateTime fimUtc)
    {
        if (string.IsNullOrWhiteSpace(titulo))
        {
            return Result.Failure(Error.Validation(
                "Agenda.TituloObrigatorio",
                "O título da visita é obrigatório."));
        }

        if (titulo.Trim().Length > 150)
        {
            return Result.Failure(Error.Validation(
                "Agenda.TituloMuitoLongo",
                "O título da visita deve ter no máximo 150 caracteres."));
        }

        if (descricao is { Length: > 500 })
        {
            return Result.Failure(Error.Validation(
                "Agenda.DescricaoMuitoLonga",
                "A descrição da visita deve ter no máximo 500 caracteres."));
        }

        if (localPropriedade is { Length: > 300 })
        {
            return Result.Failure(Error.Validation(
                "Agenda.LocalMuitoLongo",
                "O local da propriedade deve ter no máximo 300 caracteres."));
        }

        if (fimUtc <= inicioUtc)
        {
            return Result.Failure(Error.Validation(
                "Agenda.IntervaloInvalido",
                "A data/hora de término deve ser posterior à data/hora de início."));
        }

        return Result.Success();
    }

    /// <summary>
    /// Valida se o status de visita informado pertence ao enum <see cref="StatusVisita"/>.
    /// </summary>
    /// <param name="status">Status informado.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou erro de validação.</returns>
    public static Result ValidarStatus(StatusVisita status)
    {
        if (!Enum.IsDefined(status))
        {
            return Result.Failure(Error.Validation(
                "Agenda.StatusInvalido",
                "O status informado para a visita é inválido."));
        }

        return Result.Success();
    }
}

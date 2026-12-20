using VetApp.Shared.Contracts.Animais;
using VetApp.Shared.Results;

namespace VetApp.Modules.Animais.Validation;

/// <summary>
/// Regras de validação puras do domínio de cadastro e manutenção de animais de grande porte.
/// </summary>
public static class AnimaisValidacoes
{
    /// <summary>
    /// Valida os campos obrigatórios, limites de tamanho e restrições numéricas de um animal.
    /// </summary>
    /// <param name="nome">Nome ou identificação do animal.</param>
    /// <param name="especie">Espécie do animal.</param>
    /// <param name="raca">Raça informada (opcional).</param>
    /// <param name="idadeMeses">Idade aproximada em meses (opcional).</param>
    /// <param name="tamanhoCm">Tamanho/altura em centímetros (opcional).</param>
    /// <param name="pesoKg">Peso em quilogramas (opcional).</param>
    /// <param name="alimentacao">Descrição da alimentação (opcional).</param>
    /// <param name="ambienteVive">Descrição do ambiente (opcional).</param>
    /// <returns><see cref="Result.Success()"/> quando válido; caso contrário, <see cref="ErrorType.Validation"/>.</returns>
    public static Result ValidarDadosAnimal(
        string? nome,
        EspecieAnimal especie,
        string? raca,
        int? idadeMeses,
        decimal? tamanhoCm,
        decimal? pesoKg,
        string? alimentacao,
        string? ambienteVive)
    {
        var nomeNormalizado = nome?.Trim();
        if (string.IsNullOrWhiteSpace(nomeNormalizado))
        {
            return Result.Failure(Error.Validation("Animais.NomeObrigatorio", "O nome do animal é obrigatório."));
        }

        if (nomeNormalizado.Length > 100)
        {
            return Result.Failure(Error.Validation("Animais.NomeMuitoLongo", "O nome do animal deve ter no máximo 100 caracteres."));
        }

        if (!Enum.IsDefined(especie))
        {
            return Result.Failure(Error.Validation("Animais.EspecieInvalida", "A espécie informada é inválida."));
        }

        if (!string.IsNullOrWhiteSpace(raca) && raca.Trim().Length > 80)
        {
            return Result.Failure(Error.Validation("Animais.RacaMuitoLonga", "A raça deve ter no máximo 80 caracteres."));
        }

        if (idadeMeses.HasValue && idadeMeses.Value < 0)
        {
            return Result.Failure(Error.Validation("Animais.IdadeInvalida", "A idade em meses não pode ser negativa."));
        }

        if (tamanhoCm.HasValue && tamanhoCm.Value <= 0)
        {
            return Result.Failure(Error.Validation("Animais.TamanhoInvalido", "O tamanho em centímetros deve ser maior que zero."));
        }

        if (pesoKg.HasValue && pesoKg.Value <= 0)
        {
            return Result.Failure(Error.Validation("Animais.PesoInvalido", "O peso em quilogramas deve ser maior que zero."));
        }

        if (!string.IsNullOrWhiteSpace(alimentacao) && alimentacao.Trim().Length > 300)
        {
            return Result.Failure(Error.Validation("Animais.AlimentacaoMuitoLonga", "A descrição de alimentação deve ter no máximo 300 caracteres."));
        }

        if (!string.IsNullOrWhiteSpace(ambienteVive) && ambienteVive.Trim().Length > 300)
        {
            return Result.Failure(Error.Validation("Animais.AmbienteMuitoLongo", "A descrição do ambiente deve ter no máximo 300 caracteres."));
        }

        return Result.Success();
    }
}

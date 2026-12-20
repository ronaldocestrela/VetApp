using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Results;

namespace VetApp.Modules.AtendimentoClinico.Validation;

/// <summary>
/// Regras de validação puras para criação de uma Ficha de Atendimento Clínico de Grandes Animais.
/// </summary>
public static class AtendimentoClinicoValidacoes
{
    private const int MaxQueixaPrincipal = 1000;
    private const int MaxHistoricoPregresso = 2000;
    private const int MaxFormaContencao = 300;
    private const int MaxCampoVital = 200;
    private const int MaxTpc = 100;
    private const int MaxCampoExameSistema = 1000;
    private const int MaxSuspeitaOuExames = 2000;
    private const int MaxPrognostico = 1000;
    private const int MaxPrescricao = 3000;

    /// <summary>
    /// Valida todos os campos informados na requisição de criação de atendimento clínico.
    /// </summary>
    /// <param name="request">Dados enviados para criação da ficha clínica.</param>
    /// <returns><see cref="Result.Success()"/> quando válido; caso contrário, falha de validação tipada.</returns>
    public static Result ValidarCriacao(CriarAtendimentoClinicoRequest request)
    {
        if (request is null)
        {
            return Result.Failure(Error.Validation(
                "AtendimentoClinico.RequisicaoObrigatoria",
                "Os dados do atendimento clínico são obrigatórios."));
        }

        if (request.AnimalId == Guid.Empty)
        {
            return Result.Failure(Error.Validation(
                "AtendimentoClinico.AnimalObrigatorio",
                "O identificador do animal é obrigatório."));
        }

        if (string.IsNullOrWhiteSpace(request.QueixaPrincipal))
        {
            return Result.Failure(Error.Validation(
                "AtendimentoClinico.QueixaPrincipalObrigatoria",
                "A queixa principal é obrigatória."));
        }

        if (request.QueixaPrincipal.Trim().Length > MaxQueixaPrincipal)
        {
            return Result.Failure(Error.Validation(
                "AtendimentoClinico.QueixaPrincipalLonga",
                $"A queixa principal deve ter no máximo {MaxQueixaPrincipal} caracteres."));
        }

        if (ExcedeLimite(request.HistoricoMedicoPregresso, MaxHistoricoPregresso))
        {
            return Result.Failure(Error.Validation(
                "AtendimentoClinico.HistoricoPregressoLongo",
                $"O histórico médico pregresso deve ter no máximo {MaxHistoricoPregresso} caracteres."));
        }

        if (ExcedeLimite(request.FormaContencao, MaxFormaContencao))
        {
            return Result.Failure(Error.Validation(
                "AtendimentoClinico.FormaContencaoLonga",
                $"A forma de contenção deve ter no máximo {MaxFormaContencao} caracteres."));
        }

        // Validação de enums opcionais quando preenchidos.
        if (!EnumValidoSeInformado(request.Temperamento)
            || !EnumValidoSeInformado(request.NivelConsciencia)
            || !EnumValidoSeInformado(request.Postura)
            || !EnumValidoSeInformado(request.EstadoNutricional)
            || !EnumValidoSeInformado(request.ClassificacaoFC)
            || !EnumValidoSeInformado(request.ClassificacaoFR)
            || !EnumValidoSeInformado(request.ClassificacaoTemp))
        {
            return Result.Failure(Error.Validation(
                "AtendimentoClinico.EnumInvalido",
                "Um ou mais campos de classificação clínica possuem valor inválido."));
        }

        // Faixas fisiológicas plausíveis para grandes animais (evita erros de digitação grosseiros em campo).
        if (request.FrequenciaCardiacaBpm is < 1 or > 300)
        {
            return Result.Failure(Error.Validation(
                "AtendimentoClinico.FrequenciaCardiacaInvalida",
                "A frequência cardíaca deve estar entre 1 e 300 bpm."));
        }

        if (request.FrequenciaRespiratoriaMpm is < 1 or > 200)
        {
            return Result.Failure(Error.Validation(
                "AtendimentoClinico.FrequenciaRespiratoriaInvalida",
                "A frequência respiratória deve estar entre 1 e 200 mpm."));
        }

        if (request.TemperaturaCelsius is < 25.0m or > 46.0m)
        {
            return Result.Failure(Error.Validation(
                "AtendimentoClinico.TemperaturaInvalida",
                "A temperatura corporal deve estar entre 25,0 °C e 46,0 °C."));
        }

        if (ExcedeLimite(request.Hidratacao, MaxCampoVital)
            || ExcedeLimite(request.Mucosa, MaxCampoVital)
            || ExcedeLimite(request.GloboOcular, MaxCampoVital)
            || ExcedeLimite(request.Comportamento, MaxCampoVital)
            || ExcedeLimite(request.Pulso, MaxCampoVital)
            || ExcedeLimite(request.TempoPreenchimentoCapilar, MaxTpc))
        {
            return Result.Failure(Error.Validation(
                "AtendimentoClinico.FuncaoVitalLonga",
                "Um ou mais campos de funções vitais excedem o limite máximo de caracteres."));
        }

        if (request.ExamesSistemas is { Count: > 0 })
        {
            var sistemasVistos = new HashSet<SistemaCorporal>();
            foreach (var exame in request.ExamesSistemas)
            {
                if (!Enum.IsDefined(exame.Sistema))
                {
                    return Result.Failure(Error.Validation(
                        "AtendimentoClinico.EnumInvalido",
                        "O sistema corporal informado no exame físico é inválido."));
                }

                if (!sistemasVistos.Add(exame.Sistema))
                {
                    return Result.Failure(Error.Validation(
                        "AtendimentoClinico.SistemaDuplicado",
                        $"O sistema corporal '{exame.Sistema}' foi informado mais de uma vez na mesma ficha."));
                }

                if (ExcedeLimite(exame.Inspecao, MaxCampoExameSistema)
                    || ExcedeLimite(exame.Ausculta, MaxCampoExameSistema)
                    || ExcedeLimite(exame.Palpacao, MaxCampoExameSistema)
                    || ExcedeLimite(exame.Percussao, MaxCampoExameSistema))
                {
                    return Result.Failure(Error.Validation(
                        "AtendimentoClinico.ExameSistemaLongo",
                        $"Os campos do exame do sistema '{exame.Sistema}' devem ter no máximo {MaxCampoExameSistema} caracteres."));
                }
            }
        }

        if (ExcedeLimite(request.SuspeitaClinica, MaxSuspeitaOuExames)
            || ExcedeLimite(request.ExamesComplementares, MaxSuspeitaOuExames)
            || ExcedeLimite(request.Prognostico, MaxPrognostico)
            || ExcedeLimite(request.PrescricaoTratamentos, MaxPrescricao))
        {
            return Result.Failure(Error.Validation(
                "AtendimentoClinico.ConclusaoLonga",
                "Um ou mais campos da conclusão clínica excedem o limite máximo de caracteres."));
        }

        return Result.Success();
    }

    private static bool ExcedeLimite(string? valor, int limite)
        => !string.IsNullOrWhiteSpace(valor) && valor.Trim().Length > limite;

    private static bool EnumValidoSeInformado<TEnum>(TEnum? valor) where TEnum : struct, Enum
        => !valor.HasValue || Enum.IsDefined(valor.Value);
}

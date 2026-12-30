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

    /// <summary>
    /// Valida os dados de um identificador físico (brinco, RFID, marca, tatuagem ou registro genealógico).
    /// </summary>
    /// <param name="tipo">Tipo do identificador físico.</param>
    /// <param name="codigo">Código informado.</param>
    /// <returns><see cref="Result.Success()"/> quando válido; caso contrário, <see cref="ErrorType.Validation"/>.</returns>
    public static Result ValidarIdentificador(TipoIdentificadorFisico tipo, string? codigo)
    {
        if (!Enum.IsDefined(tipo))
        {
            return Result.Failure(Error.Validation("Animais.IdentificadorTipoInvalido", "O tipo de identificador físico informado é inválido."));
        }

        var normalizado = codigo?.Trim();
        if (string.IsNullOrWhiteSpace(normalizado))
        {
            return Result.Failure(Error.Validation("Animais.IdentificadorCodigoObrigatorio", "O código do identificador físico é obrigatório."));
        }

        if (normalizado.Length > 80)
        {
            return Result.Failure(Error.Validation("Animais.IdentificadorCodigoMuitoLongo", "O código do identificador físico deve ter no máximo 80 caracteres."));
        }

        return Result.Success();
    }

    /// <summary>
    /// Normaliza um código de identificador físico para comparação e unicidade case-insensitive.
    /// </summary>
    /// <param name="codigo">Código original informado.</param>
    /// <returns>Código aparado e em maiúsculo invariante.</returns>
    public static string NormalizarCodigoIdentificador(string codigo) =>
        codigo.Trim().ToUpperInvariant();

    /// <summary>
    /// Valida os metadados de um documento sanitário oficial (Mormo, AIE, GTA ou certificado).
    /// </summary>
    /// <param name="request">Metadados do documento oficial.</param>
    /// <returns><see cref="Result.Success()"/> quando válido; caso contrário, <see cref="ErrorType.Validation"/>.</returns>
    public static Result ValidarDocumentoOficial(CriarDocumentoSanitarioOficialRequest request)
    {
        if (!Enum.IsDefined(request.Tipo))
        {
            return Result.Failure(Error.Validation("Animais.DocumentoTipoInvalido", "O tipo de documento sanitário oficial é inválido."));
        }

        if (!Enum.IsDefined(request.Resultado))
        {
            return Result.Failure(Error.Validation("Animais.DocumentoResultadoInvalido", "O resultado do documento sanitário oficial é inválido."));
        }

        var numero = request.NumeroDocumento?.Trim();
        if (string.IsNullOrWhiteSpace(numero))
        {
            return Result.Failure(Error.Validation("Animais.DocumentoNumeroObrigatorio", "O número do documento sanitário oficial é obrigatório."));
        }

        if (numero.Length > 80)
        {
            return Result.Failure(Error.Validation("Animais.DocumentoNumeroMuitoLongo", "O número do documento deve ter no máximo 80 caracteres."));
        }

        var orgao = request.LaboratorioOrgaoEmissor?.Trim();
        if (string.IsNullOrWhiteSpace(orgao))
        {
            return Result.Failure(Error.Validation("Animais.DocumentoEmissorObrigatorio", "O laboratório ou órgão emissor é obrigatório."));
        }

        if (orgao.Length > 150)
        {
            return Result.Failure(Error.Validation("Animais.DocumentoEmissorMuitoLongo", "O laboratório ou órgão emissor deve ter no máximo 150 caracteres."));
        }

        if (request.DataValidade.HasValue && request.DataValidade.Value < request.DataEmissao)
        {
            return Result.Failure(Error.Validation("Animais.DocumentoValidadeInvalida", "A data de validade não pode ser anterior à data de emissão."));
        }

        return Result.Success();
    }

    /// <summary>
    /// Calcula o status de validade e os dias restantes de um documento sanitário oficial em relação à data de referência.
    /// </summary>
    /// <param name="dataValidade">Data de validade do documento, quando definida.</param>
    /// <param name="dataReferencia">Data atual de referência.</param>
    /// <param name="janelaAlertaDias">Dias de antecedência para classificar como <see cref="StatusValidadeDocumentoOficial.Vencendo"/> (padrão: 30 dias).</param>
    /// <returns>Tupla com o <see cref="StatusValidadeDocumentoOficial"/> e a quantidade de dias restantes.</returns>
    public static (StatusValidadeDocumentoOficial Status, int? DiasRestantes) CalcularStatusValidadeDocumento(
        DateOnly? dataValidade,
        DateOnly dataReferencia,
        int janelaAlertaDias = 30)
    {
        if (!dataValidade.HasValue)
        {
            return (StatusValidadeDocumentoOficial.SemValidade, null);
        }

        var dias = dataValidade.Value.DayNumber - dataReferencia.DayNumber;
        if (dias < 0)
        {
            return (StatusValidadeDocumentoOficial.Vencido, dias);
        }

        if (dias <= janelaAlertaDias)
        {
            return (StatusValidadeDocumentoOficial.Vencendo, dias);
        }

        return (StatusValidadeDocumentoOficial.Valido, dias);
    }

    /// <summary>
    /// Valida os campos opcionais de genealogia (pedigree) e desempenho de cria de um animal.
    /// </summary>
    /// <param name="paiId">Identificador do pai cadastrado.</param>
    /// <param name="maeId">Identificador da mãe cadastrada.</param>
    /// <param name="nomePaiExterno">Nome do pai externo.</param>
    /// <param name="nomeMaeExterno">Nome da mãe externa.</param>
    /// <param name="linhagemGenetica">Linhagem genética.</param>
    /// <param name="pesoNascimentoKg">Peso ao nascimento em kg.</param>
    /// <param name="dataNascimento">Data de nascimento.</param>
    /// <param name="pesoDesmamaKg">Peso à desmama em kg.</param>
    /// <param name="dataDesmama">Data de desmama.</param>
    /// <returns><see cref="Result.Success()"/> quando válido; caso contrário, <see cref="ErrorType.Validation"/>.</returns>
    public static Result ValidarGenealogiaECria(
        Guid? paiId,
        Guid? maeId,
        string? nomePaiExterno,
        string? nomeMaeExterno,
        string? linhagemGenetica,
        decimal? pesoNascimentoKg,
        DateOnly? dataNascimento,
        decimal? pesoDesmamaKg,
        DateOnly? dataDesmama)
    {
        if (paiId.HasValue && maeId.HasValue && paiId.Value == maeId.Value)
        {
            return Result.Failure(Error.Validation("Animais.PaiIgualAMae", "O pai e a mãe do animal não podem ser o mesmo registro."));
        }

        if (!string.IsNullOrWhiteSpace(nomePaiExterno) && nomePaiExterno.Trim().Length > 120)
        {
            return Result.Failure(Error.Validation("Animais.NomePaiExternoMuitoLongo", "O nome do pai externo deve ter no máximo 120 caracteres."));
        }

        if (!string.IsNullOrWhiteSpace(nomeMaeExterno) && nomeMaeExterno.Trim().Length > 120)
        {
            return Result.Failure(Error.Validation("Animais.NomeMaeExternoMuitoLongo", "O nome da mãe externa deve ter no máximo 120 caracteres."));
        }

        if (!string.IsNullOrWhiteSpace(linhagemGenetica) && linhagemGenetica.Trim().Length > 150)
        {
            return Result.Failure(Error.Validation("Animais.LinhagemGeneticaMuitoLonga", "A linhagem genética deve ter no máximo 150 caracteres."));
        }

        if (pesoNascimentoKg.HasValue && pesoNascimentoKg.Value <= 0)
        {
            return Result.Failure(Error.Validation("Animais.PesoNascimentoInvalido", "O peso ao nascimento deve ser maior que zero."));
        }

        if (pesoDesmamaKg.HasValue && pesoDesmamaKg.Value <= 0)
        {
            return Result.Failure(Error.Validation("Animais.PesoDesmamaInvalido", "O peso à desmama deve ser maior que zero."));
        }

        if (dataNascimento.HasValue && dataDesmama.HasValue && dataDesmama.Value < dataNascimento.Value)
        {
            return Result.Failure(Error.Validation("Animais.DataDesmamaInvalida", "A data de desmama não pode ser anterior à data de nascimento."));
        }

        return Result.Success();
    }
}

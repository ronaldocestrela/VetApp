using System.Security.Cryptography;
using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Results;

namespace VetApp.Modules.AtendimentoClinico.Validation;

/// <summary>
/// Regras puras de validação e geração de código de verificação para documentos clínicos (Receita, Laudo e Atestado).
/// </summary>
public static class DocumentoClinicoValidacoes
{
    // Alfabeto Base32 legível sem caracteres ambíguos (O, 0, I, 1, L).
    private const string AlfabetoVerificacao = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    /// <summary>
    /// Valida a requisição de emissão de um documento clínico conforme seu <see cref="TipoDocumentoClinico"/>.
    /// </summary>
    /// <param name="request">Dados do documento a emitir.</param>
    /// <returns><see cref="Result"/> indicando sucesso ou o primeiro erro de validação encontrado.</returns>
    public static Result ValidarEmissao(EmitirDocumentoClinicoRequest? request)
    {
        if (request is null)
        {
            return Result.Failure(
                Error.Validation("DocumentoClinico.RequisicaoObrigatoria", "Os dados do documento clínico são obrigatórios."));
        }

        if (request.AnimalId == Guid.Empty)
        {
            return Result.Failure(
                Error.Validation("DocumentoClinico.AnimalObrigatorio", "Informe o animal para emissão do documento clínico."));
        }

        if (!Enum.IsDefined(request.Tipo))
        {
            return Result.Failure(
                Error.Validation("DocumentoClinico.TipoInvalido", "O tipo de documento clínico informado não é válido."));
        }

        return request.Tipo switch
        {
            TipoDocumentoClinico.Receita => ValidarReceita(request.Receita),
            TipoDocumentoClinico.Laudo => ValidarLaudo(request.Laudo),
            TipoDocumentoClinico.Atestado => ValidarAtestado(request.Atestado),
            _ => Result.Failure(Error.Validation("DocumentoClinico.TipoInvalido", "Tipo de documento não suportado."))
        };
    }

    /// <summary>
    /// Gera um código curto único e criptograficamente aleatório no formato <c>XXXX-XXXX-XXXX</c>.
    /// </summary>
    /// <returns>Código alfanumérico de 12 caracteres agrupados em blocos de 4.</returns>
    public static string GerarCodigoVerificacao()
    {
        Span<char> chars = stackalloc char[14];
        var destino = 0;

        for (var i = 0; i < 12; i++)
        {
            if (i is 4 or 8)
            {
                chars[destino++] = '-';
            }

            var idx = RandomNumberGenerator.GetInt32(AlfabetoVerificacao.Length);
            chars[destino++] = AlfabetoVerificacao[idx];
        }

        return new string(chars);
    }

    /// <summary>
    /// Normaliza um código de verificação informado pelo usuário (trim e maiúsculas).
    /// </summary>
    /// <param name="codigo">Código bruto recebido na rota ou formulário.</param>
    /// <returns>Código normalizado.</returns>
    public static string NormalizarCodigoVerificacao(string? codigo) =>
        string.IsNullOrWhiteSpace(codigo) ? string.Empty : codigo.Trim().ToUpperInvariant();

    /// <summary>
    /// Gera o nome padronizado do arquivo PDF para download/compartilhamento de um documento clínico.
    /// </summary>
    /// <param name="tipo">Tipo do documento.</param>
    /// <param name="nomeAnimal">Nome do animal.</param>
    /// <param name="dataEmissaoUtc">Data/hora UTC de emissão.</param>
    /// <returns>Nome de arquivo seguro com extensão <c>.pdf</c>.</returns>
    public static string GerarNomeArquivoPdf(
        TipoDocumentoClinico tipo,
        string nomeAnimal,
        DateTimeOffset dataEmissaoUtc)
    {
        var prefixo = tipo switch
        {
            TipoDocumentoClinico.Receita => "receita",
            TipoDocumentoClinico.Laudo => "laudo",
            TipoDocumentoClinico.Atestado => "atestado",
            _ => "documento"
        };

        var nomeFicha = PdfArquivoHelper.GerarNomeArquivo(nomeAnimal, dataEmissaoUtc.UtcDateTime);
        return nomeFicha.Replace("ficha-clinica-", $"{prefixo}-", StringComparison.Ordinal);
    }

    private static Result ValidarReceita(ConteudoReceitaDto? receita)
    {
        if (receita is null || receita.Itens is null || receita.Itens.Count == 0)
        {
            return Result.Failure(
                Error.Validation("DocumentoClinico.ReceitaSemItens", "A receita deve conter ao menos um medicamento prescrito."));
        }

        if (receita.ValidadeDias.HasValue && (receita.ValidadeDias.Value < 1 || receita.ValidadeDias.Value > 365))
        {
            return Result.Failure(
                Error.Validation("DocumentoClinico.ValidadeReceitaInvalida", "A validade da receita deve estar entre 1 e 365 dias."));
        }

        if (receita.OrientacoesGerais?.Length > 2000)
        {
            return Result.Failure(
                Error.Validation("DocumentoClinico.OrientacoesMuitoLongas", "As orientações gerais devem ter no máximo 2000 caracteres."));
        }

        foreach (var item in receita.Itens)
        {
            if (string.IsNullOrWhiteSpace(item.Medicamento) || item.Medicamento.Trim().Length > 180)
            {
                return Result.Failure(
                    Error.Validation("DocumentoClinico.MedicamentoObrigatorio", "Todos os itens da receita devem informar o medicamento (até 180 caracteres)."));
            }

            if (string.IsNullOrWhiteSpace(item.Dosagem) || item.Dosagem.Trim().Length > 150)
            {
                return Result.Failure(
                    Error.Validation("DocumentoClinico.DosagemObrigatoria", "Todos os itens da receita devem informar a dosagem/posologia (até 150 caracteres)."));
            }
        }

        return Result.Success();
    }

    private static Result ValidarLaudo(ConteudoLaudoDto? laudo)
    {
        if (laudo is null)
        {
            return Result.Failure(
                Error.Validation("DocumentoClinico.LaudoObrigatorio", "Informe os dados do laudo clínico."));
        }

        if (string.IsNullOrWhiteSpace(laudo.Titulo) || laudo.Titulo.Trim().Length > 200)
        {
            return Result.Failure(
                Error.Validation("DocumentoClinico.LaudoTituloObrigatorio", "O título do laudo é obrigatório (até 200 caracteres)."));
        }

        if (string.IsNullOrWhiteSpace(laudo.HistoricoAchados) || laudo.HistoricoAchados.Trim().Length > 3000)
        {
            return Result.Failure(
                Error.Validation("DocumentoClinico.LaudoAchadosObrigatorios", "O histórico e achados clínicos são obrigatórios (até 3000 caracteres)."));
        }

        if (string.IsNullOrWhiteSpace(laudo.ConclusaoTecnica) || laudo.ConclusaoTecnica.Trim().Length > 2000)
        {
            return Result.Failure(
                Error.Validation("DocumentoClinico.LaudoConclusaoObrigatoria", "A conclusão técnica do laudo é obrigatória (até 2000 caracteres)."));
        }

        return Result.Success();
    }

    private static Result ValidarAtestado(ConteudoAtestadoDto? atestado)
    {
        if (atestado is null)
        {
            return Result.Failure(
                Error.Validation("DocumentoClinico.AtestadoObrigatorio", "Informe os dados do atestado veterinário."));
        }

        if (string.IsNullOrWhiteSpace(atestado.Finalidade) || atestado.Finalidade.Trim().Length > 200)
        {
            return Result.Failure(
                Error.Validation("DocumentoClinico.AtestadoFinalidadeObrigatoria", "A finalidade do atestado é obrigatória (até 200 caracteres)."));
        }

        if (string.IsNullOrWhiteSpace(atestado.TextoDeclaratorio) || atestado.TextoDeclaratorio.Trim().Length > 3000)
        {
            return Result.Failure(
                Error.Validation("DocumentoClinico.AtestadoTextoObrigatorio", "O texto declaratório do atestado é obrigatório (até 3000 caracteres)."));
        }

        return Result.Success();
    }
}

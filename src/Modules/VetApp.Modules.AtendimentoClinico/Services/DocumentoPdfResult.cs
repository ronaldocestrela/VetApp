namespace VetApp.Modules.AtendimentoClinico.Services;

/// <summary>
/// Representa o resultado binário de um documento PDF gerado para uma Ficha de Atendimento Clínico.
/// </summary>
/// <param name="Conteudo">Bytes do documento PDF pronto para download ou compartilhamento.</param>
/// <param name="NomeArquivo">Nome amigável sugerido para o arquivo (ex.: <c>atendimento-estrela-20261220.pdf</c>).</param>
/// <param name="ContentType">Tipo MIME do arquivo (padrão <c>application/pdf</c>).</param>
public sealed record DocumentoPdfResult(
    byte[] Conteudo,
    string NomeArquivo,
    string ContentType = "application/pdf");

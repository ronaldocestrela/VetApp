using VetApp.Shared.Contracts.AtendimentoClinico;

namespace VetApp.Modules.AtendimentoClinico.Services;

/// <summary>
/// Contrato responsável pela renderização binária em PDF de documentos clínicos (Receita, Laudo e Atestado).
/// </summary>
public interface IDocumentoClinicoPdfGenerator
{
    /// <summary>
    /// Gera o documento PDF com cabeçalho institucional, corpo específico do tipo, rubrica do veterinário e QR Code de verificação.
    /// </summary>
    /// <param name="documento">Detalhes consolidados do documento clínico.</param>
    /// <param name="assinaturaRubricaPng">Bytes opcionais da rubrica PNG do veterinário.</param>
    /// <returns>Bytes do arquivo PDF.</returns>
    byte[] GerarPdf(DocumentoClinicoDetalheDto documento, byte[]? assinaturaRubricaPng = null);
}

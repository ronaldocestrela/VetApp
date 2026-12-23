using VetApp.Shared.Contracts.AtendimentoClinico;
using VetApp.Shared.Contracts.Financeiro;

namespace VetApp.Modules.AtendimentoClinico.Services;

/// <summary>
/// Contrato responsável pela renderização binária de uma Ficha de Atendimento Clínico em PDF.
/// </summary>
public interface IAtendimentoClinicoPdfGenerator
{
    /// <summary>
    /// Gera o documento PDF completo a partir dos dados detalhados de um atendimento clínico.
    /// </summary>
    /// <param name="atendimento">Dados consolidados da ficha clínica.</param>
    /// <param name="assinaturaRubricaPng">Bytes opcionais da assinatura visual (rubrica PNG) do veterinário.</param>
    /// <param name="resumoFinanceiro">Resumo financeiro opcional da visita com dados Pix para anexar ao PDF.</param>
    /// <returns>Bytes do documento PDF pronto para download ou compartilhamento.</returns>
    byte[] GerarPdf(
        AtendimentoClinicoDetalheDto atendimento,
        byte[]? assinaturaRubricaPng = null,
        ResumoFinanceiroVisitaDto? resumoFinanceiro = null);
}

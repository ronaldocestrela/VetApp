using VetApp.Shared.Contracts.AtendimentoClinico;

namespace VetApp.Modules.AtendimentoClinico.Services;

/// <summary>
/// Contrato responsável por renderizar uma <see cref="AtendimentoClinicoDetalheDto"/> em formato PDF.
/// </summary>
public interface IAtendimentoClinicoPdfGenerator
{
    /// <summary>
    /// Gera os bytes de um documento PDF formatado contendo todas as seções preenchidas da ficha clínica.
    /// </summary>
    /// <param name="atendimento">Dados completos da ficha de atendimento clínico.</param>
    /// <returns>Array de bytes representando o documento PDF.</returns>
    byte[] GerarPdf(AtendimentoClinicoDetalheDto atendimento);
}

using VetApp.Modules.Financeiro.Data.Entities;
using VetApp.Shared.Contracts.Financeiro;
using VetApp.Shared.Contracts.Modules;

namespace VetApp.Modules.Financeiro.Services;

/// <summary>
/// Helper interno responsável por enriquecer <see cref="ResumoFinanceiroVisita"/> com os dados Pix
/// do médico veterinário e o payload BR Code ("Pix Copia e Cola"), evitando duplicação entre serviço e contrato inter-módulo.
/// </summary>
internal static class ResumoVisitaPixMapper
{
    /// <summary>
    /// Mapeia a entidade <see cref="ResumoFinanceiroVisita"/> para <see cref="ResumoFinanceiroVisitaDto"/>,
    /// consultando os dados Pix do veterinário via <see cref="IIdentidadeModuleApi"/>.
    /// </summary>
    /// <param name="entidade">Entidade persistida do resumo financeiro da visita.</param>
    /// <param name="identidadeModuleApi">Contrato público do módulo Identidade.</param>
    /// <param name="cancellationToken">Token de cancelamento da operação.</param>
    /// <returns>DTO completo com payload Pix quando o veterinário possuir chave configurada.</returns>
    public static async Task<ResumoFinanceiroVisitaDto> MapearAsync(
        ResumoFinanceiroVisita entidade,
        IIdentidadeModuleApi identidadeModuleApi,
        CancellationToken cancellationToken)
    {
        DadosPixVeterinarioDto? dadosPix = null;
        var pixResult = await identidadeModuleApi.ObterDadosPixVeterinarioAsync(entidade.VeterinarioId, cancellationToken);
        if (pixResult.IsSuccess && pixResult.Value is { ChavePix.Length: > 0 } pix)
        {
            var txId = $"VET{entidade.AtendimentoId.ToString("N")[..12].ToUpperInvariant()}";
            var payloadResult = PixPayloadGenerator.GerarPayload(
                chavePix: pix.ChavePix,
                nomeBeneficiario: pix.NomeBeneficiarioPix,
                cidadeBeneficiario: pix.CidadePix,
                valor: entidade.ValorTotal > 0m ? entidade.ValorTotal : null,
                txId: txId);

            dadosPix = pix with
            {
                PayloadCopiaECola = payloadResult.IsSuccess ? payloadResult.Value : null
            };
        }

        return new ResumoFinanceiroVisitaDto(
            Id: entidade.Id,
            AtendimentoId: entidade.AtendimentoId,
            VeterinarioId: entidade.VeterinarioId,
            ValorConsulta: entidade.ValorConsulta,
            ValorMedicacoes: entidade.ValorMedicacoes,
            ValorDeslocamento: entidade.ValorDeslocamento,
            Desconto: entidade.Desconto,
            ValorTotal: entidade.ValorTotal,
            ObservacoesPagamento: entidade.ObservacoesPagamento,
            IncluirNoPdf: entidade.IncluirNoPdf,
            DadosPix: dadosPix);
    }
}

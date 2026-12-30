using VetApp.Shared.Contracts.AtendimentoClinico;

namespace VetApp.Modules.AtendimentoClinico.Data.Entities;

/// <summary>
/// Representa um documento clínico formal (Receita, Laudo ou Atestado) emitido pelo médico veterinário no schema <c>clinico</c>.
/// </summary>
public sealed class DocumentoClinico
{
    /// <summary>
    /// Identificador único do documento clínico.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador opcional da ficha de atendimento clínico à qual este documento está vinculado.
    /// </summary>
    public Guid? AtendimentoId { get; set; }

    /// <summary>
    /// Identificador do animal (referência lógica ao módulo <c>Animais</c>).
    /// </summary>
    public Guid AnimalId { get; set; }

    /// <summary>
    /// Identificador do médico veterinário emissor (referência lógica ao módulo <c>Identidade</c>).
    /// </summary>
    public Guid VeterinarioId { get; set; }

    /// <summary>
    /// Tipo do documento emitido (<see cref="TipoDocumentoClinico"/>).
    /// </summary>
    public TipoDocumentoClinico Tipo { get; set; }

    /// <summary>
    /// Conteúdo estruturado do documento serializado em JSON conforme o <see cref="Tipo"/>.
    /// </summary>
    public string ConteudoEstruturadoJson { get; set; } = string.Empty;

    /// <summary>
    /// Código curto único (ex.: <c>XXXX-XXXX-XXXX</c>) utilizado no QR Code e endpoint público de verificação de autenticidade.
    /// </summary>
    public string CodigoVerificacao { get; set; } = string.Empty;

    /// <summary>
    /// Data e hora UTC de emissão oficial do documento.
    /// </summary>
    public DateTimeOffset DataEmissaoUtc { get; set; }

    /// <summary>
    /// Navegação opcional para o atendimento clínico associado.
    /// </summary>
    public AtendimentoClinico? AtendimentoClinico { get; set; }
}

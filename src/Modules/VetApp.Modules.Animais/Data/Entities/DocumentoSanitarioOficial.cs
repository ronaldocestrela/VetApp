using VetApp.Shared.Contracts.Animais;

namespace VetApp.Modules.Animais.Data.Entities;

/// <summary>
/// Entidade persistida no schema <c>animais</c> representando um documento sanitário oficial (exames de Mormo, AIE, certificados ou GTA) armazenado no MinIO.
/// </summary>
public sealed class DocumentoSanitarioOficial
{
    /// <summary>
    /// Identificador único do documento sanitário oficial.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador único do animal ao qual o documento pertence.
    /// </summary>
    public Guid AnimalId { get; set; }

    /// <summary>
    /// Tipo de documento sanitário oficial.
    /// </summary>
    public TipoDocumentoSanitarioOficial Tipo { get; set; }

    /// <summary>
    /// Número do laudo, exame ou guia (máximo de 80 caracteres).
    /// </summary>
    public string NumeroDocumento { get; set; } = string.Empty;

    /// <summary>
    /// Laboratório credenciado ou órgão emissor (máximo de 150 caracteres).
    /// </summary>
    public string LaboratorioOrgaoEmissor { get; set; } = string.Empty;

    /// <summary>
    /// Data de emissão do documento.
    /// </summary>
    public DateOnly DataEmissao { get; set; }

    /// <summary>
    /// Data de validade do documento, quando aplicável.
    /// </summary>
    public DateOnly? DataValidade { get; set; }

    /// <summary>
    /// Resultado registrado no exame oficial.
    /// </summary>
    public ResultadoExameOficial Resultado { get; set; }

    /// <summary>
    /// Chave lógica do arquivo no armazenamento de objetos (MinIO/S3).
    /// </summary>
    public string ArquivoStorageKey { get; set; } = string.Empty;

    /// <summary>
    /// Nome original do arquivo enviado pelo usuário.
    /// </summary>
    public string NomeArquivoOriginal { get; set; } = string.Empty;

    /// <summary>
    /// Tipo MIME do arquivo armazenado (ex.: <c>application/pdf</c>, <c>image/jpeg</c>).
    /// </summary>
    public string ContentType { get; set; } = string.Empty;

    /// <summary>
    /// Identificador do usuário (proprietário ou veterinário) que realizou o upload do documento.
    /// </summary>
    public Guid RegistradoPorUserId { get; set; }

    /// <summary>
    /// Data e hora UTC de criação do registro.
    /// </summary>
    public DateTime DataCriacaoUtc { get; set; }

    /// <summary>
    /// Navegação para o animal associado.
    /// </summary>
    public Animal? Animal { get; set; }
}

using VetApp.Shared.Contracts.Animais;

namespace VetApp.Modules.Animais.Data.Entities;

/// <summary>
/// Entidade persistida no schema <c>animais</c> representando um identificador físico ou oficial (brinco, RFID, marca, tatuagem ou registro) vinculado a um animal.
/// </summary>
public sealed class IdentificadorAnimal
{
    /// <summary>
    /// Identificador único do vínculo de identificação física.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identificador único do animal associado.
    /// </summary>
    public Guid AnimalId { get; set; }

    /// <summary>
    /// Identificador do proprietário dono do animal (espelhado para garantir unicidade composta por proprietário, tipo e código).
    /// </summary>
    public Guid ProprietarioId { get; set; }

    /// <summary>
    /// Tipo de identificador físico.
    /// </summary>
    public TipoIdentificadorFisico Tipo { get; set; }

    /// <summary>
    /// Código original informado para o identificador (máximo de 80 caracteres).
    /// </summary>
    public string Codigo { get; set; } = string.Empty;

    /// <summary>
    /// Código normalizado em maiúsculo para buscas e unicidade case-insensitive.
    /// </summary>
    public string CodigoNormalizado { get; set; } = string.Empty;

    /// <summary>
    /// Indica se o identificador está ativo no animal.
    /// </summary>
    public bool Ativo { get; set; } = true;

    /// <summary>
    /// Data e hora UTC de vinculação do identificador.
    /// </summary>
    public DateTime DataVinculoUtc { get; set; }

    /// <summary>
    /// Navegação para o animal associado.
    /// </summary>
    public Animal? Animal { get; set; }
}

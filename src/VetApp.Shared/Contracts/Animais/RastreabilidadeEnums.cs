namespace VetApp.Shared.Contracts.Animais;

/// <summary>
/// Tipos de identificadores físicos ou oficiais vinculados a um animal de grande porte.
/// </summary>
public enum TipoIdentificadorFisico
{
    /// <summary>
    /// Brinco visual auricular numerado.
    /// </summary>
    BrincoVisual = 1,

    /// <summary>
    /// Microchip ou brinco eletrônico RFID (identificação eletrônica).
    /// </summary>
    ChipRfid = 2,

    /// <summary>
    /// Marcação a ferro (quente ou nitrogênio).
    /// </summary>
    MarcaFerro = 3,

    /// <summary>
    /// Tatuagem auricular ou labial.
    /// </summary>
    Tatuagem = 4,

    /// <summary>
    /// Número de registro genealógico oficial em associação de raça.
    /// </summary>
    RegistroGenealogico = 5
}

/// <summary>
/// Tipos de documentos sanitários oficiais anexados à ficha do animal para controle sanitário e trânsito (GTA).
/// </summary>
public enum TipoDocumentoSanitarioOficial
{
    /// <summary>
    /// Exame laboratorial oficial de Mormo (obrigatório para trânsito de equídeos).
    /// </summary>
    ExameMormo = 1,

    /// <summary>
    /// Exame laboratorial oficial de Anemia Infecciosa Equina (AIE).
    /// </summary>
    ExameAie = 2,

    /// <summary>
    /// Certificado ou atestado oficial de vacinação.
    /// </summary>
    CertificadoVacinacao = 3,

    /// <summary>
    /// Guia de Trânsito Animal (GTA).
    /// </summary>
    Gta = 4,

    /// <summary>
    /// Outro documento sanitário oficial relevante.
    /// </summary>
    Outro = 99
}

/// <summary>
/// Resultado clínico/laboratorial registrado em um documento sanitário oficial.
/// </summary>
public enum ResultadoExameOficial
{
    /// <summary>
    /// Exame com resultado negativo (apto para trânsito quando válido).
    /// </summary>
    Negativo = 1,

    /// <summary>
    /// Exame com resultado positivo (impeditivo para trânsito).
    /// </summary>
    Positivo = 2,

    /// <summary>
    /// Resultado não aplicável ao tipo de documento (ex.: GTA ou certificado de vacinação).
    /// </summary>
    NaoAplicavel = 3
}

/// <summary>
/// Status calculado de validade de um documento sanitário oficial na data atual.
/// </summary>
public enum StatusValidadeDocumentoOficial
{
    /// <summary>
    /// Documento dentro da validade com mais de 30 dias restantes.
    /// </summary>
    Valido = 1,

    /// <summary>
    /// Documento válido, porém com vencimento dentro dos próximos 30 dias.
    /// </summary>
    Vencendo = 2,

    /// <summary>
    /// Documento com data de validade expirada.
    /// </summary>
    Vencido = 3,

    /// <summary>
    /// Documento sem data de validade definida.
    /// </summary>
    SemValidade = 4
}

/// <summary>
/// Resultado da verificação de acesso ao abrir a rota de QR Code individual (<c>/a/{animalId}</c>).
/// </summary>
public enum StatusAcessoQrAnimal
{
    /// <summary>
    /// Usuário autenticado é o proprietário dono ou veterinário com acesso ativo ao animal.
    /// </summary>
    AcessoPermitido = 1,

    /// <summary>
    /// Usuário autenticado é veterinário sem acesso ativo, podendo disparar solicitação rápida de acesso.
    /// </summary>
    PodeSolicitarAcesso = 2
}

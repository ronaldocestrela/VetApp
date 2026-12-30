using VetApp.Shared.Contracts.Vacinacao;

namespace VetApp.Shared.Contracts.Animais;

/// <summary>
/// Requisição para vincular um novo identificador físico (brinco, RFID, marca, tatuagem ou registro) a um animal.
/// </summary>
/// <param name="Tipo">Tipo de identificador físico.</param>
/// <param name="Codigo">Código ou numeração do identificador (obrigatório, máximo de 80 caracteres).</param>
public sealed record CriarIdentificadorAnimalRequest(
    TipoIdentificadorFisico Tipo,
    string Codigo);

/// <summary>
/// Representação de um identificador físico vinculado a um animal.
/// </summary>
/// <param name="Id">Identificador único do registro.</param>
/// <param name="AnimalId">Identificador único do animal.</param>
/// <param name="Tipo">Tipo de identificador físico.</param>
/// <param name="Codigo">Código ou numeração registrada.</param>
/// <param name="Ativo">Indica se o identificador está ativo.</param>
/// <param name="DataVinculoUtc">Data e hora UTC de vinculação do identificador.</param>
public sealed record IdentificadorAnimalDto(
    Guid Id,
    Guid AnimalId,
    TipoIdentificadorFisico Tipo,
    string Codigo,
    bool Ativo,
    DateTime DataVinculoUtc);

/// <summary>
/// Resultado da busca de animais por código de identificador físico (brinco, chip RFID, etc.).
/// </summary>
/// <param name="AnimalId">Identificador único do animal localizado.</param>
/// <param name="NomeAnimal">Nome do animal.</param>
/// <param name="Especie">Espécie do animal.</param>
/// <param name="Raca">Raça do animal, quando informada.</param>
/// <param name="TipoIdentificador">Tipo do identificador correspondente.</param>
/// <param name="CodigoIdentificador">Código do identificador correspondente.</param>
public sealed record BuscaAnimalPorIdentificadorDto(
    Guid AnimalId,
    string NomeAnimal,
    EspecieAnimal Especie,
    string? Raca,
    TipoIdentificadorFisico TipoIdentificador,
    string CodigoIdentificador);

/// <summary>
/// Resposta de verificação segura ao ler o QR Code individual de um animal (<c>/a/{animalId}</c>).
/// </summary>
/// <param name="AnimalId">Identificador único do animal consultado.</param>
/// <param name="Status">Indica se o acesso está permitido ou se o veterinário pode solicitar acesso.</param>
/// <param name="NomeAnimal">Nome do animal, retornado apenas quando <see cref="Status"/> for <see cref="StatusAcessoQrAnimal.AcessoPermitido"/>.</param>
/// <param name="Mensagem">Mensagem orientativa para exibição na interface.</param>
public sealed record QrCodeAcessoAnimalDto(
    Guid AnimalId,
    StatusAcessoQrAnimal Status,
    string? NomeAnimal,
    string Mensagem);

/// <summary>
/// Arquivo gerado de etiqueta imprimível contendo o QR Code individual do animal.
/// </summary>
/// <param name="Conteudo">Bytes do arquivo gerado (PDF ou SVG UTF-8).</param>
/// <param name="ContentType">Tipo MIME do arquivo (<c>application/pdf</c> ou <c>image/svg+xml</c>).</param>
/// <param name="NomeArquivo">Nome sugerido para download da etiqueta.</param>
public sealed record EtiquetaQrCodeArquivoDto(
    byte[] Conteudo,
    string ContentType,
    string NomeArquivo);

/// <summary>
/// Metadados enviados junto com o arquivo no cadastro de um documento sanitário oficial (Mormo, AIE, GTA, etc.).
/// </summary>
/// <param name="Tipo">Tipo de documento sanitário oficial.</param>
/// <param name="NumeroDocumento">Número do laudo, exame ou guia (obrigatório, máximo de 80 caracteres).</param>
/// <param name="LaboratorioOrgaoEmissor">Laboratório credenciado ou órgão emissor (obrigatório, máximo de 150 caracteres).</param>
/// <param name="DataEmissao">Data de emissão do documento.</param>
/// <param name="DataValidade">Data de validade do documento, quando aplicável.</param>
/// <param name="Resultado">Resultado do exame (Negativo, Positivo ou Não Aplicável).</param>
public sealed record CriarDocumentoSanitarioOficialRequest(
    TipoDocumentoSanitarioOficial Tipo,
    string NumeroDocumento,
    string LaboratorioOrgaoEmissor,
    DateOnly DataEmissao,
    DateOnly? DataValidade,
    ResultadoExameOficial Resultado);

/// <summary>
/// Representação de um documento sanitário oficial anexado a um animal.
/// </summary>
/// <param name="Id">Identificador único do documento.</param>
/// <param name="AnimalId">Identificador único do animal.</param>
/// <param name="Tipo">Tipo do documento sanitário oficial.</param>
/// <param name="NumeroDocumento">Número do documento/laudo.</param>
/// <param name="LaboratorioOrgaoEmissor">Laboratório ou órgão emissor.</param>
/// <param name="DataEmissao">Data de emissão.</param>
/// <param name="DataValidade">Data de validade, quando informada.</param>
/// <param name="Resultado">Resultado registrado.</param>
/// <param name="NomeArquivoOriginal">Nome original do arquivo enviado.</param>
/// <param name="ContentType">Tipo MIME do arquivo armazenado.</param>
/// <param name="StatusValidade">Status calculado de validade na data atual.</param>
/// <param name="DiasParaVencimento">Quantidade de dias restantes até a validade (negativo se vencido; nulo se sem validade).</param>
/// <param name="RegistradoPorUserId">Identificador do usuário que anexou o documento.</param>
/// <param name="DataCriacaoUtc">Data e hora UTC do upload.</param>
public sealed record DocumentoSanitarioOficialDto(
    Guid Id,
    Guid AnimalId,
    TipoDocumentoSanitarioOficial Tipo,
    string NumeroDocumento,
    string LaboratorioOrgaoEmissor,
    DateOnly DataEmissao,
    DateOnly? DataValidade,
    ResultadoExameOficial Resultado,
    string NomeArquivoOriginal,
    string ContentType,
    StatusValidadeDocumentoOficial StatusValidade,
    int? DiasParaVencimento,
    Guid RegistradoPorUserId,
    DateTime DataCriacaoUtc);

/// <summary>
/// Pendência sanitária ou documental sinalizada no checklist consolidado para emissão de GTA.
/// </summary>
/// <param name="Codigo">Código identificador da pendência (ex.: <c>GTA.AieAusenteOuVencido</c>).</param>
/// <param name="Descricao">Descrição clara da pendência para ação do produtor ou veterinário.</param>
/// <param name="Impeditiva">Indica se a pendência impede o trânsito legal do animal.</param>
public sealed record PendenciaGtaDto(
    string Codigo,
    string Descricao,
    bool Impeditiva);

/// <summary>
/// Resumo consolidado com todos os dados necessários para conferência e preenchimento da Guia de Trânsito Animal (GTA).
/// </summary>
/// <param name="AnimalId">Identificador único do animal.</param>
/// <param name="NomeAnimal">Nome do animal.</param>
/// <param name="Especie">Espécie do animal.</param>
/// <param name="Raca">Raça do animal.</param>
/// <param name="NomeProprietario">Nome completo do proprietário.</param>
/// <param name="NomePropriedade">Nome da propriedade rural, quando cadastrado.</param>
/// <param name="Cidade">Cidade da propriedade.</param>
/// <param name="Estado">UF da propriedade.</param>
/// <param name="AptoParaTransito">Indica se não há nenhuma pendência impeditiva para o trânsito.</param>
/// <param name="IdentificadoresAtivos">Lista de identificadores físicos ativos do animal.</param>
/// <param name="DocumentosOficiais">Documentos sanitários oficiais anexados com status de validade.</param>
/// <param name="VacinasVigentes">Vacinas vigentes registradas no módulo de Vacinação.</param>
/// <param name="CarenciasAtivas">Carências medicamentosas ativas no momento.</param>
/// <param name="Pendencias">Checklist de pendências sanitárias e documentais para a GTA.</param>
public sealed record ResumoGtaAnimalDto(
    Guid AnimalId,
    string NomeAnimal,
    EspecieAnimal Especie,
    string? Raca,
    string NomeProprietario,
    string? NomePropriedade,
    string? Cidade,
    string? Estado,
    bool AptoParaTransito,
    IReadOnlyList<IdentificadorAnimalDto> IdentificadoresAtivos,
    IReadOnlyList<DocumentoSanitarioOficialDto> DocumentosOficiais,
    IReadOnlyList<RegistroVacinaDto> VacinasVigentes,
    IReadOnlyList<CarenciaAtivaDto> CarenciasAtivas,
    IReadOnlyList<PendenciaGtaDto> Pendencias);

/// <summary>
/// Arquivo PDF gerado contendo o resumo consolidado para conferência e preenchimento da Guia de Trânsito Animal (GTA).
/// </summary>
/// <param name="Conteudo">Bytes do arquivo PDF gerado.</param>
/// <param name="ContentType">Tipo MIME do arquivo (<c>application/pdf</c>).</param>
/// <param name="NomeArquivo">Nome sugerido para download do PDF.</param>
public sealed record ResumoGtaPdfDto(
    byte[] Conteudo,
    string ContentType,
    string NomeArquivo);

/// <summary>
/// Nó recursivo representando um animal (cadastrado ou ancestral externo) na árvore genealógica (pedigree).
/// </summary>
/// <param name="AnimalId">Identificador do animal cadastrado no sistema, ou <see langword="null"/> quando for ancestral externo informado apenas por nome.</param>
/// <param name="Nome">Nome do animal ou ancestral externo.</param>
/// <param name="Especie">Espécie do animal, quando cadastrado.</param>
/// <param name="Raca">Raça do animal, quando informada.</param>
/// <param name="LinhagemGenetica">Linhagem genética registrada, quando informada.</param>
/// <param name="BrincoPrincipal">Código do brinco visual ou identificador principal ativo, quando cadastrado.</param>
/// <param name="Geracao">Nível de geração na árvore (0 = animal raiz, 1 = pais, 2 = avós, 3 = bisavós).</param>
/// <param name="Pai">Nó genealógico paterno, quando disponível dentro da profundidade solicitada.</param>
/// <param name="Mae">Nó genealógico materno, quando disponível dentro da profundidade solicitada.</param>
/// <param name="Ativo">Indica se o animal cadastrado está ativo (ancestrais inativados historicamente retornam <see langword="false"/>).</param>
public sealed record NoPedigreeDto(
    Guid? AnimalId,
    string Nome,
    EspecieAnimal? Especie,
    string? Raca,
    string? LinhagemGenetica,
    string? BrincoPrincipal,
    int Geracao,
    NoPedigreeDto? Pai,
    NoPedigreeDto? Mae,
    bool Ativo = true);

/// <summary>
/// Resumo de desempenho produtivo (nascimento e desmama) de um filho/cria na aba de Genealogia &amp; Cria.
/// </summary>
/// <param name="AnimalId">Identificador único da cria.</param>
/// <param name="Nome">Nome da cria.</param>
/// <param name="Especie">Espécie da cria.</param>
/// <param name="Raca">Raça da cria.</param>
/// <param name="DataNascimento">Data de nascimento, quando informada.</param>
/// <param name="PesoNascimentoKg">Peso ao nascimento em quilogramas, quando informado.</param>
/// <param name="DataDesmama">Data da desmama, quando informada.</param>
/// <param name="PesoDesmamaKg">Peso à desmama em quilogramas, quando informado.</param>
/// <param name="GanhoNascimentoDesmamaKg">Ganho de peso total entre nascimento e desmama em kg, quando ambos os pesos estão informados.</param>
/// <param name="GmdNascimentoDesmamaKgDia">Ganho médio diário (kg/dia) entre nascimento e desmama, quando datas e pesos estão informados.</param>
public sealed record ProleResumoDto(
    Guid AnimalId,
    string Nome,
    EspecieAnimal Especie,
    string? Raca,
    DateOnly? DataNascimento,
    decimal? PesoNascimentoKg,
    DateOnly? DataDesmama,
    decimal? PesoDesmamaKg,
    decimal? GanhoNascimentoDesmamaKg,
    decimal? GmdNascimentoDesmamaKgDia);

/// <summary>
/// Visão consolidada da árvore genealógica (pedigree) e desempenho da prole de um animal.
/// </summary>
/// <param name="AnimalId">Identificador do animal consultado.</param>
/// <param name="Profundidade">Profundidade de gerações efetivamente consultada.</param>
/// <param name="Raiz">Nó raiz da árvore genealógica.</param>
/// <param name="Prole">Lista de filhos/crias cadastrados que referenciam este animal como pai ou mãe.</param>
public sealed record PedigreeAnimalDto(
    Guid AnimalId,
    int Profundidade,
    NoPedigreeDto Raiz,
    IReadOnlyList<ProleResumoDto> Prole);

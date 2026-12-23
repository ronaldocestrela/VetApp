using VetApp.Shared.Contracts.Identidade;

namespace VetApp.Shared.Contracts.Animais;

/// <summary>
/// Requisição para cadastro de um novo animal pelo proprietário.
/// </summary>
/// <param name="Nome">Nome ou identificação do animal (obrigatório, máximo de 100 caracteres).</param>
/// <param name="Especie">Espécie do animal de grande porte.</param>
/// <param name="Raca">Raça do animal (opcional, máximo de 80 caracteres).</param>
/// <param name="IdadeMeses">Idade aproximada em meses (opcional, maior ou igual a zero).</param>
/// <param name="TamanhoCm">Altura ou porte aproximado em centímetros (opcional, maior que zero).</param>
/// <param name="PesoKg">Peso aproximado em quilogramas (opcional, maior que zero).</param>
/// <param name="Alimentacao">Descrição da dieta/alimentação do animal (opcional, máximo de 300 caracteres).</param>
/// <param name="AmbienteVive">Descrição do ambiente em que o animal vive (opcional, máximo de 300 caracteres).</param>
/// <param name="PaiId">Identificador opcional do pai cadastrado no sistema.</param>
/// <param name="MaeId">Identificador opcional da mãe cadastrada no sistema.</param>
/// <param name="NomePaiExterno">Nome do pai externo quando não cadastrado no sistema (máximo de 120 caracteres).</param>
/// <param name="NomeMaeExterno">Nome da mãe externa quando não cadastrada no sistema (máximo de 120 caracteres).</param>
/// <param name="LinhagemGenetica">Descrição da linhagem genética ou registro de sangue (máximo de 150 caracteres).</param>
/// <param name="PesoNascimentoKg">Peso ao nascimento em quilogramas (opcional, maior que zero).</param>
/// <param name="DataNascimento">Data de nascimento do animal (opcional).</param>
/// <param name="PesoDesmamaKg">Peso à desmama em quilogramas (opcional, maior que zero).</param>
/// <param name="DataDesmama">Data da desmama do animal (opcional).</param>
public sealed record CriarAnimalRequest(
    string Nome,
    EspecieAnimal Especie,
    string? Raca,
    int? IdadeMeses,
    decimal? TamanhoCm,
    decimal? PesoKg,
    string? Alimentacao,
    string? AmbienteVive,
    Guid? PaiId = null,
    Guid? MaeId = null,
    string? NomePaiExterno = null,
    string? NomeMaeExterno = null,
    string? LinhagemGenetica = null,
    decimal? PesoNascimentoKg = null,
    DateOnly? DataNascimento = null,
    decimal? PesoDesmamaKg = null,
    DateOnly? DataDesmama = null);

/// <summary>
/// Requisição para cadastro de um novo animal pelo médico veterinário vinculado a um proprietário pré-cadastrado (pendente).
/// </summary>
/// <param name="Nome">Nome ou identificação do animal (obrigatório, máximo de 100 caracteres).</param>
/// <param name="Especie">Espécie do animal de grande porte.</param>
/// <param name="Raca">Raça do animal (opcional, máximo de 80 caracteres).</param>
/// <param name="IdadeMeses">Idade aproximada em meses (opcional, maior ou igual a zero).</param>
/// <param name="TamanhoCm">Altura ou porte aproximado em centímetros (opcional, maior que zero).</param>
/// <param name="PesoKg">Peso aproximado em quilogramas (opcional, maior que zero).</param>
/// <param name="Alimentacao">Descrição da dieta/alimentação do animal (opcional, máximo de 300 caracteres).</param>
/// <param name="AmbienteVive">Descrição do ambiente em que o animal vive (opcional, máximo de 300 caracteres).</param>
/// <param name="ProprietarioId">Identificador de um proprietário pendente já pré-cadastrado anteriormente (opcional se <paramref name="Proprietario"/> for informado).</param>
/// <param name="Proprietario">Dados do proprietário para pré-cadastro ou reutilização de vínculo pendente (opcional se <paramref name="ProprietarioId"/> for informado).</param>
/// <param name="PaiId">Identificador opcional do pai cadastrado no sistema.</param>
/// <param name="MaeId">Identificador opcional da mãe cadastrada no sistema.</param>
/// <param name="NomePaiExterno">Nome do pai externo quando não cadastrado no sistema (máximo de 120 caracteres).</param>
/// <param name="NomeMaeExterno">Nome da mãe externa quando não cadastrada no sistema (máximo de 120 caracteres).</param>
/// <param name="LinhagemGenetica">Descrição da linhagem genética ou registro de sangue (máximo de 150 caracteres).</param>
/// <param name="PesoNascimentoKg">Peso ao nascimento em quilogramas (opcional, maior que zero).</param>
/// <param name="DataNascimento">Data de nascimento do animal (opcional).</param>
/// <param name="PesoDesmamaKg">Peso à desmama em quilogramas (opcional, maior que zero).</param>
/// <param name="DataDesmama">Data da desmama do animal (opcional).</param>
public sealed record CriarAnimalPeloVeterinarioRequest(
    string Nome,
    EspecieAnimal Especie,
    string? Raca,
    int? IdadeMeses,
    decimal? TamanhoCm,
    decimal? PesoKg,
    string? Alimentacao,
    string? AmbienteVive,
    Guid? ProprietarioId = null,
    ProprietarioPendenteRequest? Proprietario = null,
    Guid? PaiId = null,
    Guid? MaeId = null,
    string? NomePaiExterno = null,
    string? NomeMaeExterno = null,
    string? LinhagemGenetica = null,
    decimal? PesoNascimentoKg = null,
    DateOnly? DataNascimento = null,
    decimal? PesoDesmamaKg = null,
    DateOnly? DataDesmama = null);

/// <summary>
/// Requisição para atualização dos dados cadastrais de um animal existente.
/// </summary>
/// <param name="Nome">Nome ou identificação do animal (obrigatório, máximo de 100 caracteres).</param>
/// <param name="Especie">Espécie do animal de grande porte.</param>
/// <param name="Raca">Raça do animal (opcional, máximo de 80 caracteres).</param>
/// <param name="IdadeMeses">Idade aproximada em meses (opcional, maior ou igual a zero).</param>
/// <param name="TamanhoCm">Altura ou porte aproximado em centímetros (opcional, maior que zero).</param>
/// <param name="PesoKg">Peso aproximado em quilogramas (opcional, maior que zero).</param>
/// <param name="Alimentacao">Descrição da dieta/alimentação do animal (opcional, máximo de 300 caracteres).</param>
/// <param name="AmbienteVive">Descrição do ambiente em que o animal vive (opcional, máximo de 300 caracteres).</param>
/// <param name="PaiId">Identificador opcional do pai cadastrado no sistema.</param>
/// <param name="MaeId">Identificador opcional da mãe cadastrada no sistema.</param>
/// <param name="NomePaiExterno">Nome do pai externo quando não cadastrado no sistema (máximo de 120 caracteres).</param>
/// <param name="NomeMaeExterno">Nome da mãe externa quando não cadastrada no sistema (máximo de 120 caracteres).</param>
/// <param name="LinhagemGenetica">Descrição da linhagem genética ou registro de sangue (máximo de 150 caracteres).</param>
/// <param name="PesoNascimentoKg">Peso ao nascimento em quilogramas (opcional, maior que zero).</param>
/// <param name="DataNascimento">Data de nascimento do animal (opcional).</param>
/// <param name="PesoDesmamaKg">Peso à desmama em quilogramas (opcional, maior que zero).</param>
/// <param name="DataDesmama">Data da desmama do animal (opcional).</param>
public sealed record AtualizarAnimalRequest(
    string Nome,
    EspecieAnimal Especie,
    string? Raca,
    int? IdadeMeses,
    decimal? TamanhoCm,
    decimal? PesoKg,
    string? Alimentacao,
    string? AmbienteVive,
    Guid? PaiId = null,
    Guid? MaeId = null,
    string? NomePaiExterno = null,
    string? NomeMaeExterno = null,
    string? LinhagemGenetica = null,
    decimal? PesoNascimentoKg = null,
    DateOnly? DataNascimento = null,
    decimal? PesoDesmamaKg = null,
    DateOnly? DataDesmama = null);

/// <summary>
/// Representação completa de um animal cadastrado no VetApp.
/// </summary>
/// <param name="Id">Identificador único do animal.</param>
/// <param name="ProprietarioId">Identificador do proprietário dono do animal.</param>
/// <param name="Nome">Nome ou identificação do animal.</param>
/// <param name="Especie">Espécie do animal.</param>
/// <param name="Raca">Raça do animal.</param>
/// <param name="IdadeMeses">Idade em meses.</param>
/// <param name="TamanhoCm">Tamanho/altura em centímetros.</param>
/// <param name="PesoKg">Peso em quilogramas.</param>
/// <param name="Alimentacao">Descrição da alimentação.</param>
/// <param name="AmbienteVive">Descrição do ambiente em que o animal vive.</param>
/// <param name="Ativo">Indica se o cadastro do animal está ativo.</param>
/// <param name="DataCadastroUtc">Data e hora UTC do cadastro.</param>
/// <param name="DataAtualizacaoUtc">Data e hora UTC da última atualização.</param>
/// <param name="CadastradoPorVeterinarioId">Identificador do médico veterinário que cadastrou o animal em nome de um proprietário pendente, quando aplicável.</param>
/// <param name="ProprietarioCadastroPendente">Indica se o proprietário vinculado ainda não ativou sua conta no VetApp.</param>
/// <param name="PaiId">Identificador do pai cadastrado no sistema, quando vinculado.</param>
/// <param name="MaeId">Identificador da mãe cadastrada no sistema, quando vinculada.</param>
/// <param name="NomePaiExterno">Nome do pai externo, quando informado.</param>
/// <param name="NomeMaeExterno">Nome da mãe externa, quando informada.</param>
/// <param name="LinhagemGenetica">Linhagem genética registrada, quando informada.</param>
/// <param name="PesoNascimentoKg">Peso ao nascimento em quilogramas, quando informado.</param>
/// <param name="DataNascimento">Data de nascimento do animal, quando informada.</param>
/// <param name="PesoDesmamaKg">Peso à desmama em quilogramas, quando informado.</param>
/// <param name="DataDesmama">Data da desmama do animal, quando informada.</param>
public sealed record AnimalDto(
    Guid Id,
    Guid ProprietarioId,
    string Nome,
    EspecieAnimal Especie,
    string? Raca,
    int? IdadeMeses,
    decimal? TamanhoCm,
    decimal? PesoKg,
    string? Alimentacao,
    string? AmbienteVive,
    bool Ativo,
    DateTime DataCadastroUtc,
    DateTime DataAtualizacaoUtc,
    Guid? CadastradoPorVeterinarioId = null,
    bool ProprietarioCadastroPendente = false,
    Guid? PaiId = null,
    Guid? MaeId = null,
    string? NomePaiExterno = null,
    string? NomeMaeExterno = null,
    string? LinhagemGenetica = null,
    decimal? PesoNascimentoKg = null,
    DateOnly? DataNascimento = null,
    decimal? PesoDesmamaKg = null,
    DateOnly? DataDesmama = null);

/// <summary>
/// Metadados resumidos de um animal expostos via contrato inter-módulos (<c>IAnimaisModuleApi</c>).
/// </summary>
/// <param name="Id">Identificador único do animal.</param>
/// <param name="ProprietarioId">Identificador do proprietário dono do animal.</param>
/// <param name="Nome">Nome ou identificação do animal.</param>
/// <param name="Especie">Espécie do animal.</param>
/// <param name="Raca">Raça do animal.</param>
/// <param name="Ativo">Indica se o animal está ativo.</param>
/// <param name="CadastradoPorVeterinarioId">Identificador do médico veterinário que cadastrou o animal, quando aplicável.</param>
/// <param name="IdadeMeses">Idade aproximada do animal em meses, quando informada.</param>
/// <param name="PesoKg">Peso aproximado do animal em quilogramas, quando informado.</param>
public sealed record AnimalResumoDto(
    Guid Id,
    Guid ProprietarioId,
    string Nome,
    EspecieAnimal Especie,
    string? Raca,
    bool Ativo,
    Guid? CadastradoPorVeterinarioId = null,
    int? IdadeMeses = null,
    decimal? PesoKg = null);

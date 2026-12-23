namespace VetApp.Shared.Contracts.Vacinacao;

/// <summary>
/// Requisição para criação de um registro de vacina ou vermífugo para um animal.
/// </summary>
/// <param name="Tipo">Tipo de aplicação sanitária (Vacina ou Vermífugo).</param>
/// <param name="NomeProduto">Nome comercial ou princípio ativo do produto (obrigatório, máximo de 150 caracteres).</param>
/// <param name="DataAplicacao">Data em que a dose foi aplicada (não pode ser futura).</param>
/// <param name="ProximaDose">Data prevista para a próxima dose ou reforço (opcional, maior ou igual à data de aplicação).</param>
/// <param name="Observacoes">Observações adicionais sobre lote, dose ou reação (opcional, máximo de 500 caracteres).</param>
/// <param name="ClientRequestId">Identificador opcional gerado no cliente para garantir idempotência na sincronização offline.</param>
public sealed record CriarRegistroVacinaRequest(
    TipoAplicacaoSanitaria Tipo,
    string NomeProduto,
    DateOnly DataAplicacao,
    DateOnly? ProximaDose,
    string? Observacoes,
    Guid? ClientRequestId = null);

/// <summary>
/// Requisição para atualização de um registro de vacina ou vermífugo existente.
/// </summary>
/// <param name="Tipo">Tipo de aplicação sanitária (Vacina ou Vermífugo).</param>
/// <param name="NomeProduto">Nome comercial ou princípio ativo do produto (obrigatório, máximo de 150 caracteres).</param>
/// <param name="DataAplicacao">Data em que a dose foi aplicada (não pode ser futura).</param>
/// <param name="ProximaDose">Data prevista para a próxima dose ou reforço (opcional, maior ou igual à data de aplicação).</param>
/// <param name="Observacoes">Observações adicionais sobre lote, dose ou reação (opcional, máximo de 500 caracteres).</param>
public sealed record AtualizarRegistroVacinaRequest(
    TipoAplicacaoSanitaria Tipo,
    string NomeProduto,
    DateOnly DataAplicacao,
    DateOnly? ProximaDose,
    string? Observacoes);

/// <summary>
/// Representação de um registro do cartão de vacinação e vermifugação com status sanitário calculado.
/// </summary>
/// <param name="Id">Identificador único do registro sanitário.</param>
/// <param name="AnimalId">Identificador do animal ao qual o registro pertence.</param>
/// <param name="Tipo">Tipo de aplicação (Vacina ou Vermífugo).</param>
/// <param name="NomeProduto">Nome do produto aplicado.</param>
/// <param name="DataAplicacao">Data da aplicação.</param>
/// <param name="ProximaDose">Data prevista para próxima dose, quando informada.</param>
/// <param name="Observacoes">Observações adicionais.</param>
/// <param name="RegistradoPorUserId">Identificador do usuário (proprietário ou veterinário) que registrou a aplicação.</param>
/// <param name="Vencida">Indica se a próxima dose está atrasada em relação à data atual.</param>
/// <param name="ProximaDoVencimento">Indica se a próxima dose vence dentro da janela de alerta (até 30 dias).</param>
/// <param name="Status">Status consolidado do registro sanitário.</param>
public sealed record RegistroVacinaDto(
    Guid Id,
    Guid AnimalId,
    TipoAplicacaoSanitaria Tipo,
    string NomeProduto,
    DateOnly DataAplicacao,
    DateOnly? ProximaDose,
    string? Observacoes,
    Guid RegistradoPorUserId,
    bool Vencida,
    bool ProximaDoVencimento,
    StatusSanitario Status);

namespace VetApp.Shared.Contracts.Sistema;

/// <summary>
/// Representa o estado de saúde e metadados básicos da API do VetApp.
/// </summary>
/// <param name="Status">Estado atual do serviço (ex.: "Healthy").</param>
/// <param name="Aplicacao">Nome identificador da aplicação.</param>
/// <param name="TimestampUtc">Instante UTC em que a verificação foi realizada.</param>
public sealed record ApiHealthResponse(
    string Status,
    string Aplicacao,
    DateTimeOffset TimestampUtc);

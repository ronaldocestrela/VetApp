namespace VetApp.Shared.Contracts.Identidade;

/// <summary>
/// Estado do plano ou período de teste gratuito da conta de usuário no VetApp.
/// </summary>
public enum StatusPlano
{
    /// <summary>
    /// Conta em período de teste gratuito de 14 dias com acesso completo.
    /// </summary>
    Trial = 1,

    /// <summary>
    /// Conta com plano ativo sem restrições de escrita.
    /// </summary>
    Ativo = 2,

    /// <summary>
    /// Período de teste encerrado; leitura básica preservada e operações de escrita bloqueadas.
    /// </summary>
    Expirado = 3
}

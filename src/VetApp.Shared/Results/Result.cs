namespace VetApp.Shared.Results;

/// <summary>
/// Representa o desfecho de uma operação sem valor de retorno, evitando exceções para fluxo de negócio.
/// </summary>
public class Result
{
    /// <summary>
    /// Inicializa uma nova instância de <see cref="Result"/> garantindo a consistência entre estado e erro.
    /// </summary>
    /// <param name="isSuccess">Indica se a operação foi bem-sucedida.</param>
    /// <param name="error">Erro associado quando <paramref name="isSuccess"/> é <c>false</c>; caso contrário <see cref="Error.None"/>.</param>
    /// <exception cref="ArgumentException">Lançada quando sucesso contém erro ou falha recebe <see cref="Error.None"/>.</exception>
    protected Result(bool isSuccess, Error error)
    {
        // Invariante: um resultado de sucesso não pode carregar erro e um resultado de falha precisa descrever o motivo.
        if (isSuccess && error != Error.None)
        {
            throw new ArgumentException("Um resultado de sucesso não pode possuir erro associado.", nameof(error));
        }

        if (!isSuccess && error == Error.None)
        {
            throw new ArgumentException("Um resultado de falha deve informar um erro diferente de Error.None.", nameof(error));
        }

        IsSuccess = isSuccess;
        Error = error;
    }

    /// <summary>
    /// Indica se a operação foi concluída com sucesso.
    /// </summary>
    public bool IsSuccess { get; }

    /// <summary>
    /// Indica se a operação falhou.
    /// </summary>
    public bool IsFailure => !IsSuccess;

    /// <summary>
    /// Erro retornado pela operação em caso de falha, ou <see cref="Error.None"/> em caso de sucesso.
    /// </summary>
    public Error Error { get; }

    /// <summary>
    /// Cria um resultado de sucesso sem valor.
    /// </summary>
    /// <returns>Instância de <see cref="Result"/> indicando sucesso.</returns>
    public static Result Success() => new(true, Error.None);

    /// <summary>
    /// Cria um resultado de falha sem valor associado ao <paramref name="error"/> informado.
    /// </summary>
    /// <param name="error">Erro que motivou a falha.</param>
    /// <returns>Instância de <see cref="Result"/> indicando falha.</returns>
    public static Result Failure(Error error) => new(false, error);

    /// <summary>
    /// Cria um resultado genérico de sucesso contendo o <paramref name="value"/> informado.
    /// </summary>
    /// <typeparam name="T">Tipo do valor retornado.</typeparam>
    /// <param name="value">Valor produzido pela operação.</param>
    /// <returns>Instância de <see cref="Result{T}"/> indicando sucesso.</returns>
    public static Result<T> Success<T>(T value) => Result<T>.Success(value);

    /// <summary>
    /// Cria um resultado genérico de falha associado ao <paramref name="error"/> informado.
    /// </summary>
    /// <typeparam name="T">Tipo do valor esperado em caso de sucesso.</typeparam>
    /// <param name="error">Erro que motivou a falha.</param>
    /// <returns>Instância de <see cref="Result{T}"/> indicando falha.</returns>
    public static Result<T> Failure<T>(Error error) => Result<T>.Failure(error);

    /// <summary>
    /// Converte implicitamente um <see cref="Error"/> em um <see cref="Result"/> de falha.
    /// </summary>
    /// <param name="error">Erro a ser encapsulado.</param>
    /// <returns>Resultado de falha contendo <paramref name="error"/>.</returns>
    public static implicit operator Result(Error error) => Failure(error);
}

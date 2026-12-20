namespace VetApp.Shared.Results;

/// <summary>
/// Representa o desfecho de uma operação que produz um valor do tipo <typeparamref name="T"/> em caso de sucesso.
/// </summary>
/// <typeparam name="T">Tipo do valor encapsulado em caso de sucesso.</typeparam>
public sealed class Result<T> : Result
{
    private readonly T? _value;

    private Result(T value)
        : base(true, Error.None)
    {
        _value = value;
    }

    private Result(Error error)
        : base(false, error)
    {
        _value = default;
    }

    /// <summary>
    /// Valor produzido pela operação bem-sucedida.
    /// </summary>
    /// <exception cref="InvalidOperationException">Lançada ao tentar acessar o valor de um resultado com falha.</exception>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException(
            $"Não é possível acessar o valor de um resultado com falha ({Error.Code}: {Error.Message}).");

    /// <summary>
    /// Cria um resultado genérico de sucesso com o valor especificado.
    /// </summary>
    /// <param name="value">Valor retornado pela operação.</param>
    /// <returns>Instância de <see cref="Result{T}"/> indicando sucesso.</returns>
    public static Result<T> Success(T value) => new(value);

    /// <summary>
    /// Cria um resultado genérico de falha com o erro especificado.
    /// </summary>
    /// <param name="error">Erro ocorrido durante a operação.</param>
    /// <returns>Instância de <see cref="Result{T}"/> indicando falha.</returns>
    public new static Result<T> Failure(Error error) => new(error);

    /// <summary>
    /// Converte implicitamente um valor do tipo <typeparamref name="T"/> em um <see cref="Result{T}"/> de sucesso.
    /// </summary>
    /// <param name="value">Valor a ser encapsulado.</param>
    /// <returns>Resultado de sucesso contendo <paramref name="value"/>.</returns>
    public static implicit operator Result<T>(T value) => Success(value);

    /// <summary>
    /// Converte implicitamente um <see cref="Error"/> em um <see cref="Result{T}"/> de falha.
    /// </summary>
    /// <param name="error">Erro a ser encapsulado.</param>
    /// <returns>Resultado de falha contendo <paramref name="error"/>.</returns>
    public static implicit operator Result<T>(Error error) => Failure(error);
}

namespace CorteLimpio.Domain.Comun;

public class Result
{
    protected Result(Error? error)
    {
        Error = error;
    }

    public Error? Error { get; }

    public bool EsExitoso => Error is null;

    public bool EsFallido => !EsExitoso;

    public static Result Exito() => new(null);

    public static Result Fallo(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result(error);
    }

    public static Result<T> Exito<T>(T valor) => Result<T>.Exito(valor);

    public static Result<T> Fallo<T>(Error error) => Result<T>.Fallo(error);
}

public sealed class Result<T> : Result
{
    private readonly T? _valor;

    private Result(T? valor, Error? error) : base(error)
    {
        _valor = valor;
    }

    public T Valor => EsExitoso
        ? _valor!
        : throw new InvalidOperationException("Un resultado fallido no tiene valor.");

    internal static Result<T> Exito(T valor) => new(valor, null);

    internal static new Result<T> Fallo(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result<T>(default, error);
    }

#pragma warning disable CA2225
    public static implicit operator Result<T>(T valor) => Exito(valor);

    public static implicit operator Result<T>(Error error) => Fallo(error);
#pragma warning restore CA2225
}

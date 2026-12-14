namespace CorteLimpio.Domain.Conversacion;

/// <summary>Distingue un campo no enviado de uno enviado con <c>null</c> explícito (FR-008-07).</summary>
public readonly record struct Opcional<T>(bool Enviado, T Valor)
{
    public T O(T actual) => Enviado ? Valor : actual;
}

public static class Opcional
{
    public static Opcional<T> Con<T>(T valor) => new(true, valor);
}

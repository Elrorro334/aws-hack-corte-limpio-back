namespace CorteLimpio.Api.Seguridad;

public sealed class UsuarioNoAutenticadoException : Exception
{
    public UsuarioNoAutenticadoException()
        : base("La solicitud no tiene un usuario autenticado.")
    {
    }

    public UsuarioNoAutenticadoException(string message)
        : base(message)
    {
    }

    public UsuarioNoAutenticadoException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Api.Errores;

public static class ErroresApi
{
    public static readonly Error NoAutenticado = new(
        "NO_AUTENTICADO",
        "Inicia sesión para continuar.",
        TipoError.NoAutenticado);

    public static readonly Error Interno = new(
        "ERROR_INTERNO",
        "Ocurrió un error inesperado. Intenta de nuevo.",
        TipoError.Interno);
}

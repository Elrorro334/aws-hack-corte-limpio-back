namespace CorteLimpio.Application.Cotizaciones.Comun;

public static class IdentificadorCotizacion
{
    private const string AlfabetoCrockford = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    public static bool EsValido(string? id) =>
        id is { Length: 26 } && id.All(AlfabetoCrockford.Contains);
}

namespace CorteLimpio.Api.Configuracion;

public static class ConfiguracionSsm
{
    public const string ClaveRuta = "CONFIG_SSM_PATH";

    public static IConfigurationBuilder AgregarParametrosSsm(this IConfigurationBuilder builder, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configuracion);

        var ruta = configuracion[ClaveRuta]?.Trim();
        if (string.IsNullOrEmpty(ruta))
        {
            return builder;
        }

        if (!ruta.StartsWith('/') || ruta.EndsWith('/') || ruta.Contains("//", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"La variable {ClaveRuta} debe ser una ruta de SSM como /corte-limpio.");
        }

        return builder.AddSystemsManager(fuente =>
        {
            fuente.Path = ruta;
            fuente.Optional = false;
        });
    }
}

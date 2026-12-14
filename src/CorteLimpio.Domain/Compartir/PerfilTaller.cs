using System.Net.Mail;
using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Domain.Compartir;

/// <summary>Datos del negocio del aluminero que aparecen en la vista pública y en el PDF (FR-007-02).</summary>
public sealed record PerfilTaller
{
    public const int NombreMinimo = 2;
    public const int NombreMaximo = 80;
    public const int CorreoMaximo = 120;
    public const int CiudadMaxima = 60;
    public const int TextoLargoMaximo = 600;
    public const int VigenciaMinima = 1;
    public const int VigenciaMaxima = 90;
    public const int VigenciaPorDefecto = 15;

    private PerfilTaller(
        string nombreTaller,
        string? telefono,
        string? correo,
        string? ciudad,
        int vigenciaDias,
        string? condiciones,
        string plantillaMensaje,
        DateTimeOffset actualizadoEn)
    {
        NombreTaller = nombreTaller;
        Telefono = telefono;
        Correo = correo;
        Ciudad = ciudad;
        VigenciaDias = vigenciaDias;
        Condiciones = condiciones;
        PlantillaMensaje = plantillaMensaje;
        ActualizadoEn = actualizadoEn;
    }

    public string NombreTaller { get; }

    public string? Telefono { get; }

    public string? Correo { get; }

    public string? Ciudad { get; }

    public int VigenciaDias { get; }

    public string? Condiciones { get; }

    public string PlantillaMensaje { get; }

    public DateTimeOffset ActualizadoEn { get; }

    public static Result<PerfilTaller> Crear(
        string? nombreTaller,
        string? telefono,
        string? correo,
        string? ciudad,
        int? vigenciaDias,
        string? condiciones,
        string? plantillaMensaje,
        DateTimeOffset actualizadoEn)
    {
        var nombre = nombreTaller?.Trim();
        if (!TextoPerfil.EsValido(nombre, NombreMinimo, NombreMaximo))
        {
            return ErroresCompartir.Perfil($"El nombre del taller debe tener entre {NombreMinimo} y {NombreMaximo} caracteres, sin caracteres de control.");
        }

        if (telefono is not null && !EsTelefonoValido(telefono))
        {
            return ErroresCompartir.Perfil("El teléfono debe tener 10 dígitos.");
        }

        if (correo is not null && !EsCorreoValido(correo))
        {
            return ErroresCompartir.Perfil($"El correo no es válido o pasa de {CorreoMaximo} caracteres.");
        }

        var ciudadLimpia = ciudad?.Trim();
        if (ciudadLimpia is not null && !TextoPerfil.EsValido(ciudadLimpia, 1, CiudadMaxima))
        {
            return ErroresCompartir.Perfil($"La ciudad debe tener como máximo {CiudadMaxima} caracteres, sin caracteres de control.");
        }

        var vigencia = vigenciaDias ?? VigenciaPorDefecto;
        if (!EsVigenciaValida(vigencia))
        {
            return ErroresCompartir.Perfil($"La vigencia debe ser de {VigenciaMinima} a {VigenciaMaxima} días.");
        }

        var condicionesLimpias = condiciones?.Trim();
        if (condicionesLimpias is not null && !TextoPerfil.EsValido(condicionesLimpias, 1, TextoLargoMaximo))
        {
            return ErroresCompartir.Perfil($"Las condiciones deben tener como máximo {TextoLargoMaximo} caracteres, sin caracteres de control.");
        }

        var plantilla = plantillaMensaje?.Trim() ?? Compartir.PlantillaMensaje.PorDefecto;
        if (!Compartir.PlantillaMensaje.EsValida(plantilla))
        {
            return ErroresCompartir.Perfil(
                $"La plantilla debe incluir {{enlace}}, usar solo {{cliente}}, {{folio}}, {{taller}}, {{total}} y {{enlace}}, y tener como máximo {TextoLargoMaximo} caracteres.");
        }

        return new PerfilTaller(
            nombre!,
            telefono,
            correo,
            ciudadLimpia,
            vigencia,
            condicionesLimpias,
            plantilla,
            actualizadoEn.ToUniversalTime());
    }

    /// <summary>Reconstruye un perfil guardado; devuelve <c>null</c> si no cumple las reglas actuales.</summary>
    public static PerfilTaller? Rehidratar(
        string? nombreTaller,
        string? telefono,
        string? correo,
        string? ciudad,
        int vigenciaDias,
        string? condiciones,
        string? plantillaMensaje,
        DateTimeOffset actualizadoEn)
    {
        var perfil = Crear(nombreTaller, telefono, correo, ciudad, vigenciaDias, condiciones, plantillaMensaje, actualizadoEn);
        return perfil.EsExitoso ? perfil.Valor : null;
    }

    public static bool EsVigenciaValida(int dias) => dias is >= VigenciaMinima and <= VigenciaMaxima;

    public static bool EsTelefonoValido(string telefono) =>
        telefono.Length == 10 && telefono.All(char.IsAsciiDigit);

    public static bool EsCorreoValido(string correo)
    {
        if (!TextoPerfil.EsValido(correo, 3, CorreoMaximo) || correo.Any(char.IsWhiteSpace))
        {
            return false;
        }

        // Si la dirección analizada es idéntica al texto, no hay nombre visible ni partes extra.
        return MailAddress.TryCreate(correo, out var direccion)
            && string.Equals(direccion.Address, correo, StringComparison.Ordinal);
    }
}

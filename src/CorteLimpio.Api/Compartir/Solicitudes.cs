using System.Text.Json.Serialization;
using CorteLimpio.Application.Compartir;
using CorteLimpio.Domain.Compartir;

namespace CorteLimpio.Api.Compartir;

public sealed record GuardarPerfilSolicitud(
    string? NombreTaller,
    string? Telefono,
    string? Correo,
    string? Ciudad,
    int? VigenciaDias,
    string? Condiciones,
    string? PlantillaMensaje);

public sealed record CambiarClienteSolicitud
{
    [JsonRequired]
    public string? Cliente { get; init; }
}

public sealed record CompartirSolicitud(int? VigenciaDias, bool? NuevoEnlace);

/// <summary>Perfil del taller tal como lo define el contrato: los opcionales vacíos no se envían.</summary>
public sealed record PerfilTallerRespuesta(
    string NombreTaller,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Telefono,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Correo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Ciudad,
    int VigenciaDias,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Condiciones,
    string PlantillaMensaje,
    DateTimeOffset ActualizadoEn)
{
    public static PerfilTallerRespuesta Desde(PerfilTallerDto perfil)
    {
        ArgumentNullException.ThrowIfNull(perfil);
        return new(
            perfil.NombreTaller,
            perfil.Telefono,
            perfil.Correo,
            perfil.Ciudad,
            perfil.VigenciaDias,
            perfil.Condiciones,
            perfil.PlantillaMensaje,
            perfil.ActualizadoEn);
    }
}

/// <summary>Instantánea pública (FR-007-14 a 16): solo lo que ve el cliente final, sin identificadores internos.</summary>
public sealed record CotizacionPublicaRespuesta(
    string Folio,
    DateTimeOffset EmitidaEn,
    DateOnly VigenteHasta,
    TallerPublicoRespuesta Taller,
    string Cliente,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Condiciones,
    IReadOnlyList<PartidaPublica> Partidas,
    TotalesPublicos Totales)
{
    public static CotizacionPublicaRespuesta Desde(InstantaneaPublica instantanea)
    {
        ArgumentNullException.ThrowIfNull(instantanea);
        return new(
            instantanea.Folio,
            instantanea.EmitidaEn,
            instantanea.VigenteHasta,
            new TallerPublicoRespuesta(
                instantanea.Taller.Nombre,
                instantanea.Taller.Telefono,
                instantanea.Taller.Correo,
                instantanea.Taller.Ciudad),
            instantanea.Cliente,
            instantanea.Condiciones,
            instantanea.Partidas,
            instantanea.Totales);
    }
}

public sealed record TallerPublicoRespuesta(
    string Nombre,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Telefono,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Correo,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Ciudad);

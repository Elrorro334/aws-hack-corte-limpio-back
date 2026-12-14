using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Domain.Conversacion;

/// <summary>Campos que el copiloto pide reemplazar en una partida existente (FR-008-07).</summary>
public sealed record ActualizacionPartida(string PartidaId)
{
    public Opcional<TipoPieza> TipoPieza { get; init; }

    public Opcional<Medida?> Ancho { get; init; }

    public Opcional<Medida?> Alto { get; init; }

    public Opcional<int> Cantidad { get; init; }

    public Opcional<string?> LineaAluminio { get; init; }

    public Opcional<string?> Acabado { get; init; }

    public Opcional<string?> Vidrio { get; init; }

    public Opcional<string?> Notas { get; init; }

    public Opcional<IReadOnlyList<string>> Preguntas { get; init; }

    public EspecificacionPartida AplicarA(EspecificacionPartida actual)
    {
        ArgumentNullException.ThrowIfNull(actual);

        return new EspecificacionPartida(
            TipoPieza.O(actual.TipoPieza),
            Ancho.O(actual.Ancho),
            Alto.O(actual.Alto),
            Cantidad.O(actual.Cantidad),
            LineaAluminio.O(actual.LineaAluminio),
            Acabado.O(actual.Acabado),
            Vidrio.O(actual.Vidrio),
            Notas.O(actual.Notas),
            Preguntas.O(actual.Preguntas));
    }
}

/// <summary>Operaciones de un turno sobre las partidas (herramienta <c>aplicar_cambios</c>, spec 008).</summary>
public sealed record CambiosCotizacion(
    IReadOnlyList<EspecificacionPartida> Agregar,
    IReadOnlyList<ActualizacionPartida> Actualizar,
    IReadOnlyList<string> Eliminar)
{
    public bool EstaVacio => Agregar.Count + Actualizar.Count + Eliminar.Count == 0;
}

/// <summary>Ids afectados por un turno (FR-008-09).</summary>
public sealed record ResumenCambios(
    IReadOnlyList<string> Agregadas,
    IReadOnlyList<string> Actualizadas,
    IReadOnlyList<string> Eliminadas)
{
    public static ResumenCambios Vacio => new([], [], []);
}

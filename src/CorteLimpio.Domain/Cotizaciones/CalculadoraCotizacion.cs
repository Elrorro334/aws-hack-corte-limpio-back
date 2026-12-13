using CorteLimpio.Domain.Catalogo;

namespace CorteLimpio.Domain.Cotizaciones;

public static class CalculadoraCotizacion
{
    public static Partida CalcularPartida(string id, EspecificacionPartida especificacion, CatalogoPrecios catalogo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(especificacion);
        ArgumentNullException.ThrowIfNull(catalogo);

        var preguntasFaltantes = PreguntasPorDatosFaltantes(especificacion);
        if (preguntasFaltantes.Count > 0)
        {
            return new Partida
            {
                Id = id,
                Especificacion = especificacion,
                Estado = EstadoPartida.Incompleta,
                Preguntas = especificacion.Preguntas.Count >= preguntasFaltantes.Count
                    ? especificacion.Preguntas
                    : preguntasFaltantes,
                MaterialesFaltantes = []
            };
        }

        var ancho = especificacion.Ancho!.Value;
        var alto = especificacion.Alto!.Value;
        var cantidad = especificacion.Cantidad;
        var areaVidrio = Math.Round(ancho.Metros * alto.Metros * cantidad, 2, MidpointRounding.AwayFromZero);
        var metrosPerfil = Math.Round(
            2m * (ancho.Metros + alto.Metros) * especificacion.TipoPieza.FactorPerfil() * cantidad,
            2,
            MidpointRounding.AwayFromZero);

        var claveVidrio = especificacion.Vidrio!;
        var clavePerfil = CatalogoPrecios.ClavePerfil(especificacion.LineaAluminio!, especificacion.Acabado!);
        var claveManoObra = especificacion.TipoPieza.Clave();

        var vidrio = catalogo.Buscar(CategoriaMaterial.Vidrio, claveVidrio);
        var perfil = catalogo.Buscar(CategoriaMaterial.Perfil, clavePerfil);
        var manoObra = catalogo.Buscar(CategoriaMaterial.ManoObra, claveManoObra);

        var faltantes = new List<string>();
        if (vidrio is null)
        {
            faltantes.Add($"vidrio:{Material.ClaveNormalizada(claveVidrio)}");
        }

        if (perfil is null)
        {
            faltantes.Add($"perfil:{clavePerfil}");
        }

        if (manoObra is null)
        {
            faltantes.Add($"mano_obra:{claveManoObra}");
        }

        if (faltantes.Count > 0)
        {
            return new Partida
            {
                Id = id,
                Especificacion = especificacion,
                Estado = EstadoPartida.SinPrecio,
                Preguntas = especificacion.Preguntas,
                MaterialesFaltantes = faltantes,
                AreaVidrioM2 = areaVidrio,
                MetrosLinealesPerfil = metrosPerfil
            };
        }

        var importe = vidrio!.PrecioUnitario * areaVidrio
            + perfil!.PrecioUnitario * metrosPerfil
            + manoObra!.PrecioUnitario * cantidad;

        return new Partida
        {
            Id = id,
            Especificacion = especificacion,
            Estado = EstadoPartida.Completa,
            Preguntas = especificacion.Preguntas,
            MaterialesFaltantes = [],
            AreaVidrioM2 = areaVidrio,
            MetrosLinealesPerfil = metrosPerfil,
            Importe = importe
        };
    }

    public static Totales CalcularTotales(IEnumerable<Partida> partidas, decimal ivaTasa)
    {
        ArgumentNullException.ThrowIfNull(partidas);

        var subtotal = partidas
            .Where(p => p.Estado == EstadoPartida.Completa && p.Importe is not null)
            .Aggregate(Dinero.Cero, (acumulado, partida) => acumulado + partida.Importe!.Value);

        return Totales.Calcular(subtotal, ivaTasa);
    }

    private static List<string> PreguntasPorDatosFaltantes(EspecificacionPartida especificacion)
    {
        var preguntas = new List<string>();
        var pieza = especificacion.TipoPieza.Clave().Replace('_', ' ');

        if (especificacion.Ancho is null)
        {
            preguntas.Add($"¿Cuál es el ancho de la {pieza}?");
        }

        if (especificacion.Alto is null)
        {
            preguntas.Add($"¿Cuál es el alto de la {pieza}?");
        }

        if (string.IsNullOrWhiteSpace(especificacion.LineaAluminio))
        {
            preguntas.Add($"¿Qué línea de aluminio lleva la {pieza}?");
        }

        if (string.IsNullOrWhiteSpace(especificacion.Acabado))
        {
            preguntas.Add($"¿Qué acabado de aluminio lleva la {pieza}?");
        }

        if (string.IsNullOrWhiteSpace(especificacion.Vidrio))
        {
            preguntas.Add($"¿Qué tipo y espesor de vidrio lleva la {pieza}?");
        }

        return preguntas;
    }
}

using System.Globalization;
using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;
using CorteLimpio.Domain.Cotizaciones;

namespace CorteLimpio.Domain.Compartir;

/// <summary>Arma la instantánea pública con importes guardados y nombres legibles (FR-007-14 a 16, NFR-007-12).</summary>
public static class ConstructorInstantanea
{
    public const int MaximoPartidas = 50;

    public static InstantaneaPublica Construir(
        Cotizacion cotizacion,
        PerfilTaller perfil,
        IReadOnlyList<MaterialPersonal> catalogo,
        DateTimeOffset ahora,
        DateOnly vigenteHasta)
    {
        ArgumentNullException.ThrowIfNull(cotizacion);
        ArgumentNullException.ThrowIfNull(perfil);
        ArgumentNullException.ThrowIfNull(catalogo);
        if (ValidadorCompartir.Pendientes(cotizacion, perfil).Count > 0)
        {
            throw new InvalidOperationException("La cotización tiene pendientes y no se puede compartir.");
        }

        var partidas = cotizacion.Partidas
            .Select((partida, indice) => Partida(indice + 1, partida, catalogo))
            .ToList();

        var totales = cotizacion.Totales;
        return new InstantaneaPublica(
            Folio.De(cotizacion.Id),
            ahora.ToUniversalTime(),
            vigenteHasta,
            new TallerPublico(perfil.NombreTaller, perfil.Telefono, perfil.Correo, perfil.Ciudad),
            cotizacion.Cliente!,
            perfil.Condiciones,
            partidas,
            new TotalesPublicos(totales.Subtotal.Monto, totales.IvaTasa, totales.Iva.Monto, totales.Total.Monto, Dinero.MonedaMxn));
    }

    public static string Concepto(TipoPieza tipo) => tipo switch
    {
        TipoPieza.VentanaCorrediza => "Ventana corrediza",
        TipoPieza.VentanaFija => "Ventana fija",
        TipoPieza.PuertaAbatible => "Puerta abatible",
        TipoPieza.CancelBano => "Cancel de baño",
        TipoPieza.Vitrina => "Vitrina",
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, null)
    };

    public static string Medidas(int anchoMm, int altoMm) =>
        string.Create(CultureInfo.InvariantCulture, $"{anchoMm / 1000m:0.00} m × {altoMm / 1000m:0.00} m");

    public static decimal PrecioUnitario(decimal importe, int cantidad)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(cantidad, 1);
        return Math.Round(importe / cantidad, 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>Texto legible a partir de un valor capturado: sin guiones bajos y con mayúscula inicial.</summary>
    public static string Legible(string valor)
    {
        ArgumentNullException.ThrowIfNull(valor);
        var texto = string.Join(' ', valor.Replace('_', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return texto.Length == 0 ? texto : char.ToUpperInvariant(texto[0]) + texto[1..];
    }

    private static PartidaPublica Partida(int numero, Partida partida, IReadOnlyList<MaterialPersonal> catalogo)
    {
        var e = partida.Especificacion;
        var ancho = e.Ancho!.Value.Milimetros;
        var alto = e.Alto!.Value.Milimetros;
        var vidrio = Buscar(catalogo, CategoriaMaterial.Vidrio, e.Vidrio!);
        var perfil = Buscar(catalogo, CategoriaMaterial.Perfil, CatalogoPrecios.ClavePerfil(e.LineaAluminio!, e.Acabado!));
        var importe = partida.Importe!.Value.Monto;

        return new PartidaPublica(
            numero,
            Concepto(e.TipoPieza),
            e.Cantidad,
            ancho,
            alto,
            Medidas(ancho, alto),
            perfil?.Linea ?? Legible(e.LineaAluminio!),
            perfil?.Acabado ?? Legible(e.Acabado!),
            vidrio?.Nombre ?? Legible(e.Vidrio!),
            partida.AreaVidrioM2 ?? 0m,
            partida.MetrosLinealesPerfil ?? 0m,
            PrecioUnitario(importe, e.Cantidad),
            importe);
    }

    private static MaterialPersonal? Buscar(IReadOnlyList<MaterialPersonal> catalogo, CategoriaMaterial categoria, string clave)
    {
        var normalizada = Material.ClaveNormalizada(clave);
        return catalogo.FirstOrDefault(m => m.Categoria == categoria && m.Clave == normalizada);
    }
}

using CorteLimpio.Domain.Catalogo;
using CorteLimpio.Domain.Catalogo.Personal;

namespace CorteLimpio.Application.Abstractions.Puertos;

/// <summary>
/// Capa personal del catálogo en la partición del usuario (NFR-006-01). El propietario siempre
/// viene de <see cref="IUsuarioActual"/>, nunca del cuerpo ni de la ruta.
/// </summary>
public interface ICatalogoPersonalRepository
{
    Task<IReadOnlyList<RegistroPersonal>> ObtenerAsync(string propietarioId, CancellationToken cancellationToken);

    /// <summary>Crea el registro solo si no existe; devuelve <c>false</c> si ya existía.</summary>
    Task<bool> CrearAsync(string propietarioId, RegistroPersonal registro, CancellationToken cancellationToken);

    Task GuardarAsync(string propietarioId, RegistroPersonal registro, CancellationToken cancellationToken);

    /// <summary>Borra el registro solo si existe; devuelve <c>false</c> si no existía.</summary>
    Task<bool> BorrarAsync(string propietarioId, CategoriaMaterial categoria, string clave, CancellationToken cancellationToken);

    /// <summary>
    /// Cambia la clave de un material propio en una sola transacción: crea <paramref name="nuevo"/>
    /// solo si su clave está libre y borra <paramref name="claveAnterior"/> solo si existe.
    /// Devuelve <c>false</c> si alguna condición falla (no se escribe nada).
    /// </summary>
    Task<bool> RenombrarAsync(string propietarioId, string claveAnterior, RegistroPersonal nuevo, CancellationToken cancellationToken);

    /// <summary>
    /// Escribe el lote en grupos de 25 con reintentos de los elementos no procesados. Devuelve
    /// las operaciones que no se pudieron escribir (vacío si todo se escribió).
    /// </summary>
    Task<IReadOnlyList<OperacionLote>> EscribirLoteAsync(
        string propietarioId,
        IReadOnlyList<OperacionLote> operaciones,
        CancellationToken cancellationToken);
}

/// <summary>Escritura de un lote: guarda <see cref="Guardar"/> o, si es nulo, borra la clave.</summary>
public sealed record OperacionLote(CategoriaMaterial Categoria, string Clave, RegistroPersonal? Guardar)
{
    public static OperacionLote Escribir(RegistroPersonal registro)
    {
        ArgumentNullException.ThrowIfNull(registro);
        return new(registro.Categoria, registro.Clave, registro);
    }

    public static OperacionLote Quitar(CategoriaMaterial categoria, string clave) => new(categoria, clave, null);
}

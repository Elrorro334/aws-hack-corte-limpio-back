namespace CorteLimpio.Domain.Catalogo.Personal;

/// <summary>
/// Ítem de la capa personal del catálogo de un usuario (spec 006). Un ajuste cambia el precio
/// y/o el estado de un material base; un propio es un material creado por el usuario.
/// </summary>
public sealed record RegistroPersonal
{
    private RegistroPersonal(
        CategoriaMaterial categoria,
        string clave,
        bool esPropio,
        string? nombre,
        Dinero? precio,
        bool activo,
        string? linea,
        string? acabado,
        DateTimeOffset actualizadoEn)
    {
        Categoria = categoria;
        Clave = clave;
        EsPropio = esPropio;
        Nombre = nombre;
        Precio = precio;
        Activo = activo;
        Linea = linea;
        Acabado = acabado;
        ActualizadoEn = actualizadoEn;
    }

    public CategoriaMaterial Categoria { get; }

    public string Clave { get; }

    public bool EsPropio { get; }

    public string? Nombre { get; }

    public Dinero? Precio { get; }

    public bool Activo { get; }

    public string? Linea { get; }

    public string? Acabado { get; }

    public DateTimeOffset ActualizadoEn { get; }

    public static RegistroPersonal Ajuste(
        CategoriaMaterial categoria,
        string clave,
        Dinero? precio,
        bool activo,
        DateTimeOffset actualizadoEn)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clave);
        return new RegistroPersonal(categoria, clave, false, null, precio, activo, null, null, actualizadoEn);
    }

    public static RegistroPersonal Propio(
        CategoriaMaterial categoria,
        string clave,
        string nombre,
        Dinero precio,
        bool activo,
        string? linea,
        string? acabado,
        DateTimeOffset actualizadoEn)
    {
        if (!NombreMaterial.EsClaveValida(clave))
        {
            throw new ArgumentException("La clave del material propio no es válida.", nameof(clave));
        }

        if (!NombreMaterial.EsNombreValido(nombre))
        {
            throw new ArgumentException("El nombre del material propio no es válido.", nameof(nombre));
        }

        if (categoria == CategoriaMaterial.ManoObra)
        {
            throw new ArgumentException("La mano de obra no se crea como material propio.", nameof(categoria));
        }

        return new RegistroPersonal(categoria, clave, true, nombre, precio, activo, linea, acabado, actualizadoEn);
    }

    /// <summary>Copia con otro precio, estado o nombre; el nombre solo aplica a propios y se valida igual que al crearlo.</summary>
    public RegistroPersonal Con(Dinero? precio, bool activo, string? nombre, DateTimeOffset actualizadoEn)
    {
        if (EsPropio && nombre is not null && !NombreMaterial.EsNombreValido(nombre))
        {
            throw new ArgumentException("El nombre del material propio no es válido.", nameof(nombre));
        }

        return new(Categoria, Clave, EsPropio, EsPropio ? nombre ?? Nombre : null, precio, activo, Linea, Acabado, actualizadoEn);
    }
}

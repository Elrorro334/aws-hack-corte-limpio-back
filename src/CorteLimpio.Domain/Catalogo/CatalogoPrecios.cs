namespace CorteLimpio.Domain.Catalogo;

public sealed class CatalogoPrecios
{
    private readonly Dictionary<(CategoriaMaterial, string), Material> _materiales;

    public CatalogoPrecios(IEnumerable<Material> materiales)
    {
        ArgumentNullException.ThrowIfNull(materiales);
        Materiales = [.. materiales];
        _materiales = new Dictionary<(CategoriaMaterial, string), Material>();
        foreach (var material in Materiales)
        {
            _materiales[(material.Categoria, material.Clave)] = material;
        }
    }

    public IReadOnlyList<Material> Materiales { get; }

    public Material? Buscar(CategoriaMaterial categoria, string clave)
    {
        if (string.IsNullOrWhiteSpace(clave))
        {
            return null;
        }

        return _materiales.GetValueOrDefault((categoria, Material.ClaveNormalizada(clave)));
    }

    public IReadOnlyList<string> Claves(CategoriaMaterial categoria) =>
        [.. Materiales.Where(m => m.Categoria == categoria).Select(m => m.Clave)];

    public static string ClavePerfil(string lineaAluminio, string acabado)
    {
        var linea = Material.ClaveNormalizada(lineaAluminio);
        var sufijo = $"_{Material.ClaveNormalizada(acabado)}";
        return linea.EndsWith(sufijo, StringComparison.Ordinal) ? linea : $"{linea}{sufijo}";
    }
}

namespace CorteLimpio.Domain.Catalogo.Personal;

/// <summary>
/// Combina el catálogo base con la capa personal (plan 006, sección 3):
/// 1) un ajuste cambia precio y/o estado de un base; 2) se agregan los propios y, si uno
/// choca con una clave base, gana el base; 3) el efectivo contiene solo los activos.
/// </summary>
public static class CombinadorCatalogo
{
    public static CatalogoCombinado Combinar(CatalogoPrecios catalogoBase, IEnumerable<RegistroPersonal> capa)
    {
        ArgumentNullException.ThrowIfNull(catalogoBase);
        ArgumentNullException.ThrowIfNull(capa);

        var registros = capa.ToList();
        var ajustes = new Dictionary<(CategoriaMaterial, string), RegistroPersonal>();
        foreach (var ajuste in registros.Where(r => !r.EsPropio))
        {
            ajustes[(ajuste.Categoria, ajuste.Clave)] = ajuste;
        }

        var vista = new List<MaterialPersonal>();
        var clavesBase = new HashSet<(CategoriaMaterial, string)>();

        foreach (var material in catalogoBase.Materiales)
        {
            clavesBase.Add((material.Categoria, material.Clave));
            if (ajustes.TryGetValue((material.Categoria, material.Clave), out var ajuste))
            {
                vista.Add(new MaterialPersonal(
                    material.Clave,
                    material.Nombre,
                    material.Categoria,
                    material.Unidad,
                    ajuste.Precio ?? material.PrecioUnitario,
                    OrigenMaterial.Ajustado,
                    ajuste.Activo,
                    material.PrecioUnitario,
                    null,
                    null,
                    ajuste.ActualizadoEn));
                continue;
            }

            vista.Add(new MaterialPersonal(
                material.Clave,
                material.Nombre,
                material.Categoria,
                material.Unidad,
                material.PrecioUnitario,
                OrigenMaterial.Base,
                true,
                null,
                null,
                null,
                null));
        }

        var conflictos = new List<RegistroPersonal>();
        var propios = 0;
        foreach (var propio in registros.Where(r => r.EsPropio))
        {
            propios++;
            var choca = clavesBase.Contains((propio.Categoria, propio.Clave));
            if (choca)
            {
                conflictos.Add(propio);
            }

            vista.Add(new MaterialPersonal(
                propio.Clave,
                propio.Nombre!,
                propio.Categoria,
                Material.UnidadDe(propio.Categoria),
                propio.Precio!.Value,
                OrigenMaterial.Propio,
                propio.Activo && !choca,
                null,
                propio.Linea,
                propio.Acabado,
                propio.ActualizadoEn));
        }

        var ordenada = vista
            .OrderBy(m => m.Categoria)
            .ThenBy(m => m.Linea ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.Nombre, StringComparer.OrdinalIgnoreCase)
            .ThenBy(m => m.Clave, StringComparer.Ordinal)
            .ToList();

        var efectivo = new CatalogoPrecios(ordenada
            .Where(m => m.Activo)
            .Select(m => Material.Crear(m.Clave, m.Nombre, m.Categoria, m.Unidad, m.PrecioUnitario)));

        return new CatalogoCombinado(efectivo, ordenada, propios, conflictos);
    }
}

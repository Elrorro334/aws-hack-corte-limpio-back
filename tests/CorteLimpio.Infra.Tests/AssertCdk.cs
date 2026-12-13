using Amazon.CDK.Assertions;

namespace CorteLimpio.Infra.Tests;

[AttributeUsage(AttributeTargets.Method)]
internal sealed class AssertionMethodAttribute : Attribute;

internal static class AssertCdk
{
    [AssertionMethod]
    public static void AssertRecursoCon(this Template plantilla, string tipo, object propiedades) =>
        plantilla.HasResourceProperties(tipo, propiedades);

    [AssertionMethod]
    public static void AssertRecurso(this Template plantilla, string tipo, object definicion) =>
        plantilla.HasResource(tipo, definicion);

    [AssertionMethod]
    public static void AssertCantidad(this Template plantilla, string tipo, int cantidad) =>
        plantilla.ResourceCountIs(tipo, cantidad);

    [AssertionMethod]
    public static void AssertSalida(this Template plantilla, string id, object definicion) =>
        plantilla.HasOutput(id, definicion);
}

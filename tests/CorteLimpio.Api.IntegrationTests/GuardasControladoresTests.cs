using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Xunit;

namespace CorteLimpio.Api.IntegrationTests;

/// <summary>Cada acción rechaza un cuerpo o un handler nulos antes de hacer cualquier otra cosa.</summary>
public sealed class GuardasControladoresTests
{
    private static readonly string[] Guardados = ["solicitud", "handler"];

    public static TheoryData<string, string> Casos()
    {
        var datos = new TheoryData<string, string>();
        foreach (var (accion, parametro) in Acciones()
            .SelectMany(a => a.GetParameters().Where(p => Guardados.Contains(p.Name) && !AdmiteNulo(p)).Select(p => (a, p.Name!))))
        {
            datos.Add($"{accion.DeclaringType!.Name}.{accion.Name}", parametro);
        }

        return datos;
    }

    private static bool AdmiteNulo(ParameterInfo parametro) =>
        new NullabilityInfoContext().Create(parametro).WriteState == NullabilityState.Nullable;

    private static IEnumerable<MethodInfo> Acciones() =>
        typeof(Program).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(ControllerBase)))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => m.ReturnType == typeof(Task<IActionResult>));

    private static object? Valor(Type tipo) =>
        tipo == typeof(string) ? "01JF0000000000000000000001"
        : tipo == typeof(CancellationToken) ? CancellationToken.None
        : tipo.IsValueType ? Activator.CreateInstance(tipo)
        : tipo.IsInterface ? Substitute.For([tipo], [])
        : RuntimeHelpers.GetUninitializedObject(tipo);

    [Theory]
    [MemberData(nameof(Casos))]
    public async Task ParametroNulo_LanzaAntesDeUsarLoDemas(string accion, string parametro)
    {
        var metodo = Acciones().Single(a => $"{a.DeclaringType!.Name}.{a.Name}" == accion);
        var controlador = Activator.CreateInstance(metodo.DeclaringType!)!;
        var argumentos = metodo.GetParameters().Select(p => p.Name == parametro ? null : Valor(p.ParameterType)).ToArray();

        var error = await Assert.ThrowsAsync<ArgumentNullException>(() => (Task<IActionResult>)metodo.Invoke(controlador, argumentos)!);

        Assert.Equal(parametro, error.ParamName);
    }

    [Fact]
    public void HayAccionesConGuardas() => Assert.True(Casos().Count >= 33);
}

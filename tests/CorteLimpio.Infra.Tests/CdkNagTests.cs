using Xunit;

namespace CorteLimpio.Infra.Tests;

[Collection(PlantillaStack.Coleccion)]
public sealed class CdkNagTests
{
    [Fact]
    public void T_032_AwsSolutionsSinErrores()
    {
        var hallazgos = PlantillaStack.HallazgosNag();

        Assert.True(hallazgos.Count == 0, string.Join('\n', hallazgos));
    }
}

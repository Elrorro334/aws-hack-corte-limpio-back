using Xunit;
using NetArchTest.Rules;

namespace CorteLimpio.Architecture.Tests;

public sealed class DependencyRulesTests
{
    private const string Domain = "CorteLimpio.Domain";
    private const string Application = "CorteLimpio.Application";
    private const string Infrastructure = "CorteLimpio.Infrastructure";
    private const string Api = "CorteLimpio.Api";

    [Fact]
    public void Domain_NoDependeDeOtrasCapas()
    {
        var result = Types.InAssembly(typeof(Domain.AssemblyReference).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(Application, Infrastructure, Api, "Amazon", "Microsoft.AspNetCore")
            .GetResult();

        Assert.True(result.IsSuccessful);
    }

    [Fact]
    public void Application_SoloDependeDeDomain()
    {
        var result = Types.InAssembly(typeof(Application.AssemblyReference).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(Infrastructure, Api, "Amazon", "Microsoft.AspNetCore")
            .GetResult();

        Assert.True(result.IsSuccessful);
    }

    [Fact]
    public void Infrastructure_NoDependeDeApi()
    {
        var result = Types.InAssembly(typeof(Infrastructure.AssemblyReference).Assembly)
            .ShouldNot()
            .HaveDependencyOn(Api)
            .GetResult();

        Assert.True(result.IsSuccessful);
    }
}

using FluentAssertions;
using HouseFlow.API.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Moq;

namespace HouseFlow.UnitTests.Http;

/// <summary>Configurations refused at startup (security audit #531).</summary>
public class StartupGuardsTests
{
    private static IConfiguration Config(string? demoMode) => new ConfigurationBuilder()
        .AddInMemoryCollection(demoMode is null ? [] : new Dictionary<string, string?> { ["DEMO_MODE"] = demoMode })
        .Build();

    private static IHostEnvironment Env(string name)
    {
        var env = new Mock<IHostEnvironment>();
        env.SetupGet(e => e.EnvironmentName).Returns(name);
        return env.Object;
    }

    [Theory]
    [InlineData("true")]
    [InlineData("TRUE")]
    public void DemoMode_InProduction_Throws(string demoMode)
    {
        var act = () => StartupGuards.EnsureDemoModeAllowed(Config(demoMode), Env(Environments.Production));

        act.Should().Throw<InvalidOperationException>().WithMessage("*DEMO_MODE*Production*");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    [InlineData("")]
    public void NoDemoMode_InProduction_Starts(string? demoMode)
    {
        var act = () => StartupGuards.EnsureDemoModeAllowed(Config(demoMode), Env(Environments.Production));

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData("Staging")]
    [InlineData("Development")]
    [InlineData("CI")]
    public void DemoMode_OutsideProduction_IsKept(string environment)
    {
        var act = () => StartupGuards.EnsureDemoModeAllowed(Config("true"), Env(environment));

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData("CI")]
    public void WildcardCorsOrigin_OutsideDevelopment_Throws(string environment)
    {
        var act = () => StartupGuards.EnsureCorsOriginsAllowed(["*"], Env(environment));

        act.Should().Throw<InvalidOperationException>().WithMessage("*CORS__ORIGINS*");
    }

    [Fact]
    public void WildcardCorsOrigin_InDevelopment_IsKept()
    {
        var act = () => StartupGuards.EnsureCorsOriginsAllowed(["*"], Env(Environments.Development));

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData("Development")]
    public void ExplicitCorsOrigins_AreAccepted(string environment)
    {
        var act = () => StartupGuards.EnsureCorsOriginsAllowed(["https://www.houseflow.cloud", "http://localhost:3000"], Env(environment));

        act.Should().NotThrow();
    }
}

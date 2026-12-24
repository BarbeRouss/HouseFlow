using System.Net;
using FluentAssertions;

namespace HouseFlow.IntegrationTests.Http;

/// <summary>
/// The three probes of the API (#595): <c>/alive</c> (the process answers), <c>/health</c> (database),
/// <c>/health/jobs</c> (freshness of the nightly purge). Hangfire is disabled in the test host, so
/// <c>/health/jobs</c> has no check to run and answers 200. The behaviour with Hangfire enabled is covered by the
/// unit tests of <c>JobsHealthCheck</c> and <c>RecurringJobSuccessFilter</c>.
/// </summary>
[Collection("Integration")]
public class HealthProbesTests(IntegrationTestFixture fixture)
{
    [Theory]
    [InlineData("/alive")]
    [InlineData("/health")]
    [InlineData("/health/jobs")]
    public async Task Probe_IsAnonymousAndHealthy_WithAPlainTextBodyAndNoDetail(string path)
    {
        using var client = fixture.CreateApiClient();

        var response = await client.GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("Healthy");
    }
}

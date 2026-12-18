using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Contract;

/// <summary>
/// #480 — « today » is the caller's calendar day, sent as the <c>today</c> query parameter; dates are calendar days
/// (<c>yyyy-MM-dd</c>) that no time zone moves. Without the parameter the server takes its UTC day.
/// </summary>
[Collection("Integration")]
public class BusinessDateTests
{
    private readonly IntegrationTestFixture _fixture;

    public BusinessDateTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd");

    private async Task<(HttpClient Client, Guid DeviceId, Guid MaintenanceId, DateOnly Due)> AnnualTypeDueAsync()
    {
        var client = _fixture.CreateApiClient();
        var register = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequestDto(email: $"today-{Guid.NewGuid():N}@example.com", firstName: "To", lastName: "Day", password: "Password123!", consentAccepted: true));
        register.EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await register.Content.ReadAsJsonAsync<AuthResponseDto>())!.AccessToken);

        var houseId = await client.CreateHouseAsync();
        var device = await (await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices",
                new CreateDeviceRequestDto(maintenance: null, name: "Chaudière", type: "Chaudière Gaz", brand: null, model: null, installDate: null)))
            .Content.ReadAsJsonAsync<DeviceDto>();
        var type = await (await client.PostAsJsonAsync($"/api/v1/devices/{device!.Id}/maintenances", new CreateMaintenanceRequestDto("Entretien annuel", 12)))
            .Content.ReadAsJsonAsync<MaintenanceDto>();

        // Done a year ago: due today (UTC), or yesterday after a 29 February.
        var done = Today.AddMonths(-12);
        (await client.PostAsJsonAsync($"/api/v1/maintenances/{type!.Id}/interventions", new { date = Day(done) })).EnsureSuccessStatusCode();
        return (client, device.Id, type.Id, done.AddMonths(12));
    }

    [Fact]
    public async Task Dashboard_StatusFollowsTheCallersToday_NotTheServerClock()
    {
        var (client, _, maintenanceId, due) = await AnnualTypeDueAsync();

        var onTheDay = await client.GetFromJsonAsync<DashboardDto>($"/api/v1/dashboard?today={Day(due)}", JsonOptions);
        var nextDay = await client.GetFromJsonAsync<DashboardDto>($"/api/v1/dashboard?today={Day(due.AddDays(1))}", JsonOptions);

        onTheDay!.Tasks.Single(t => t.MaintenanceId == maintenanceId).Status.Should().Be("pending");
        nextDay!.Tasks.Single(t => t.MaintenanceId == maintenanceId).Status.Should().Be("overdue");
        // The due date is the same whatever « today » is: only the status moves.
        nextDay.Tasks.Single(t => t.MaintenanceId == maintenanceId).NextDueDate.Should().Be(due);
    }

    [Fact]
    public async Task DatesAreSerializedAsCalendarDays_WithoutTimeNorZone()
    {
        var (client, deviceId, _, due) = await AnnualTypeDueAsync();

        using var detail = JsonDocument.Parse(await client.GetStringAsync($"/api/v1/devices/{deviceId}?today={Day(due)}"));
        var maintenance = detail.RootElement.GetProperty("maintenances")[0];

        maintenance.GetProperty("nextDueDate").GetString().Should().Be(Day(due));
        maintenance.GetProperty("lastInterventionDate").GetString().Should().Be(Day(Today.AddMonths(-12)));
        detail.RootElement.GetProperty("createdAt").GetString().Should().EndWith("Z", "an instant stays a UTC date-time");
    }

    [Theory]
    [InlineData("/api/v1/dashboard")]
    [InlineData("/api/v1/due-dates")]
    [InlineData("/api/v1/houses")]
    public async Task AnAbsurdToday_Is400ValidationFailed(string url)
    {
        var (client, _, _, _) = await AnnualTypeDueAsync();

        var response = await client.GetAsync($"{url}?today=2000-01-01");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        (await response.ReadErrorCodeAsync()).Should().Be(ErrorCodes.ValidationFailed);
    }

    [Theory]
    [InlineData("not-a-date")]
    [InlineData("2026-13-45")]
    public async Task AnUnreadableToday_Is400(string today)
    {
        var (client, _, _, _) = await AnnualTypeDueAsync();

        (await client.GetAsync($"/api/v1/dashboard?today={today}")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task WithoutToday_TheUtcDayOfTheServerApplies()
    {
        var (client, _, maintenanceId, due) = await AnnualTypeDueAsync();

        var dashboard = await client.GetFromJsonAsync<DashboardDto>("/api/v1/dashboard", JsonOptions);

        // Due today or yesterday (UTC): never later than the UTC day, so it is a task to handle, not « à jour ».
        dashboard!.Tasks.Single(t => t.MaintenanceId == maintenanceId).NextDueDate.Should().Be(due);
    }

    [Fact]
    public async Task AnInterventionDatedTheCallersToday_IsAccepted_EvenWhenItIsTomorrowInUtc()
    {
        var (client, _, maintenanceId, _) = await AnnualTypeDueAsync();
        var callersDay = Today.AddDays(1); // a browser ahead of UTC

        var accepted = await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions?today={Day(callersDay)}", new { date = Day(callersDay) });
        var refused = await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions?today={Day(callersDay)}", new { date = Day(callersDay.AddDays(1)) });
        var refusedWithoutToday = await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions", new { date = Day(Today.AddDays(1)) });

        accepted.StatusCode.Should().Be(HttpStatusCode.Created);
        using var body = JsonDocument.Parse(await accepted.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("date").GetString().Should().Be(Day(callersDay));
        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        refusedWithoutToday.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}

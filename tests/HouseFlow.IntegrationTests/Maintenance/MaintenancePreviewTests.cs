using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using HouseFlow.Application.DTOs;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Maintenance;

/// <summary>
/// #479 — <c>POST /maintenances/preview</c>: the backend alone computes the due date and the status a form previews. The contract
/// test: for the same inputs and the same <c>today</c>, the preview gives what creating the maintenance then listing the device
/// reads back.
/// </summary>
[Collection("Integration")]
public class MaintenancePreviewTests
{
    private readonly IntegrationTestFixture _fixture;

    public MaintenancePreviewTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd");

    private async Task<(HttpClient Client, Guid DeviceId)> CreateClientWithDeviceAsync()
    {
        var client = _fixture.CreateApiClient();
        var register = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequestDto(email: $"preview-{Guid.NewGuid():N}@example.com", firstName: "Pre", lastName: "View", password: "Password123!", consentAccepted: true));
        register.EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await register.Content.ReadAsJsonAsync<AuthResponseDto>())!.AccessToken);

        var houseId = await client.CreateHouseAsync();
        var device = await (await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices",
                new CreateDeviceRequestDto(maintenance: null, name: "Chaudière", type: "Chaudière Gaz", brand: null, model: null, installDate: null)))
            .Content.ReadAsJsonAsync<DeviceDto>();
        return (client, device!.Id);
    }

    private static Task<HttpResponseMessage> PreviewAsync(HttpClient client, string? today, params object[] items) =>
        client.PostAsJsonAsync("/api/v1/maintenances/preview" + (today is null ? "" : $"?today={today}"), new { items });

    private static async Task<List<(string NextDueDate, string Status)>> ReadPreviewAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("items").EnumerateArray()
            .Select(i => (i.GetProperty("nextDueDate").GetString()!, i.GetProperty("status").GetString()!))
            .ToList();
    }

    [Fact]
    public async Task Preview_GivesTheSameDueDateAndStatusAsTheCreationReadsBack()
    {
        var (client, deviceId) = await CreateClientWithDeviceAsync();
        // The day before the server's UTC day: a caller west of Greenwich just after midnight UTC.
        var today = Day(Today.AddDays(-1));
        var cases = new object[]
        {
            new { intervalMonths = 12 },
            new { intervalMonths = 6, lastIntervention = new { kind = "Date", date = Day(Today.AddMonths(-5)) } },
            new { intervalMonths = 12, lastIntervention = new { kind = "Date", date = Day(Today.AddYears(-3)) } },
            new { intervalMonths = 1, scheduleMode = "FixedDate", anchorDay = 1, lastIntervention = new { kind = "Date", date = Day(Today.AddDays(-20)) } },
            new { intervalMonths = 12, scheduleMode = "FixedDate", anchorDay = 31, anchorMonth = 10 },
            new { intervalMonths = 3, scheduleMode = "FixedDate", anchorDay = 15, anchorMonth = 11, lastIntervention = new { kind = "Date", date = Day(Today.AddMonths(-2)) } },
            new { intervalMonths = 24, scheduleMode = "FixedDate", anchorDay = 1, anchorMonth = 10, anchorYear = 2027 },
            new { intervalMonths = 12, scheduleMode = "FixedDate", anchorDay = 1, anchorMonth = 10, anchorYear = 2031 }, // a year the grid does not need
            new { intervalMonths = 7, lastIntervention = new { kind = "Date", date = Day(Today.AddMonths(-6)) } },
        };

        var previews = await ReadPreviewAsync(await PreviewAsync(client, today, cases));

        previews.Should().HaveCount(cases.Length);
        for (var i = 0; i < cases.Length; i++)
        {
            var created = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances?today={today}", MergeName(cases[i], $"Type {i}"));
            created.StatusCode.Should().Be(HttpStatusCode.Created, $"case {i}");
            var typeId = (await created.Content.ReadAsJsonAsync<MaintenanceDto>())!.Id;

            var list = await client.GetFromJsonAsync<List<MaintenanceWithStatusDto>>($"/api/v1/devices/{deviceId}/maintenances?today={today}", JsonOptions);
            var read = list!.Single(t => t.Id == typeId);

            Day(read.NextDueDate!.Value).Should().Be(previews[i].NextDueDate, $"case {i}");
            read.Status.Should().Be(previews[i].Status, $"case {i}");
        }
    }

    // A creation body is the preview item plus a name.
    private static Dictionary<string, object?> MergeName(object item, string name)
    {
        var body = JsonSerializer.SerializeToElement(item).EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value);
        body["name"] = name;
        return body;
    }

    [Fact]
    public async Task Preview_WithoutToday_IsTheServersUtcDay()
    {
        var (client, _) = await CreateClientWithDeviceAsync();

        var result = (await ReadPreviewAsync(await PreviewAsync(client, null, new { intervalMonths = 12 }))).Single();

        result.NextDueDate.Should().Be(Day(Today.AddDays(30)));
        result.Status.Should().Be("pending");
    }

    [Fact]
    public async Task Preview_OneResultPerItem_InTheOrderOfTheRequest()
    {
        var (client, _) = await CreateClientWithDeviceAsync();

        var results = await ReadPreviewAsync(await PreviewAsync(client, Day(Today),
            new { intervalMonths = 12 },
            new { intervalMonths = 6, lastIntervention = new { kind = "Date", date = "2026-03-01" } },
            new { intervalMonths = 24, lastIntervention = new { kind = "Date", date = "2026-06-01" } }));

        results.Select(r => r.NextDueDate).Should().Equal(Day(Today.AddDays(30)), "2026-09-01", "2028-06-01");
    }

    [Fact]
    public async Task Preview_WritesNothing()
    {
        var (client, deviceId) = await CreateClientWithDeviceAsync();

        (await PreviewAsync(client, Day(Today), new { intervalMonths = 12 })).EnsureSuccessStatusCode();

        var list = await client.GetFromJsonAsync<List<MaintenanceWithStatusDto>>($"/api/v1/devices/{deviceId}/maintenances", JsonOptions);
        list.Should().BeEmpty();
    }

    [Fact]
    public async Task Preview_WithoutAuthentication_Is401()
    {
        var anonymous = _fixture.CreateApiClient();

        var response = await PreviewAsync(anonymous, null, new { intervalMonths = 12 });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Preview_InvalidInput_Is400_LikeTheCreation()
    {
        var (client, _) = await CreateClientWithDeviceAsync();
        var invalid = new object[]
        {
            new { intervalMonths = 0 },
            new { intervalMonths = 121 },
            new { intervalMonths = 12, scheduleMode = "FixedDate" },                       // no anchor day
            new { intervalMonths = 12, anchorDay = 1, anchorMonth = 10 },                  // an anchor without a fixed date
            new { intervalMonths = 12, lastIntervention = new { kind = "Date" } },         // no date
            new { intervalMonths = 12, lastIntervention = new { kind = "Date", date = Day(Today.AddDays(3)) } }, // in the future
        };

        foreach (var item in invalid)
        {
            var response = await PreviewAsync(client, null, item);
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest, JsonSerializer.Serialize(item));
            (await response.ReadErrorCodeAsync()).Should().Be("validation_failed");
        }
    }

    [Fact]
    public async Task Preview_NoPeriod_NoItem_OrTooManyItems_Is400()
    {
        var (client, _) = await CreateClientWithDeviceAsync();

        // « Sans période » has no due date to preview: the interval is required.
        (await client.PostAsJsonAsync("/api/v1/maintenances/preview", new { items = new[] { new { intervalMonths = (int?)null } } }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await PreviewAsync(client, null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await PreviewAsync(client, null, Enumerable.Range(0, 51).Select(_ => (object)new { intervalMonths = 12 }).ToArray()))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateIntervention_AnswersWithTheNextDueDateOfTheMaintenance()
    {
        var (client, deviceId) = await CreateClientWithDeviceAsync();
        var type = await (await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", new CreateMaintenanceRequestDto("Entretien annuel", 12)))
            .Content.ReadAsJsonAsync<MaintenanceDto>();
        var noPeriod = await (await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", new CreateMaintenanceRequestDto("Piles", null)))
            .Content.ReadAsJsonAsync<MaintenanceDto>();
        var done = Today.AddMonths(-2);

        var created = await client.PostAsJsonAsync($"/api/v1/maintenances/{type!.Id}/interventions?today={Day(Today)}", new { date = Day(done) });
        var noPeriodCreated = await client.PostAsJsonAsync($"/api/v1/maintenances/{noPeriod!.Id}/interventions?today={Day(Today)}", new { date = Day(done) });

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        using var doc = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("maintenanceNextDueDate").GetString().Should().Be(Day(done.AddMonths(12)));
        doc.RootElement.GetProperty("maintenanceName").GetString().Should().Be("Entretien annuel"); // still an Intervention
        using var none = JsonDocument.Parse(await noPeriodCreated.Content.ReadAsStringAsync());
        none.RootElement.TryGetProperty("maintenanceNextDueDate", out var next).Should().BeTrue();
        next.ValueKind.Should().Be(JsonValueKind.Null);
    }
}

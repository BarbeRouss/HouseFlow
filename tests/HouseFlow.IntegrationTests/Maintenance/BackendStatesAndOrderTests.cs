using FluentAssertions;
using HouseFlow.Application.DTOs;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Maintenance;

/// <summary>
/// #513: the backend decides the states (<c>to_fill</c>, <c>no_period</c>), the counters, the days left and the order of the
/// lists; the clients show them as received.
/// </summary>
[Collection("Integration")]
public class BackendStatesAndOrderTests
{
    private readonly IntegrationTestFixture _fixture;

    public BackendStatesAndOrderTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    // The caller's day, sent as `today`. The API refuses a `today` more than 2 days from its UTC date, so it is the real UTC day;
    // the dates below are built from it and the expected days left are derived from the same rule (last intervention + interval).
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);
    private static int DaysLeft(DateOnly last, int intervalMonths) => last.AddMonths(intervalMonths).DayNumber - Today.DayNumber;
    private static string Q => $"?today={Today:yyyy-MM-dd}";

    private static readonly System.Text.Json.JsonSerializerOptions JsonOptions = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    private async Task<HttpClient> CreateClientAsync()
    {
        var client = _fixture.CreateApiClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequestDto(firstName: "Test", lastName: "User",
            email: $"states-{Guid.NewGuid():N}@example.com", password: "Password123!", consentAccepted: true));
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadAsJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    private static async Task<Guid> CreateDeviceAsync(HttpClient client, Guid houseId, string name)
    {
        var device = await (await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices",
            new CreateDeviceRequestDto(maintenance: null, name: name, type: "Chaudière Gaz", brand: null, model: null, installDate: null)))
            .Content.ReadAsJsonAsync<DeviceDto>();
        return device!.Id;
    }

    /// <summary>Creates a maintenance; <paramref name="last"/> logs an intervention on that day (null: none).</summary>
    private static async Task AddAsync(HttpClient client, Guid deviceId, string name, int? intervalMonths, DateOnly? last = null)
    {
        var created = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", new { name, intervalMonths });
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        if (last is null) return;
        var id = (await created.Content.ReadAsJsonAsync<MaintenanceDto>())!.Id;
        (await client.PostAsJsonAsync($"/api/v1/maintenances/{id}/interventions", new { date = last.Value.ToString("yyyy-MM-dd") }))
            .StatusCode.Should().Be(HttpStatusCode.Created);
    }

    // Last interventions of a 12-month maintenance: due ~1 year ago (overdue), in ~5 days (pending: the window is
    // ~37 days for a yearly period), in ~11 months (up to date).
    private static DateOnly OverdueLast => Today.AddYears(-2);
    private static DateOnly PendingLast => Today.AddYears(-1).AddDays(5);
    private static DateOnly UpToDateLast => Today.AddMonths(-1);

    private static Task<T> GetAsync<T>(HttpClient client, string url) => client.GetFromJsonAsync<T>(url + Q, JsonOptions)!;

    [Fact]
    public async Task DeviceMaintenances_AreSortedByTheBackend_WithStatesAndDaysUntilDue()
    {
        var client = await CreateClientAsync();
        var houseId = await client.CreateHouseAsync();
        var deviceId = await CreateDeviceAsync(client, houseId, "Chaudière");
        await AddAsync(client, deviceId, "zz sans période, ancien", null, Today.AddYears(-1));
        await AddAsync(client, deviceId, "aa sans période, jamais", null);
        await AddAsync(client, deviceId, "yy sans période, récent", null, Today.AddDays(-3));
        await AddAsync(client, deviceId, "B à renseigner", 12);
        await AddAsync(client, deviceId, "a à renseigner", 12);
        await AddAsync(client, deviceId, "À jour", 12, UpToDateLast);
        await AddAsync(client, deviceId, "En retard", 12, OverdueLast);
        await AddAsync(client, deviceId, "À faire", 12, PendingLast);

        var list = await GetAsync<List<MaintenanceWithStatusDto>>(client, $"/api/v1/devices/{deviceId}/maintenances");

        list.Select(t => t.Name).Should().Equal(
            "En retard", "À faire", "À jour",
            "a à renseigner", "B à renseigner",
            "yy sans période, récent", "zz sans période, ancien", "aa sans période, jamais");
        list.Select(t => t.Status).Should().Equal(
            "overdue", "pending", "up_to_date", "to_fill", "to_fill", "no_period", "no_period", "no_period");
        list.Select(t => t.DaysUntilDue).Should().Equal(
            DaysLeft(OverdueLast, 12), DaysLeft(PendingLast, 12), DaysLeft(UpToDateLast, 12), null, null, null, null, null);

        // The device detail carries the same list, the same counters and the aggregate state.
        var detail = await GetAsync<DeviceDetailDto>(client, $"/api/v1/devices/{deviceId}");
        detail.Maintenances.Select(t => t.Name).Should().Equal(list.Select(t => t.Name));
        detail.Status.Should().Be("overdue");
        (detail.OverdueCount, detail.PendingCount, detail.UpToDateCount, detail.ToFillCount, detail.NoPeriodCount, detail.MaintenancesCount)
            .Should().Be((1, 1, 1, 2, 3, 8));
    }

    [Fact]
    public async Task HouseDevices_AndHouses_AreSortedByAggregateStatusThenName()
    {
        var client = await CreateClientAsync();
        var houseId = await client.CreateHouseAsync("Maison B");
        var noneDevice = await CreateDeviceAsync(client, houseId, "z vide");
        var noPeriodDevice = await CreateDeviceAsync(client, houseId, "Sans période");
        var upToDateDevice = await CreateDeviceAsync(client, houseId, "À jour");
        var toFillDevice = await CreateDeviceAsync(client, houseId, "À renseigner");
        var pendingDevice = await CreateDeviceAsync(client, houseId, "À faire");
        var overdueDevice = await CreateDeviceAsync(client, houseId, "En retard");
        var overdueDeviceBis = await CreateDeviceAsync(client, houseId, "alpha en retard");
        await AddAsync(client, noPeriodDevice, "Piles", null);
        await AddAsync(client, upToDateDevice, "Révision", 12, UpToDateLast);
        await AddAsync(client, toFillDevice, "Révision", 12);
        await AddAsync(client, pendingDevice, "Révision", 12, PendingLast);
        await AddAsync(client, overdueDevice, "Révision", 12, Today.AddYears(-3));
        await AddAsync(client, overdueDeviceBis, "Révision", 12, Today.AddYears(-3));

        var devices = await GetAsync<List<DeviceSummaryDto>>(client, $"/api/v1/houses/{houseId}/devices");

        devices.Select(d => d.Name).Should().Equal(
            "alpha en retard", "En retard", "À faire", "À renseigner", "À jour", "Sans période", "z vide");
        devices.Select(d => d.Status).Should().Equal("overdue", "overdue", "pending", "to_fill", "up_to_date", "no_period", "none");

        // The house detail lists its devices in the same order.
        var detail = await GetAsync<HouseDetailDto>(client, $"/api/v1/houses/{houseId}");
        detail.Devices.Select(d => d.Name).Should().Equal(devices.Select(d => d.Name));
        detail.Status.Should().Be("overdue");
        (detail.OverdueCount, detail.PendingCount, detail.UpToDateCount, detail.ToFillCount, detail.NoPeriodCount, detail.MaintenancesCount)
            .Should().Be((2, 1, 1, 1, 1, 6));

        // Houses: the worst aggregate state first, then the name.
        var calm = await client.CreateHouseAsync("Maison A calme");
        await AddAsync(client, await CreateDeviceAsync(client, calm, "Pompe"), "Révision", 12, UpToDateLast);
        await client.CreateHouseAsync("Maison C vide");
        var houses = await GetAsync<HousesListResponseDto>(client, "/api/v1/houses");

        houses.Houses.Select(h => h.Name).Should().Equal("Maison B", "Maison A calme", "Maison C vide");
        houses.Houses.Select(h => h.Status).Should().Equal("overdue", "up_to_date", "none");
    }

    [Fact]
    public async Task Dashboard_ExposesTheAggregateStatus_TheCountersAndDaysUntilDue()
    {
        var client = await CreateClientAsync();
        var houseId = await client.CreateHouseAsync();
        var deviceId = await CreateDeviceAsync(client, houseId, "Chaudière");
        var overdueLast = Today.AddYears(-1).AddDays(-4);
        var pendingLast = Today.AddYears(-1).AddDays(1);
        await AddAsync(client, deviceId, "En retard", 12, overdueLast);
        await AddAsync(client, deviceId, "À faire", 12, pendingLast);
        await AddAsync(client, deviceId, "À jour", 12, UpToDateLast);
        await AddAsync(client, deviceId, "À renseigner", 12);
        await AddAsync(client, deviceId, "Sans période", null);

        var dashboard = await GetAsync<DashboardDto>(client, "/api/v1/dashboard");

        dashboard.Status.Should().Be("overdue");
        (dashboard.OverdueCount, dashboard.PendingCount, dashboard.UpToDateCount, dashboard.ToFillCount, dashboard.NoPeriodCount, dashboard.TotalCount)
            .Should().Be((1, 1, 1, 1, 1, 5));
        dashboard.Tasks.Select(t => (t.MaintenanceName, t.DaysUntilDue)).Should().Equal(("En retard", DaysLeft(overdueLast, 12)), ("À faire", DaysLeft(pendingLast, 12)));
        dashboard.ToFill.Should().ContainSingle().Which.Status.Should().Be("to_fill");
        dashboard.ToFill.Single().DaysUntilDue.Should().BeNull();
    }
}

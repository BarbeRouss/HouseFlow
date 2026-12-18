using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Core.Entities;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Maintenance;

/// <summary>« Sans période » (issue #420): <c>Periodicity.None</c> — no due date, no status, ignored by every aggregate.</summary>
[Collection("Integration")]
public class NoPeriodTests
{
    private readonly IntegrationTestFixture _fixture;

    public NoPeriodTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    private static readonly System.Text.Json.JsonSerializerOptions JsonOptions = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    private async Task<(HttpClient client, Guid houseId, Guid deviceId)> CreateClientWithDeviceAsync()
    {
        var client = _fixture.CreateApiClient();
        var registerRequest = new RegisterRequestDto(firstName: "Test", lastName: "User",
            email: $"noperiod-{Guid.NewGuid():N}@example.com", password: "Password123!", consentAccepted: true);
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", registerRequest);
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadAsJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var houseId = await client.CreateHouseAsync();
        var deviceRequest = new CreateDeviceRequestDto(maintenanceType: null, name: "Détecteur", type: "Détecteur de Fumée",
            brand: null, model: null, installDate: null);
        var device = await (await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", deviceRequest))
            .Content.ReadAsJsonAsync<DeviceDto>();
        return (client, houseId, device!.Id);
    }

    private static Task<HttpResponseMessage> CreateTypeAsync(HttpClient client, Guid deviceId, object body) =>
        client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenance-types", body);

    private static Task<HttpResponseMessage> UpdateTypeAsync(HttpClient client, Guid typeId, object body) =>
        client.PutAsJsonAsync($"/api/v1/maintenance-types/{typeId}", body);

    private static async Task<List<MaintenanceTypeWithStatusDto>> ListTypesAsync(HttpClient client, Guid deviceId) =>
        (await client.GetFromJsonAsync<List<MaintenanceTypeWithStatusDto>>($"/api/v1/devices/{deviceId}/maintenance-types", JsonOptions))!;

    private static async Task<Guid> CreateNoPeriodAsync(HttpClient client, Guid deviceId, string name = "Piles")
    {
        var response = await CreateTypeAsync(client, deviceId, new { name, periodicity = "None" });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadAsJsonAsync<MaintenanceTypeDto>())!.Id;
    }

    private static string Today => DateTime.UtcNow.ToString("yyyy-MM-dd");

    #region Create

    [Fact]
    public async Task Create_None_ReturnsAnAfterLastTimeTypeWithNoAnchorNorInterval()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();

        var response = await CreateTypeAsync(client, deviceId, new { name = "Piles du détecteur", periodicity = "None" });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var type = await response.Content.ReadAsJsonAsync<MaintenanceTypeDto>();
        type!.Periodicity.Should().Be(Periodicity.None);
        type.ScheduleMode.Should().Be(ScheduleMode.AfterLastTime);
        type.AnchorDay.Should().BeNull();
        type.AnchorMonth.Should().BeNull();
        type.CustomMonths.Should().BeNull();
    }

    [Fact]
    public async Task List_NoPeriodType_HasStatusNone_AndNoDueDate_BeforeAndAfterARecord()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var typeId = await CreateNoPeriodAsync(client, deviceId);

        var before = (await ListTypesAsync(client, deviceId)).Single();
        before.Status.Should().Be("none");
        before.NextDueDate.Should().BeNull();
        before.LastMaintenanceDate.Should().BeNull();

        (await client.PostAsJsonAsync($"/api/v1/maintenance-types/{typeId}/instances", new { date = "2025-01-10", notes = "Piles neuves" }))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        var after = (await ListTypesAsync(client, deviceId)).Single();
        after.Status.Should().Be("none", "a type without period is never overdue, however old its last record");
        after.NextDueDate.Should().BeNull();
        after.LastMaintenanceDate.Should().Be(new DateTime(2025, 1, 10, 0, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task List_NextDueDate_StaysNonNullForTypesWithAPeriod()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        await CreateNoPeriodAsync(client, deviceId);
        await CreateTypeAsync(client, deviceId, new { name = "Annuel", periodicity = "Annual" });

        var types = await ListTypesAsync(client, deviceId);

        types.Single(t => t.Name == "Annuel").NextDueDate.Should().NotBeNull();
        types.Single(t => t.Name == "Piles").NextDueDate.Should().BeNull();
    }

    public static IEnumerable<object[]> ForbiddenWithNoPeriod() => new[]
    {
        new object[] { "customMonths", new { name = "X", periodicity = "None", customMonths = 6 } },
        new object[] { "customDays", new { name = "X", periodicity = "None", customDays = 90 } },
        new object[] { "fixed date", new { name = "X", periodicity = "None", scheduleMode = "FixedDate", anchorDay = 1 } },
        new object[] { "anchor day", new { name = "X", periodicity = "None", anchorDay = 1 } },
        new object[] { "anchor month", new { name = "X", periodicity = "None", anchorMonth = 10 } },
        new object[] { "last maintenance older", new { name = "X", periodicity = "None", lastMaintenance = new { kind = "Older" } } },
        new object[] { "last maintenance date", new { name = "X", periodicity = "None", lastMaintenance = new { kind = "Date", date = "2025-03-14" } } },
        new object[] { "last maintenance month", new { name = "X", periodicity = "None", lastMaintenance = new { kind = "Month", year = 2025, month = 3 } } },
    };

    [Theory]
    [MemberData(nameof(ForbiddenWithNoPeriod))]
    public async Task Create_None_WithWhatBelongsToAPeriod_Is400(string _, object body)
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();

        var response = await CreateTypeAsync(client, deviceId, body);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ListTypesAsync(client, deviceId)).Should().BeEmpty();
    }

    #endregion

    #region Update

    [Fact]
    public async Task Update_PeriodToNone_ClearsModeAnchorAndInterval_KeepsTheHistory()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var created = await (await CreateTypeAsync(client, deviceId, new { name = "Chaudière", periodicity = "Annual", scheduleMode = "FixedDate", anchorDay = 1, anchorMonth = 10 }))
            .Content.ReadAsJsonAsync<MaintenanceTypeDto>();
        await client.PostAsJsonAsync($"/api/v1/maintenance-types/{created!.Id}/instances", new { date = "2026-05-01" });

        var response = await UpdateTypeAsync(client, created.Id, new { periodicity = "None" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var read = (await ListTypesAsync(client, deviceId)).Single();
        read.Periodicity.Should().Be(Periodicity.None);
        read.ScheduleMode.Should().Be(ScheduleMode.AfterLastTime);
        read.AnchorDay.Should().BeNull();
        read.AnchorMonth.Should().BeNull();
        read.Status.Should().Be("none");
        read.NextDueDate.Should().BeNull();
        read.LastMaintenanceDate.Should().Be(new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc));
        var history = await client.GetFromJsonAsync<MaintenanceHistoryResponseDto>($"/api/v1/devices/{deviceId}/maintenance-history", JsonOptions);
        history!.Instances.Should().ContainSingle();
    }

    [Theory]
    [InlineData("customMonths")]
    [InlineData("scheduleMode")]
    [InlineData("anchorDay")]
    [InlineData("lastMaintenance")]
    public async Task Update_ToNone_WithWhatBelongsToAPeriod_Is400_AndStoresNothing(string field)
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var created = await (await CreateTypeAsync(client, deviceId, new { name = "Annuel", periodicity = "Annual" }))
            .Content.ReadAsJsonAsync<MaintenanceTypeDto>();
        object body = field switch
        {
            "customMonths" => new { periodicity = "None", customMonths = 6 },
            "scheduleMode" => new { periodicity = "None", scheduleMode = "FixedDate", anchorDay = 1 },
            "anchorDay" => new { periodicity = "None", anchorDay = 1 },
            _ => new { periodicity = "None", lastMaintenance = new { kind = "Older" } },
        };

        var response = await UpdateTypeAsync(client, created!.Id, body);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ListTypesAsync(client, deviceId)).Single().Periodicity.Should().Be(Periodicity.Annual);
    }

    [Fact]
    public async Task Update_NoneToPeriod_WithoutRecord_IsDueInThirtyDays_NotOverdue()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var typeId = await CreateNoPeriodAsync(client, deviceId);

        (await UpdateTypeAsync(client, typeId, new { periodicity = "Annual" })).StatusCode.Should().Be(HttpStatusCode.OK);

        var read = (await ListTypesAsync(client, deviceId)).Single();
        read.Periodicity.Should().Be(Periodicity.Annual);
        read.ScheduleMode.Should().Be(ScheduleMode.AfterLastTime);
        read.Status.Should().NotBe("overdue");
        read.NextDueDate.Should().NotBeNull();
        read.NextDueDate!.Value.Date.Should().BeCloseTo(ParisClock.Today().AddDays(30), TimeSpan.FromDays(1));
    }

    [Fact]
    public async Task Update_NoneToPeriod_WithARecord_IsDueOnePeriodAfterTheLastRecord()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var typeId = await CreateNoPeriodAsync(client, deviceId);
        var done = DateTime.UtcNow.AddMonths(-1);
        await client.PostAsJsonAsync($"/api/v1/maintenance-types/{typeId}/instances", new { date = done.ToString("yyyy-MM-dd") });

        (await UpdateTypeAsync(client, typeId, new { periodicity = "Semestrial" })).StatusCode.Should().Be(HttpStatusCode.OK);

        var read = (await ListTypesAsync(client, deviceId)).Single();
        read.NextDueDate!.Value.Date.Should().Be(done.Date.AddMonths(6));
        read.Status.Should().Be("up_to_date");
    }

    [Fact]
    public async Task Update_NoneToPeriod_WithARecord_RefusesALastMaintenanceChoice()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var typeId = await CreateNoPeriodAsync(client, deviceId);
        await client.PostAsJsonAsync($"/api/v1/maintenance-types/{typeId}/instances", new { date = Today });

        var response = await UpdateTypeAsync(client, typeId, new { periodicity = "Annual", lastMaintenance = new { kind = "Older" } });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ListTypesAsync(client, deviceId)).Single().Periodicity.Should().Be(Periodicity.None);
    }

    [Fact]
    public async Task Update_NoneToPeriod_Older_IsDueFromTheCreationDay()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var typeId = await CreateNoPeriodAsync(client, deviceId);

        (await UpdateTypeAsync(client, typeId, new { periodicity = "Annual", lastMaintenance = new { kind = "Older" } }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var read = (await ListTypesAsync(client, deviceId)).Single();
        read.NextDueDate!.Value.Date.Should().Be(ParisClock.Today());
    }

    [Fact]
    public async Task Update_NoneToPeriod_MonthChoice_CreatesTheApproximateRecord()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var typeId = await CreateNoPeriodAsync(client, deviceId);

        (await UpdateTypeAsync(client, typeId, new { periodicity = "Annual", lastMaintenance = new { kind = "Month", year = 2026, month = 2 } }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var read = (await ListTypesAsync(client, deviceId)).Single();
        read.LastMaintenanceDate.Should().Be(new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc));
        read.NextDueDate.Should().Be(new DateTime(2027, 2, 1, 0, 0, 0, DateTimeKind.Utc));
    }

    #endregion

    #region Aggregates

    [Fact]
    public async Task House_Device_Dashboard_IgnoreNoPeriodTypes()
    {
        var (client, houseId, deviceId) = await CreateClientWithDeviceAsync();
        await CreateNoPeriodAsync(client, deviceId, "Piles");
        await CreateNoPeriodAsync(client, deviceId, "Ampoule");

        var house = await client.GetFromJsonAsync<HouseDetailDto>($"/api/v1/houses/{houseId}", JsonOptions);
        house!.Status.Should().Be("none");
        house.UpToDateCount.Should().Be(0);
        house.OverdueCount.Should().Be(0);
        house.PendingCount.Should().Be(0);
        house.MaintenanceTypesCount.Should().Be(0);
        house.Devices.Single().Status.Should().Be("none");
        house.Devices.Single().NextDueDate.Should().BeNull();

        var list = await client.GetFromJsonAsync<HousesListResponseDto>("/api/v1/houses", JsonOptions);
        list!.Houses.Single().Status.Should().Be("none");

        var device = await client.GetFromJsonAsync<DeviceDetailDto>($"/api/v1/devices/{deviceId}", JsonOptions);
        device!.Status.Should().Be("none");
        device.UpToDateCount.Should().Be(0);
        device.MaintenanceTypes.Should().HaveCount(2);

        var dashboard = await client.GetFromJsonAsync<DashboardDto>("/api/v1/dashboard", JsonOptions);
        dashboard!.TotalCount.Should().Be(0);
        dashboard.Tasks.Should().BeEmpty();
        dashboard.NextTask.Should().BeNull();

        var upcoming = await client.GetFromJsonAsync<UpcomingTasksResponseDto>("/api/v1/upcoming-tasks", JsonOptions);
        upcoming!.Tasks.Should().BeEmpty();
    }

    [Fact]
    public async Task House_WithAnOverdueTypeAndANoPeriodOne_IsOverdue_AndCountsOnlyTheFirst()
    {
        var (client, houseId, deviceId) = await CreateClientWithDeviceAsync();
        var overdue = await (await CreateTypeAsync(client, deviceId, new { name = "Chaudière", periodicity = "Annual" }))
            .Content.ReadAsJsonAsync<MaintenanceTypeDto>();
        await client.PostAsJsonAsync($"/api/v1/maintenance-types/{overdue!.Id}/instances", new { date = DateTime.UtcNow.AddYears(-3).ToString("yyyy-MM-dd") });
        await CreateNoPeriodAsync(client, deviceId);

        var house = await client.GetFromJsonAsync<HouseDetailDto>($"/api/v1/houses/{houseId}", JsonOptions);

        house!.Status.Should().Be("overdue");
        house.OverdueCount.Should().Be(1);
        house.UpToDateCount.Should().Be(0);
        house.MaintenanceTypesCount.Should().Be(1);
        var dashboard = await client.GetFromJsonAsync<DashboardDto>("/api/v1/dashboard", JsonOptions);
        dashboard!.TotalCount.Should().Be(1);
        dashboard.ToHandleCount.Should().Be(1);
    }

    #endregion

    #region Export

    [Fact]
    public async Task Export_Json_CarriesTheNoPeriodType()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        await CreateNoPeriodAsync(client, deviceId, "Piles exportées");

        var json = await (await client.GetAsync("/api/v1/users/me/export")).Content.ReadAsJsonAsync<UserDataExportDto>();

        var type = json!.Houses.SelectMany(h => h.Devices).SelectMany(d => d.MaintenanceTypes).Single(t => t.Name == "Piles exportées");
        type.Periodicity.Should().Be("None");
        type.Status.Should().Be("none");
    }

    // One export per hour and per user: the CSV has its own user.
    [Fact]
    public async Task Export_Csv_CarriesTheNoPeriodType_WithAnEmptyIntervalAndAnchor()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        await CreateNoPeriodAsync(client, deviceId, "Piles exportées");

        var csv = await client.GetAsync("/api/v1/users/me/export?format=csv");

        csv.StatusCode.Should().Be(HttpStatusCode.OK);
        using var archive = new System.IO.Compression.ZipArchive(await csv.Content.ReadAsStreamAsync());
        using var reader = new StreamReader(archive.GetEntry("maintenance_types.csv")!.Open());
        var line = (await reader.ReadToEndAsync()).Split('\n').Single(l => l.Contains("Piles exportées"));
        var columns = line.TrimEnd('\r').Split(',');
        columns.Should().Contain("None").And.Contain("none").And.Contain("AfterLastTime");
    }

    #endregion
}

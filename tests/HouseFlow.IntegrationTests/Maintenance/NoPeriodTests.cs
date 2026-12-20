using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Core.Entities;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Maintenance;

/// <summary>« Sans période » (issue #420): <c>intervalMonths: null</c> — no due date, no status, ignored by every aggregate.</summary>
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
        var deviceRequest = new CreateDeviceRequestDto(maintenance: null, name: "Détecteur", type: "Détecteur de Fumée",
            brand: null, model: null, installDate: null);
        var device = await (await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", deviceRequest))
            .Content.ReadAsJsonAsync<DeviceDto>();
        return (client, houseId, device!.Id);
    }

    private static Task<HttpResponseMessage> CreateTypeAsync(HttpClient client, Guid deviceId, object body) =>
        client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", body);

    private static Task<HttpResponseMessage> UpdateTypeAsync(HttpClient client, Guid maintenanceId, object body) =>
        client.PutAsJsonAsync($"/api/v1/maintenances/{maintenanceId}", body);

    private static async Task<List<MaintenanceWithStatusDto>> ListTypesAsync(HttpClient client, Guid deviceId) =>
        (await client.GetFromJsonAsync<List<MaintenanceWithStatusDto>>($"/api/v1/devices/{deviceId}/maintenances", JsonOptions))!;

    private static async Task<Guid> CreateNoPeriodAsync(HttpClient client, Guid deviceId, string name = "Piles")
    {
        var response = await CreateTypeAsync(client, deviceId, new { name, intervalMonths = (int?)null });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadAsJsonAsync<MaintenanceDto>())!.Id;
    }

    private static string TodayText => DateTime.UtcNow.ToString("yyyy-MM-dd");

    #region Create

    [Fact]
    public async Task Create_NullInterval_ReturnsAnAfterLastTimeTypeWithNoAnchorNorInterval()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();

        var response = await CreateTypeAsync(client, deviceId, new { name = "Piles du détecteur", intervalMonths = (int?)null });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var type = await response.Content.ReadAsJsonAsync<MaintenanceDto>();
        type!.IntervalMonths.Should().BeNull();
        type.ScheduleMode.Should().Be(ScheduleMode.AfterLastTime);
        type.AnchorDay.Should().BeNull();
        type.AnchorMonth.Should().BeNull();
        type.AnchorYear.Should().BeNull();
    }

    [Fact]
    public async Task List_NoPeriodType_HasStatusNone_AndNoDueDate_BeforeAndAfterARecord()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var maintenanceId = await CreateNoPeriodAsync(client, deviceId);

        var before = (await ListTypesAsync(client, deviceId)).Single();
        before.Status.Should().Be("no_period");
        before.NextDueDate.Should().BeNull();
        before.LastInterventionDate.Should().BeNull();

        (await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions", new { date = "2025-01-10", notes = "Piles neuves" }))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        var after = (await ListTypesAsync(client, deviceId)).Single();
        after.Status.Should().Be("no_period", "a type without period is never overdue, however old its last record");
        after.NextDueDate.Should().BeNull();
        after.LastInterventionDate.Should().Be(new DateOnly(2025, 1, 10));
    }

    [Fact]
    public async Task List_NextDueDate_IsNonNullForATypeWithAPeriodAndARecord_NullOtherwise()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        await CreateNoPeriodAsync(client, deviceId);
        await CreateTypeAsync(client, deviceId, new { name = "Annuel", intervalMonths = 12, lastInterventionDate = Today.AddMonths(-1).ToString("yyyy-MM-dd") });
        await CreateTypeAsync(client, deviceId, new { name = "À renseigner", intervalMonths = 12 });

        var types = await ListTypesAsync(client, deviceId);

        types.Single(t => t.Name == "Annuel").NextDueDate.Should().NotBeNull();
        types.Single(t => t.Name == "Piles").NextDueDate.Should().BeNull();
        types.Single(t => t.Name == "À renseigner").NextDueDate.Should().BeNull("a period without any record is « À renseigner »");
    }

    public static IEnumerable<object[]> ForbiddenWithNoPeriod() => new[]
    {
        new object[] { "fixed date", new { name = "X", intervalMonths = (int?)null, scheduleMode = "FixedDate", anchorDay = 1 } },
        new object[] { "anchor day", new { name = "X", intervalMonths = (int?)null, anchorDay = 1 } },
        new object[] { "anchor month", new { name = "X", intervalMonths = (int?)null, anchorMonth = 10 } },
        new object[] { "anchor year", new { name = "X", intervalMonths = (int?)null, anchorYear = 2027 } },
        new object[] { "last intervention date", new { name = "X", intervalMonths = (int?)null, lastInterventionDate = "2025-03-14" } },
    };

    [Theory]
    [MemberData(nameof(ForbiddenWithNoPeriod))]
    public async Task Create_NullInterval_WithWhatBelongsToAPeriod_Is400(string _, object body)
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();

        var response = await CreateTypeAsync(client, deviceId, body);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ListTypesAsync(client, deviceId)).Should().BeEmpty();
    }

    [Fact]
    public async Task Create_NullInterval_WithTheRemovedLastInterventionProperty_IgnoresIt()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();

        // `lastIntervention` no longer exists: it is not read, so it cannot trigger the « no period » refusal either.
        var response = await CreateTypeAsync(client, deviceId,
            new { name = "Piles", intervalMonths = (int?)null, lastIntervention = new { kind = "Date", date = "2025-03-14" } });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var type = (await ListTypesAsync(client, deviceId)).Single();
        type.LastInterventionDate.Should().BeNull();
        type.Status.Should().Be("no_period");
    }

    #endregion

    #region Update

    [Fact]
    public async Task Update_PeriodToNull_ClearsModeAnchorAndInterval_KeepsTheHistory()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var created = await (await CreateTypeAsync(client, deviceId, new { name = "Chaudière", intervalMonths = 12, scheduleMode = "FixedDate", anchorDay = 1, anchorMonth = 10 }))
            .Content.ReadAsJsonAsync<MaintenanceDto>();
        await client.PostAsJsonAsync($"/api/v1/maintenances/{created!.Id}/interventions", new { date = "2026-05-01" });

        var response = await UpdateTypeAsync(client, created.Id, new { intervalMonths = (int?)null });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var read = (await ListTypesAsync(client, deviceId)).Single();
        read.IntervalMonths.Should().BeNull();
        read.ScheduleMode.Should().Be(ScheduleMode.AfterLastTime);
        read.AnchorDay.Should().BeNull();
        read.AnchorMonth.Should().BeNull();
        read.Status.Should().Be("no_period");
        read.NextDueDate.Should().BeNull();
        read.LastInterventionDate.Should().Be(new DateOnly(2026, 5, 1));
        var history = await client.GetFromJsonAsync<InterventionsResponseDto>($"/api/v1/devices/{deviceId}/interventions", JsonOptions);
        history!.Interventions.Should().ContainSingle();
    }

    [Theory]
    [InlineData("scheduleMode")]
    [InlineData("anchorDay")]
    [InlineData("anchorYear")]
    [InlineData("anchorMonth")]
    public async Task Update_ToNullInterval_WithWhatBelongsToAPeriod_Is400_AndStoresNothing(string field)
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var created = await (await CreateTypeAsync(client, deviceId, new { name = "Annuel", intervalMonths = 12 }))
            .Content.ReadAsJsonAsync<MaintenanceDto>();
        object body = field switch
        {
            "scheduleMode" => new { intervalMonths = (int?)null, scheduleMode = "FixedDate", anchorDay = 1 },
            "anchorDay" => new { intervalMonths = (int?)null, anchorDay = 1 },
            "anchorYear" => new { intervalMonths = (int?)null, anchorYear = 2027 },
            _ => new { intervalMonths = (int?)null, anchorMonth = 10 },
        };

        var response = await UpdateTypeAsync(client, created!.Id, body);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ListTypesAsync(client, deviceId)).Single().IntervalMonths.Should().Be(12);
    }

    [Fact]
    public async Task Update_WithoutIntervalMonths_LeavesTheTypeWithoutPeriod()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var maintenanceId = await CreateNoPeriodAsync(client, deviceId);

        (await UpdateTypeAsync(client, maintenanceId, new { name = "Piles renommées" })).StatusCode.Should().Be(HttpStatusCode.OK);

        var read = (await ListTypesAsync(client, deviceId)).Single();
        read.Name.Should().Be("Piles renommées");
        read.IntervalMonths.Should().BeNull("an absent intervalMonths leaves it unchanged");
        read.Status.Should().Be("no_period");
    }

    [Fact]
    public async Task Update_NoPeriodToInterval_WithoutRecord_IsToRenseigner()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var maintenanceId = await CreateNoPeriodAsync(client, deviceId);

        (await UpdateTypeAsync(client, maintenanceId, new { intervalMonths = 12 })).StatusCode.Should().Be(HttpStatusCode.OK);

        var read = (await ListTypesAsync(client, deviceId)).Single();
        read.IntervalMonths.Should().Be(12);
        read.ScheduleMode.Should().Be(ScheduleMode.AfterLastTime);
        read.NextDueDate.Should().BeNull("no record and no guessed date: « À renseigner »");
        read.Status.Should().Be("to_fill");
        var history = await client.GetFromJsonAsync<InterventionsResponseDto>($"/api/v1/devices/{deviceId}/interventions", JsonOptions);
        history!.Interventions.Should().BeEmpty();
    }

    [Fact]
    public async Task Update_NoPeriodToFixedDate_WithoutRecord_IsDueOnTheFirstGridDateFromToday()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var maintenanceId = await CreateNoPeriodAsync(client, deviceId);
        var today = Today;
        var anchorDay = today.Day <= 28 ? today.Day : 28;
        var onTheDay = new DateOnly(today.Year, today.Month, anchorDay);
        var expected = onTheDay >= today ? onTheDay : onTheDay.AddMonths(1);

        (await UpdateTypeAsync(client, maintenanceId, new { intervalMonths = 1, scheduleMode = "FixedDate", anchorDay }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var read = (await ListTypesAsync(client, deviceId)).Single();
        read.NextDueDate.Should().Be(expected);
        read.Status.Should().NotBe("overdue");
    }

    [Fact]
    public async Task Update_NoPeriodToInterval_WithARecord_IsDueOnePeriodAfterTheLastRecord()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var maintenanceId = await CreateNoPeriodAsync(client, deviceId);
        var done = Today.AddMonths(-1);
        await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions", new { date = done.ToString("yyyy-MM-dd") });

        (await UpdateTypeAsync(client, maintenanceId, new { intervalMonths = 6 })).StatusCode.Should().Be(HttpStatusCode.OK);

        var read = (await ListTypesAsync(client, deviceId)).Single();
        read.NextDueDate!.Value.Should().Be(done.AddMonths(6));
        read.Status.Should().Be("up_to_date");
    }

    [Fact]
    public async Task Update_NoPeriodToInterval_WithTheRemovedLastInterventionProperty_IgnoresIt()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var maintenanceId = await CreateNoPeriodAsync(client, deviceId);

        // `lastIntervention` is gone from PUT /maintenances/{id}: no record is created, no 400 is tied to it.
        var response = await UpdateTypeAsync(client, maintenanceId,
            new { intervalMonths = 12, lastIntervention = new { kind = "Month", year = 2026, month = 2 } });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var read = (await ListTypesAsync(client, deviceId)).Single();
        read.IntervalMonths.Should().Be(12);
        read.LastInterventionDate.Should().BeNull();
        read.NextDueDate.Should().BeNull();
        var history = await client.GetFromJsonAsync<InterventionsResponseDto>($"/api/v1/devices/{deviceId}/interventions", JsonOptions);
        history!.Interventions.Should().BeEmpty();
    }

    [Fact]
    public async Task Update_NoPeriodToInterval_WithARecordAndTheRemovedProperty_StillIgnoresIt()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var maintenanceId = await CreateNoPeriodAsync(client, deviceId);
        var done = Today.AddMonths(-1);
        await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions", new { date = done.ToString("yyyy-MM-dd") });

        var response = await UpdateTypeAsync(client, maintenanceId, new { intervalMonths = 12, lastIntervention = new { kind = "Older" } });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ListTypesAsync(client, deviceId)).Single().NextDueDate.Should().Be(done.AddMonths(12));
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
        house!.Status.Should().Be("no_period");
        house.UpToDateCount.Should().Be(0);
        house.OverdueCount.Should().Be(0);
        house.PendingCount.Should().Be(0);
        house.MaintenancesCount.Should().Be(2, "every maintenance is counted, « Sans période » included");
        house.Devices.Single().Status.Should().Be("no_period");
        house.Devices.Single().NextDueDate.Should().BeNull();
        house.ToFillCount.Should().Be(0); // only « Sans période »: nothing « À renseigner » (#510)
        house.Devices.Single().ToFillCount.Should().Be(0);

        var list = await client.GetFromJsonAsync<HousesListResponseDto>("/api/v1/houses", JsonOptions);
        list!.Houses.Single().Status.Should().Be("no_period");
        list.Houses.Single().ToFillCount.Should().Be(0);

        var device = await client.GetFromJsonAsync<DeviceDetailDto>($"/api/v1/devices/{deviceId}", JsonOptions);
        device!.Status.Should().Be("no_period");
        device.UpToDateCount.Should().Be(0);
        device.Maintenances.Should().HaveCount(2);

        var dashboard = await client.GetFromJsonAsync<DashboardDto>("/api/v1/dashboard", JsonOptions);
        dashboard!.TotalCount.Should().Be(2);
        dashboard.Tasks.Should().BeEmpty();
        dashboard.NextTask.Should().BeNull();

        var upcoming = await client.GetFromJsonAsync<DueDatesResponseDto>("/api/v1/due-dates", JsonOptions);
        upcoming!.DueDates.Should().BeEmpty();
    }

    [Fact]
    public async Task ToRenseignerTypes_AreIgnoredLikeNoPeriodOnes_ByHouseDeviceAndDashboard()
    {
        var (client, houseId, deviceId) = await CreateClientWithDeviceAsync();
        await CreateNoPeriodAsync(client, deviceId, "Piles");
        (await CreateTypeAsync(client, deviceId, new { name = "À renseigner", intervalMonths = 12 })).StatusCode.Should().Be(HttpStatusCode.Created);

        var house = await client.GetFromJsonAsync<HouseDetailDto>($"/api/v1/houses/{houseId}", JsonOptions);
        house!.Status.Should().Be("to_fill");
        house.MaintenancesCount.Should().Be(2, "« Sans période » and « À renseigner » are counted");
        house.PendingCount.Should().Be(0);
        house.OverdueCount.Should().Be(0);
        house.UpToDateCount.Should().Be(0);
        house.Devices.Single().NextDueDate.Should().BeNull();

        // #510: the screens tell « À renseigner » from « Sans période » with this counter — no status, outside MaintenancesCount for
        // the house, inside it for the device (the « Sans période » type is the other one).
        house.ToFillCount.Should().Be(1);
        house.Devices.Single().ToFillCount.Should().Be(1);
        house.Devices.Single().MaintenancesCount.Should().Be(2);
        var list = await client.GetFromJsonAsync<HousesListResponseDto>("/api/v1/houses", JsonOptions);
        list!.Houses.Single().ToFillCount.Should().Be(1);
        list.Houses.Single().Status.Should().Be("to_fill");
        var devices = await client.GetFromJsonAsync<List<DeviceSummaryDto>>($"/api/v1/houses/{houseId}/devices", JsonOptions);
        devices!.Single().ToFillCount.Should().Be(1);
        devices.Single().Status.Should().Be("to_fill");

        var dashboard = await client.GetFromJsonAsync<DashboardDto>("/api/v1/dashboard", JsonOptions);
        dashboard!.TotalCount.Should().Be(2);
        dashboard.Tasks.Should().BeEmpty();
        dashboard.NextTask.Should().BeNull();
        (await client.GetFromJsonAsync<DueDatesResponseDto>("/api/v1/due-dates", JsonOptions))!.DueDates.Should().BeEmpty();
        // « À renseigner » is listed apart (#481); « Sans période » never is.
        dashboard.ToFill.Should().ContainSingle().Which.MaintenanceName.Should().Be("À renseigner");
    }

    [Fact]
    public async Task House_WithAnOverdueTypeAndANoPeriodOne_IsOverdue_AndCountsOnlyTheFirst()
    {
        var (client, houseId, deviceId) = await CreateClientWithDeviceAsync();
        var overdue = await (await CreateTypeAsync(client, deviceId, new { name = "Chaudière", intervalMonths = 12 }))
            .Content.ReadAsJsonAsync<MaintenanceDto>();
        await client.PostAsJsonAsync($"/api/v1/maintenances/{overdue!.Id}/interventions", new { date = DateTime.UtcNow.AddYears(-3).ToString("yyyy-MM-dd") });
        await CreateNoPeriodAsync(client, deviceId);

        var house = await client.GetFromJsonAsync<HouseDetailDto>($"/api/v1/houses/{houseId}", JsonOptions);

        house!.Status.Should().Be("overdue");
        house.OverdueCount.Should().Be(1);
        house.UpToDateCount.Should().Be(0);
        house.MaintenancesCount.Should().Be(2, "« Sans période » is counted in the total, not in the fraction");
        var dashboard = await client.GetFromJsonAsync<DashboardDto>("/api/v1/dashboard", JsonOptions);
        dashboard!.TotalCount.Should().Be(2);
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

        var type = json!.Houses.SelectMany(h => h.Devices).SelectMany(d => d.Maintenances).Single(t => t.Name == "Piles exportées");
        type.IntervalMonths.Should().BeNull();
        type.Status.Should().Be("no_period");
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
        using var reader = new StreamReader(archive.GetEntry("maintenances.csv")!.Open());
        var line = (await reader.ReadToEndAsync()).Split('\n').Single(l => l.Contains("Piles exportées"));
        var columns = line.TrimEnd('\r').Split(',');
        // maintenanceId, deviceId, deviceName, houseId, name, intervalMonths, scheduleMode, anchorDay, anchorMonth, anchorYear, status, notes
        columns[5].Should().BeEmpty();
        columns.Should().Contain("no_period").And.Contain("AfterLastTime");
    }

    #endregion
}

using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Core.Entities;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Maintenance;

/// <summary>« À date fixe » (issue #294): creation, validation, update and the same due date on every screen.</summary>
[Collection("Integration")]
public class FixedDateScheduleTests
{
    private readonly IntegrationTestFixture _fixture;

    public FixedDateScheduleTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    private async Task<(HttpClient client, Guid houseId, Guid deviceId)> CreateClientWithDeviceAsync()
    {
        var client = _fixture.CreateApiClient();
        var registerRequest = new RegisterRequestDto(firstName: "Test", lastName: "User",
            email: $"fixed-{Guid.NewGuid():N}@example.com", password: "Password123!", consentAccepted: true);
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", registerRequest);
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadAsJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var houseId = await client.CreateHouseAsync();
        var deviceRequest = new CreateDeviceRequestDto(maintenance: null, name: "Chaudière", type: "Chaudière Gaz",
            brand: null, model: null, installDate: null);
        var device = await (await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", deviceRequest))
            .Content.ReadAsJsonAsync<DeviceDto>();
        return (client, houseId, device!.Id);
    }

    private static object Body(string name, int? intervalMonths, string? mode = null, int? anchorDay = null, int? anchorMonth = null,
        object? lastIntervention = null, int? anchorYear = null) => new
        {
            name,
            intervalMonths,
            scheduleMode = mode,
            anchorDay,
            anchorMonth,
            anchorYear,
            lastIntervention,
        };

    private static object Month(int year, int month) => new { kind = "Month", year, month };

    private static Task<HttpResponseMessage> CreateTypeAsync(HttpClient client, Guid deviceId, object body) =>
        client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", body);

    private static async Task<MaintenanceWithStatusDto> GetTypeAsync(HttpClient client, Guid deviceId, Guid maintenanceId)
    {
        var types = await client.GetFromJsonAsync<List<MaintenanceWithStatusDto>>($"/api/v1/devices/{deviceId}/maintenances",
            JsonOptions);
        return types!.Single(t => t.Id == maintenanceId);
    }

    private static readonly System.Text.Json.JsonSerializerOptions JsonOptions = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    #region Create

    [Fact]
    public async Task Create_WithoutScheduleMode_IsAfterLastTime_WithNoAnchor()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();

        var response = await CreateTypeAsync(client, deviceId, Body("Annuel", 12));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var type = await response.Content.ReadAsJsonAsync<MaintenanceDto>();
        type!.ScheduleMode.Should().Be(ScheduleMode.AfterLastTime);
        type.AnchorDay.Should().BeNull();
        type.AnchorMonth.Should().BeNull();
    }

    [Fact]
    public async Task Create_FixedDate_Monthly_StoresTheAnchor()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();

        var response = await CreateTypeAsync(client, deviceId, Body("Relevé compteur", 1, "FixedDate", anchorDay: 1));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var type = await response.Content.ReadAsJsonAsync<MaintenanceDto>();
        type!.ScheduleMode.Should().Be(ScheduleMode.FixedDate);
        type.AnchorDay.Should().Be(1);
        type.AnchorMonth.Should().BeNull();
    }

    [Fact]
    public async Task Create_FixedDate_Annual_StoresDayAndMonth_AndTheListReadsThemBack()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();

        var created = await (await CreateTypeAsync(client, deviceId, Body("Chaudière", 12, "FixedDate", 1, 10)))
            .Content.ReadAsJsonAsync<MaintenanceDto>();

        var read = await GetTypeAsync(client, deviceId, created!.Id);
        read.ScheduleMode.Should().Be(ScheduleMode.FixedDate);
        read.AnchorDay.Should().Be(1);
        read.AnchorMonth.Should().Be(10);
    }

    [Fact]
    public async Task Create_FixedDate_24Months_StoresTheYear_AndTheDueDateFollowsTheGrid()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();

        // Every 2 years from 1 October 2027; the record of 1 March 2026 covers 1 October 2025 (151 days away,
        // against 579 for 2027) → the next due date is 1 October 2027.
        var created = await (await CreateTypeAsync(client, deviceId,
                Body("Circuit", 24, "FixedDate", 1, 10, anchorYear: 2027, lastIntervention: Month(2026, 3))))
            .Content.ReadAsJsonAsync<MaintenanceDto>();

        created!.AnchorYear.Should().Be(2027);
        var read = await GetTypeAsync(client, deviceId, created.Id);
        read.ScheduleMode.Should().Be(ScheduleMode.FixedDate);
        read.AnchorDay.Should().Be(1);
        read.AnchorMonth.Should().Be(10);
        read.AnchorYear.Should().Be(2027);
        read.NextDueDate.Should().Be(new DateTime(2027, 10, 1, 0, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task Create_FixedDate_18Months_StoresTheIntervalAndTheYear_AndTheDueDateFollowsTheGrid()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();

        // Every 18 months from 15 January 2026: occurrences 2026-01-15, 2027-07-15, 2029-01-15… The record of
        // 1 March 2026 covers 2026-01-15 → next due date 2027-07-15.
        var created = await (await CreateTypeAsync(client, deviceId,
                Body("Filtre", 18, "FixedDate", 15, 1, anchorYear: 2026, lastIntervention: Month(2026, 3))))
            .Content.ReadAsJsonAsync<MaintenanceDto>();

        var read = await GetTypeAsync(client, deviceId, created!.Id);
        read.IntervalMonths.Should().Be(18);
        read.AnchorYear.Should().Be(2026);
        read.NextDueDate.Should().Be(new DateTime(2027, 7, 15, 0, 0, 0, DateTimeKind.Utc));
    }

    public static TheoryData<string, int?, string?, int?, int?, int?> InvalidFixedDateBodies => new()
    {
        { "7 months without year", 7, "FixedDate", 1, 1, null },
        { "24 months without year", 24, "FixedDate", 1, 1, null },
        { "24 months without month", 24, "FixedDate", 1, null, 2027 },
        { "Year below 2000", 24, "FixedDate", 1, 1, 1999 },
        { "Year above 2100", 24, "FixedDate", 1, 1, 2101 },
        { "Year in AfterLastTime", 24, "AfterLastTime", null, null, 2027 },
        { "Missing day", 12, "FixedDate", null, 10, null },
        { "Missing month (12 months)", 12, "FixedDate", 1, null, null },
        { "Missing month (3 months)", 3, "FixedDate", 1, null, null },
        { "Month in monthly", 1, "FixedDate", 1, 3, null },
        { "30 February", 12, "FixedDate", 30, 2, null },
        { "31 April", 6, "FixedDate", 31, 4, null },
        { "30 February in 24 months", 24, "FixedDate", 30, 2, 2027 },
        { "Anchor in AfterLastTime", 12, "AfterLastTime", 1, 10, null },
        { "Anchor with default mode", 1, null, 1, null, null },
        { "Interval 0", 0, null, null, null, null },
        { "Interval above 120", 121, null, null, null, null },
    };

    [Theory]
    [MemberData(nameof(InvalidFixedDateBodies))]
    public async Task Create_InconsistentSchedule_Returns400_AndStoresNothing(
        string scenario, int? intervalMonths, string? mode, int? day, int? month, int? year)
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();

        var response = await CreateTypeAsync(client, deviceId,
            Body("Refusé", intervalMonths, mode, day, month, anchorYear: year));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, scenario);
        var types = await client.GetFromJsonAsync<List<MaintenanceWithStatusDto>>($"/api/v1/devices/{deviceId}/maintenances", JsonOptions);
        types.Should().BeEmpty();
    }

    // 12 is a multiple of 1, 3, 6 and 12: the month alone places the grid, so no year is needed — and one that is sent is
    // tolerated and not stored (the response and the list carry a null year). An interval of 3, 6 or 12
    // months needs none either.
    [Theory]
    [InlineData(1, null, null)]
    [InlineData(3, 2, null)]
    [InlineData(6, 4, null)]
    [InlineData(12, 10, null)]
    [InlineData(1, null, 2027)]
    [InlineData(3, 2, 2027)]
    [InlineData(6, 4, 2027)]
    [InlineData(12, 10, 2027)]
    public async Task Create_FixedDate_IntervalDividing12_NeedsNoYear_AndDropsTheOneSent(int intervalMonths, int? month, int? sentYear)
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();

        var response = await CreateTypeAsync(client, deviceId,
            Body("Sans année", intervalMonths, "FixedDate", 1, month, anchorYear: sentYear));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await response.Content.ReadAsJsonAsync<MaintenanceDto>();
        created!.IntervalMonths.Should().Be(intervalMonths);
        created.AnchorYear.Should().BeNull();
        var read = await GetTypeAsync(client, deviceId, created.Id);
        read.AnchorMonth.Should().Be(month);
        read.AnchorYear.Should().BeNull();
    }

    [Fact]
    public async Task Create_FixedDate_29February_IsAccepted()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();

        var response = await CreateTypeAsync(client, deviceId, Body("Bissextile", 12, "FixedDate", 29, 2));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    #endregion

    #region Same due date everywhere

    [Fact]
    public async Task FixedDate_DueDateIsTheSameOnDeviceListHouseAndDashboard()
    {
        var (client, houseId, deviceId) = await CreateClientWithDeviceAsync();
        var today = ParisClock.Today();
        // Record on the 1st of the month three months ago → it covers that 1st → due on the 1st two months ago: overdue,
        // so the type is also listed by the dashboard and by the upcoming tasks.
        var recordMonth = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-3);
        var expectedDue = recordMonth.AddMonths(1);
        var created = await (await CreateTypeAsync(client, deviceId,
                Body("Relevé", 1, "FixedDate", anchorDay: 1, lastIntervention: Month(recordMonth.Year, recordMonth.Month))))
            .Content.ReadAsJsonAsync<MaintenanceDto>();

        var fromList = await GetTypeAsync(client, deviceId, created!.Id);
        var detail = await client.GetFromJsonAsync<DeviceDetailDto>($"/api/v1/devices/{deviceId}", JsonOptions);
        var devices = await client.GetFromJsonAsync<List<DeviceSummaryDto>>($"/api/v1/houses/{houseId}/devices", JsonOptions);
        var dashboard = await client.GetFromJsonAsync<DashboardDto>("/api/v1/dashboard", JsonOptions);
        var upcoming = await client.GetFromJsonAsync<DueDatesResponseDto>("/api/v1/due-dates", JsonOptions);

        fromList.NextDueDate.Should().Be(expectedDue);
        fromList.Status.Should().Be("overdue");
        detail!.Maintenances.Single().NextDueDate.Should().Be(expectedDue);
        devices!.Single().NextDueDate.Should().Be(expectedDue);
        devices.Single().Status.Should().Be("overdue");
        var task = dashboard!.Tasks.Single(t => t.MaintenanceId == created.Id);
        task.NextDueDate.Should().Be(expectedDue);
        task.Status.Should().Be("overdue");
        task.ScheduleMode.Should().Be("FixedDate");
        task.AnchorDay.Should().Be(1);
        task.IntervalMonths.Should().Be(1);
        var upcomingTask = upcoming!.DueDates.Single(t => t.MaintenanceId == created.Id);
        upcomingTask.NextDueDate.Should().Be(expectedDue);
        upcomingTask.IntervalMonths.Should().Be(1);
    }

    [Fact]
    public async Task FixedDate_RecordMadeEarly_DoesNotShiftTheGrid()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var created = await (await CreateTypeAsync(client, deviceId, Body("Relevé", 1, "FixedDate", anchorDay: 1)))
            .Content.ReadAsJsonAsync<MaintenanceDto>();
        var today = ParisClock.Today();

        await client.PostAsJsonAsync($"/api/v1/maintenances/{created!.Id}/interventions",
            new CreateInterventionRequestDto(date: today.AddDays(-1), cost: null, provider: null, notes: null));

        var read = await GetTypeAsync(client, deviceId, created.Id);
        var firstOfThisMonth = new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        // Done yesterday: the nearest occurrence is the 1st of this month or of the next one; the due date is the
        // occurrence after it — always on a 1st, whatever the day of the record.
        read.NextDueDate!.Value.Day.Should().Be(1);
        read.NextDueDate.Should().BeOnOrAfter(firstOfThisMonth.AddMonths(1)).And.BeOnOrBefore(firstOfThisMonth.AddMonths(2));
    }

    [Fact]
    public async Task AfterLastTime_TypesAreUnchanged()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var created = await (await CreateTypeAsync(client, deviceId, Body("Mensuel", 1, lastIntervention: Month(2026, 3))))
            .Content.ReadAsJsonAsync<MaintenanceDto>();

        var read = await GetTypeAsync(client, deviceId, created!.Id);

        read.ScheduleMode.Should().Be(ScheduleMode.AfterLastTime);
        read.NextDueDate.Should().Be(new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc));
    }

    #endregion

    #region Update

    private static Task<HttpResponseMessage> UpdateTypeAsync(HttpClient client, Guid maintenanceId, object body) =>
        client.PutAsJsonAsync($"/api/v1/maintenances/{maintenanceId}", body);

    [Fact]
    public async Task Update_SwitchesBetweenModes_AndRecomputesFromTheExistingHistory()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        // Record on 2026-03-01 (« mois » choice).
        var created = await (await CreateTypeAsync(client, deviceId, Body("Chaudière", 12, lastIntervention: Month(2026, 3))))
            .Content.ReadAsJsonAsync<MaintenanceDto>();
        (await GetTypeAsync(client, deviceId, created!.Id)).NextDueDate.Should().Be(new DateTime(2027, 3, 1, 0, 0, 0, DateTimeKind.Utc));

        // → fixed date, every 1 October: March 1 2026 is closer to Oct 1 2025 (151 days) than to Oct 1 2026 (214 days) → it covers
        // the previous one, and the due date is Oct 1 2026.
        var toFixed = await UpdateTypeAsync(client, created.Id, new { scheduleMode = "FixedDate", anchorDay = 1, anchorMonth = 10 });
        toFixed.StatusCode.Should().Be(HttpStatusCode.OK);
        var fixedRead = await GetTypeAsync(client, deviceId, created.Id);
        fixedRead.ScheduleMode.Should().Be(ScheduleMode.FixedDate);
        fixedRead.NextDueDate.Should().Be(new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc));

        // → back to « après la dernière fois »: the anchor is cleared and the due date is again last record + period.
        var toRolling = await UpdateTypeAsync(client, created.Id, new { scheduleMode = "AfterLastTime" });
        toRolling.StatusCode.Should().Be(HttpStatusCode.OK);
        var rollingRead = await GetTypeAsync(client, deviceId, created.Id);
        rollingRead.ScheduleMode.Should().Be(ScheduleMode.AfterLastTime);
        rollingRead.AnchorDay.Should().BeNull();
        rollingRead.AnchorMonth.Should().BeNull();
        rollingRead.NextDueDate.Should().Be(new DateTime(2027, 3, 1, 0, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task Update_OmittedScheduleFields_KeepTheirValue()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var created = await (await CreateTypeAsync(client, deviceId, Body("Chaudière", 12, "FixedDate", 1, 10)))
            .Content.ReadAsJsonAsync<MaintenanceDto>();

        var response = await UpdateTypeAsync(client, created!.Id, new { name = "Chaudière gaz" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var read = await GetTypeAsync(client, deviceId, created.Id);
        read.Name.Should().Be("Chaudière gaz");
        read.ScheduleMode.Should().Be(ScheduleMode.FixedDate);
        read.AnchorDay.Should().Be(1);
        read.AnchorMonth.Should().Be(10);
    }

    [Fact]
    public async Task Update_ValidatesTheMergedState()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var created = await (await CreateTypeAsync(client, deviceId, Body("Chaudière", 12, "FixedDate", 1, 10)))
            .Content.ReadAsJsonAsync<MaintenanceDto>();

        // Fixed date + an interval that needs the year of its first occurrence (the stored 12-month grid has none).
        (await UpdateTypeAsync(client, created!.Id, new { intervalMonths = 24 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await UpdateTypeAsync(client, created.Id, new { intervalMonths = 18 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        // An interval out of 1..120; a month sent for a monthly grid.
        (await UpdateTypeAsync(client, created.Id, new { intervalMonths = 0 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await UpdateTypeAsync(client, created.Id, new { intervalMonths = 121 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await UpdateTypeAsync(client, created.Id, new { intervalMonths = 1, anchorMonth = 10 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        // 30 February (day sent, month kept from the stored anchor… then changed to February).
        (await UpdateTypeAsync(client, created.Id, new { anchorDay = 30, anchorMonth = 2 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        // Anchor sent while going back to AfterLastTime.
        (await UpdateTypeAsync(client, created.Id, new { scheduleMode = "AfterLastTime", anchorDay = 1 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Nothing was stored by the refused updates.
        var read = await GetTypeAsync(client, deviceId, created.Id);
        read.ScheduleMode.Should().Be(ScheduleMode.FixedDate);
        read.IntervalMonths.Should().Be(12);
        read.AnchorDay.Should().Be(1);
        read.AnchorMonth.Should().Be(10);
    }

    [Fact]
    public async Task Update_AfterLastTimeType_CannotReceiveAnAnchorWithoutSwitchingMode()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var created = await (await CreateTypeAsync(client, deviceId, Body("Annuel", 12)))
            .Content.ReadAsJsonAsync<MaintenanceDto>();

        (await UpdateTypeAsync(client, created!.Id, new { anchorDay = 1, anchorMonth = 10 })).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Update_FixedDate1To12Months_NeedsAMonth_AndDropsItBackTo1()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var created = await (await CreateTypeAsync(client, deviceId, Body("Relevé", 1, "FixedDate", anchorDay: 1)))
            .Content.ReadAsJsonAsync<MaintenanceDto>();

        (await UpdateTypeAsync(client, created!.Id, new { intervalMonths = 12 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await UpdateTypeAsync(client, created.Id, new { intervalMonths = 12, anchorMonth = 10 })).StatusCode.Should().Be(HttpStatusCode.OK);
        // Back to monthly: the month of the previous grid is dropped, not rejected.
        (await UpdateTypeAsync(client, created.Id, new { intervalMonths = 1 })).StatusCode.Should().Be(HttpStatusCode.OK);

        var read = await GetTypeAsync(client, deviceId, created.Id);
        read.AnchorMonth.Should().BeNull();
        read.AnchorDay.Should().Be(1);
    }

    [Fact]
    public async Task Update_12To24To12Months_NeedsTheYear_AndDropsItBack()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var created = await (await CreateTypeAsync(client, deviceId, Body("Chaudière", 12, "FixedDate", 1, 10)))
            .Content.ReadAsJsonAsync<MaintenanceDto>();

        (await UpdateTypeAsync(client, created!.Id, new { intervalMonths = 24, anchorYear = 2027 })).StatusCode.Should().Be(HttpStatusCode.OK);
        var twoYears = await GetTypeAsync(client, deviceId, created.Id);
        twoYears.IntervalMonths.Should().Be(24);
        twoYears.AnchorYear.Should().Be(2027);
        twoYears.AnchorMonth.Should().Be(10);

        // Back to 12 months without a year in the request: the year of the previous grid is dropped, not rejected.
        (await UpdateTypeAsync(client, created.Id, new { intervalMonths = 12 })).StatusCode.Should().Be(HttpStatusCode.OK);
        var annual = await GetTypeAsync(client, deviceId, created.Id);
        annual.AnchorYear.Should().BeNull();
        annual.AnchorMonth.Should().Be(10);
        annual.ScheduleMode.Should().Be(ScheduleMode.FixedDate);

        // Explicit year with an interval that takes none: tolerated, and not stored.
        (await UpdateTypeAsync(client, created.Id, new { intervalMonths = 12, anchorYear = 2027 })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await UpdateTypeAsync(client, created.Id, new { anchorYear = 2027 })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetTypeAsync(client, deviceId, created.Id)).AnchorYear.Should().BeNull();
    }

    [Fact]
    public async Task Update_BackToAfterLastTime_ClearsTheYear_AndKeepsTheOmittedYearOtherwise()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var created = await (await CreateTypeAsync(client, deviceId,
                Body("Circuit", 24, "FixedDate", 1, 10, anchorYear: 2027)))
            .Content.ReadAsJsonAsync<MaintenanceDto>();

        (await UpdateTypeAsync(client, created!.Id, new { name = "Circuit frigorifique" })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await GetTypeAsync(client, deviceId, created.Id)).AnchorYear.Should().Be(2027);

        (await UpdateTypeAsync(client, created.Id, new { scheduleMode = "AfterLastTime" })).StatusCode.Should().Be(HttpStatusCode.OK);
        var read = await GetTypeAsync(client, deviceId, created.Id);
        read.AnchorYear.Should().BeNull();
        read.AnchorMonth.Should().BeNull();
        read.AnchorDay.Should().BeNull();
    }

    [Fact]
    public async Task Update_24To18MonthsFixedDate_KeepsTheYear_AndTakesTheInterval()
    {
        var (client, _, deviceId) = await CreateClientWithDeviceAsync();
        var created = await (await CreateTypeAsync(client, deviceId,
                Body("Circuit", 24, "FixedDate", 1, 10, anchorYear: 2027)))
            .Content.ReadAsJsonAsync<MaintenanceDto>();

        (await UpdateTypeAsync(client, created!.Id, new { intervalMonths = 18 })).StatusCode.Should().Be(HttpStatusCode.OK);

        var read = await GetTypeAsync(client, deviceId, created.Id);
        read.IntervalMonths.Should().Be(18);
        read.AnchorYear.Should().Be(2027);
    }

    #endregion
}

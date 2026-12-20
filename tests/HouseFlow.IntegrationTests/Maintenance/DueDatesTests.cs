using HouseFlow.Application.Common;
using FluentAssertions;
using HouseFlow.Application.DTOs;
using HouseFlow.Core.Entities;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Maintenance;

[Collection("Integration")]
public class DueDatesTests
{
    private readonly IntegrationTestFixture _fixture;

    public DueDatesTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    private HttpClient CreateClient() => _fixture.CreateApiClient();

    private async Task<(HttpClient client, Guid houseId, Guid deviceId)> CreateAuthenticatedClientWithDeviceAsync()
    {
        var client = CreateClient();
        var email = $"test-{Guid.NewGuid()}@example.com";
        var registerRequest = new RegisterRequestDto(firstName: "Test", lastName: "User", email: email, password: "Password123!", consentAccepted: true);

        var response = await client.PostAsJsonAsync("/api/v1/auth/register", registerRequest);
        response.EnsureSuccessStatusCode();

        var authResponse = await response.Content.ReadAsJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authResponse!.AccessToken);

        // Registration creates no house any more (onboarding P05 does): create one
        var houseId = await client.CreateHouseAsync();

        // Create a device
        var deviceRequest = new CreateDeviceRequestDto(maintenance: null, name: "Test Device", type: "Chaudiere Gaz", brand: "Viessmann", model: "Vitodens", installDate: null);
        var deviceResponse = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", deviceRequest);
        var device = await deviceResponse.Content.ReadAsJsonAsync<DeviceDto>();

        return (client, houseId, device!.Id);
    }

    /// <summary>A last intervention date that makes a type of <paramref name="months"/> months due in about 10 days (« À faire »).</summary>
    private static DateOnly DueInTenDays(int months) => Today.AddMonths(-months).AddDays(10);

    private static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd");

    #region Get Upcoming Tasks Tests

    [Fact]
    public async Task GetDueDates_NoMaintenances_ReturnsEmpty()
    {
        // Arrange
        var (client, _, _) = await CreateAuthenticatedClientWithDeviceAsync();

        // Act
        var response = await client.GetAsync("/api/v1/due-dates");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadAsJsonAsync<DueDatesResponseDto>();
        result.Should().NotBeNull();
        result!.DueDates.Should().BeEmpty();
        result.OverdueCount.Should().Be(0);
        result.PendingCount.Should().Be(0);
    }

    [Fact]
    public async Task GetDueDates_WithPendingMaintenance_ReturnsPendingTask()
    {
        // Arrange
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();

        // Create a maintenance type last done 12 months ago minus 10 days (due in 10 days = pending)
        var mtRequest = new CreateMaintenanceRequestDto("Revision Annuelle", 12, DueInTenDays(12));
        await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", mtRequest);

        // Act
        var response = await client.GetAsync("/api/v1/due-dates");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadAsJsonAsync<DueDatesResponseDto>();
        result.Should().NotBeNull();
        result!.DueDates.Should().HaveCount(1);
        result.PendingCount.Should().Be(1);
        result.OverdueCount.Should().Be(0);

        var task = result.DueDates.First();
        task.MaintenanceName.Should().Be("Revision Annuelle");
        task.Status.Should().Be("pending");
        task.DeviceId.Should().Be(deviceId);
    }

    [Fact]
    public async Task GetDueDates_WithUpToDateMaintenance_ReturnsEmpty()
    {
        // Arrange
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();

        // Create a maintenance type
        var mtRequest = new CreateMaintenanceRequestDto("Revision Annuelle", 12, null);
        var mtResponse = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", mtRequest);
        var mt = await mtResponse.Content.ReadAsJsonAsync<MaintenanceDto>();

        // Log a recent maintenance (today - should be up_to_date for annual)
        var logRequest = new CreateInterventionRequestDto(date: Today, cost: null, provider: null, notes: null);
        await client.PostAsJsonAsync($"/api/v1/maintenances/{mt!.Id}/interventions", logRequest);

        // Act
        var response = await client.GetAsync("/api/v1/due-dates");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadAsJsonAsync<DueDatesResponseDto>();
        result.Should().NotBeNull();
        result!.DueDates.Should().BeEmpty();
        result.PendingCount.Should().Be(0);
        result.OverdueCount.Should().Be(0);
    }

    [Fact]
    public async Task GetDueDates_WithOverdueMaintenance_ReturnsOverdueTask()
    {
        // Arrange
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();

        // Create a monthly maintenance type
        var mtRequest = new CreateMaintenanceRequestDto("Nettoyage Mensuel", 1, null);
        var mtResponse = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", mtRequest);
        var mt = await mtResponse.Content.ReadAsJsonAsync<MaintenanceDto>();

        // Log maintenance 2 months ago (should be overdue for monthly)
        var logRequest = new CreateInterventionRequestDto(date: Today.AddMonths(-2), cost: null, provider: null, notes: null);
        await client.PostAsJsonAsync($"/api/v1/maintenances/{mt!.Id}/interventions", logRequest);

        // Act
        var response = await client.GetAsync("/api/v1/due-dates");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadAsJsonAsync<DueDatesResponseDto>();
        result.Should().NotBeNull();
        result!.DueDates.Should().HaveCount(1);
        result.OverdueCount.Should().Be(1);

        var task = result.DueDates.First();
        task.Status.Should().Be("overdue");
    }

    [Fact]
    public async Task GetDueDates_Unauthenticated_Returns401()
    {
        // Arrange
        var client = CreateClient();

        // Act
        var response = await client.GetAsync("/api/v1/due-dates");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetDueDates_IncludesHouseAndDeviceInfo()
    {
        // Arrange
        var (client, houseId, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();

        // Create a maintenance type (due in 10 days)
        var mtRequest = new CreateMaintenanceRequestDto("Revision", 12, DueInTenDays(12));
        await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", mtRequest);

        // Act
        var response = await client.GetAsync("/api/v1/due-dates");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadAsJsonAsync<DueDatesResponseDto>();
        var task = result!.DueDates.First();

        task.HouseId.Should().Be(houseId);
        task.DeviceId.Should().Be(deviceId);
        task.DeviceName.Should().Be("Test Device");
        task.HouseName.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetDueDates_ReturnsTasksSortedByDueDate()
    {
        // Arrange
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();

        // Create a monthly maintenance type with old maintenance (overdue)
        var mt1Request = new CreateMaintenanceRequestDto("Nettoyage Mensuel", 1, null);
        var mt1Response = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", mt1Request);
        var mt1 = await mt1Response.Content.ReadAsJsonAsync<MaintenanceDto>();
        var log1 = new CreateInterventionRequestDto(date: Today.AddMonths(-3), cost: null, provider: null, notes: null);
        await client.PostAsJsonAsync($"/api/v1/maintenances/{mt1!.Id}/interventions", log1);

        // Create an annual maintenance type last done 10 days short of a year ago (due in 10 days)
        var mt2Request = new CreateMaintenanceRequestDto("Revision Annuelle", 12, DueInTenDays(12));
        await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", mt2Request);

        // Create a 3-month maintenance type with recent-ish maintenance (pending soon)
        var mt3Request = new CreateMaintenanceRequestDto("Nettoyage Trimestriel", 3, null);
        var mt3Response = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", mt3Request);
        var mt3 = await mt3Response.Content.ReadAsJsonAsync<MaintenanceDto>();
        var log3 = new CreateInterventionRequestDto(date: Today.AddMonths(-2), cost: null, provider: null, notes: null);
        await client.PostAsJsonAsync($"/api/v1/maintenances/{mt3!.Id}/interventions", log3);

        // Act
        var response = await client.GetAsync("/api/v1/due-dates");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadAsJsonAsync<DueDatesResponseDto>();
        result.Should().NotBeNull();
        result!.DueDates.Should().HaveCountGreaterThanOrEqualTo(2);

        // R1 sorts every task by due date — overdue ones naturally come first.
        var tasksList = result.DueDates.ToList();
        tasksList.Select(t => t.NextDueDate).Should().BeInAscendingOrder();
        tasksList[0].Status.Should().Be("overdue");
        tasksList[0].MaintenanceName.Should().Be("Nettoyage Mensuel");

        var soonTask = tasksList.Single(t => t.MaintenanceName == "Revision Annuelle");
        soonTask.Status.Should().Be("pending");
        soonTask.LastInterventionDate.Should().Be(DueInTenDays(12));
        (soonTask.NextDueDate!.Value.DayNumber - Today.DayNumber).Should().BeInRange(9, 11);
    }

    [Fact]
    public async Task GetDueDates_RespectsLimit()
    {
        // Arrange
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();

        // Create 3 maintenance types (all pending: due in 10 days, inside the 10 % window)
        var mt1Request = new CreateMaintenanceRequestDto("Type A", 12, DueInTenDays(12));
        await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", mt1Request);

        var mt2Request = new CreateMaintenanceRequestDto("Type B", 24, DueInTenDays(24));
        await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", mt2Request);

        var mt3Request = new CreateMaintenanceRequestDto("Type C", 12, DueInTenDays(12));
        await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", mt3Request);

        // Act - request with limit=2
        var response = await client.GetAsync("/api/v1/due-dates?limit=2");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadAsJsonAsync<DueDatesResponseDto>();
        result.Should().NotBeNull();
        result!.DueDates.Should().HaveCount(2);

        // Counts should reflect ALL tasks, not just the limited ones
        result.PendingCount.Should().Be(3);
    }

    [Fact]
    public async Task GetDueDates_OnlyReturnsUserTasks()
    {
        // Arrange - User 1 creates a device with maintenance type
        var (client1, _, deviceId1) = await CreateAuthenticatedClientWithDeviceAsync();
        var mt1Request = new CreateMaintenanceRequestDto("User1 Task", 12, DueInTenDays(12));
        await client1.PostAsJsonAsync($"/api/v1/devices/{deviceId1}/maintenances", mt1Request);

        // Arrange - User 2 creates their own device with maintenance type
        var (client2, _, deviceId2) = await CreateAuthenticatedClientWithDeviceAsync();
        var mt2Request = new CreateMaintenanceRequestDto("User2 Task", 12, DueInTenDays(12));
        await client2.PostAsJsonAsync($"/api/v1/devices/{deviceId2}/maintenances", mt2Request);

        // Act - User 1 fetches upcoming tasks
        var response1 = await client1.GetAsync("/api/v1/due-dates");
        var result1 = await response1.Content.ReadAsJsonAsync<DueDatesResponseDto>();

        // Act - User 2 fetches upcoming tasks
        var response2 = await client2.GetAsync("/api/v1/due-dates");
        var result2 = await response2.Content.ReadAsJsonAsync<DueDatesResponseDto>();

        // Assert - Each user only sees their own tasks
        result1!.DueDates.Should().HaveCount(1);
        result1.DueDates.First().MaintenanceName.Should().Be("User1 Task");

        result2!.DueDates.Should().HaveCount(1);
        result2.DueDates.First().MaintenanceName.Should().Be("User2 Task");
    }

    #endregion

    #region Redesign: dashboard (P07), R1/R2 rules, « Dernière intervention »

    private static CreateMaintenanceRequestDto TypeRequest(string name, int? intervalMonths, DateOnly? lastInterventionDate) =>
        new(name, intervalMonths, lastInterventionDate);

    [Fact]
    public async Task Dashboard_ReturnsEveryTaskToHandle_WithoutLimit_AndCounters()
    {
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        // 6 types due in 10 days (« À faire ») + 1 overdue + 1 up to date.
        for (var i = 0; i < 6; i++)
            await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", TypeRequest($"Due {i}", 12, DueInTenDays(12)));
        var overdue = await (await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances",
            TypeRequest("Overdue", 1, null))).Content.ReadAsJsonAsync<MaintenanceDto>();
        await client.PostAsJsonAsync($"/api/v1/maintenances/{overdue!.Id}/interventions",
            new CreateInterventionRequestDto(date: Today.AddMonths(-3), cost: null, provider: null, notes: null));
        var upToDate = await (await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances",
            TypeRequest("Fresh", 12, null))).Content.ReadAsJsonAsync<MaintenanceDto>();
        await client.PostAsJsonAsync($"/api/v1/maintenances/{upToDate!.Id}/interventions",
            new CreateInterventionRequestDto(date: Today.AddDays(-1), cost: null, provider: null, notes: null));

        var response = await client.GetAsync("/api/v1/dashboard");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var dashboard = await response.Content.ReadAsJsonAsync<DashboardDto>();
        dashboard!.Tasks.Should().HaveCount(7, "no limit of 5 any more");
        dashboard.ToHandleCount.Should().Be(7);
        dashboard.OverdueCount.Should().Be(1);
        dashboard.PendingCount.Should().Be(6);
        dashboard.UpToDateCount.Should().Be(1);
        dashboard.TotalCount.Should().Be(8);
        dashboard.Tasks.First().MaintenanceName.Should().Be("Overdue");
        dashboard.Tasks.Should().OnlyContain(t => t.CanLogInterventions);
        dashboard.NextTask!.MaintenanceName.Should().Be("Fresh");
        dashboard.NextTask.Status.Should().Be("up_to_date");
    }

    [Fact]
    public async Task Dashboard_AllUpToDate_HasNoTaskButANextOne()
    {
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        var today = Today;
        await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances",
            TypeRequest("Annual", 12, today));

        var dashboard = await (await client.GetAsync("/api/v1/dashboard")).Content.ReadAsJsonAsync<DashboardDto>();

        dashboard!.Tasks.Should().BeEmpty();
        dashboard.ToHandleCount.Should().Be(0);
        dashboard.TotalCount.Should().Be(1);
        dashboard.UpToDateCount.Should().Be(1);
        dashboard.NextTask.Should().NotBeNull();
        dashboard.NextTask!.NextDueDate.Should().Be(today.AddYears(1));
    }

    [Fact]
    public async Task Dashboard_NoHouse_IsEmpty()
    {
        var client = CreateClient();
        var register = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequestDto(email: $"test-{Guid.NewGuid()}@example.com", firstName: "No", lastName: "House", password: "Password123!", consentAccepted: true));
        var auth = await register.Content.ReadAsJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var dashboard = await (await client.GetAsync("/api/v1/dashboard")).Content.ReadAsJsonAsync<DashboardDto>();

        dashboard!.Tasks.Should().BeEmpty();
        dashboard.TotalCount.Should().Be(0);
        dashboard.NextTask.Should().BeNull();
    }

    [Fact]
    public async Task CreateType_WithLastInterventionDate_CreatesTheRecordOnTheExactDay_WithoutNote()
    {
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        var day = Today.AddMonths(-2).AddDays(-3);

        var created = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances",
            TypeRequest("Entretien annuel", 12, day));
        created.StatusCode.Should().Be(HttpStatusCode.Created);

        var history = await (await client.GetAsync($"/api/v1/devices/{deviceId}/interventions")).Content.ReadAsJsonAsync<InterventionsResponseDto>();
        var record = history!.Interventions.Should().ContainSingle().Subject;
        record.Date.Should().Be(day);
        record.Notes.Should().BeNull("the exact date is not an approximation");

        var types = await (await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances")).Content.ReadAsJsonAsync<MaintenanceWithStatusDto[]>();
        var type = types!.Single();
        type.LastInterventionDate.Should().Be(day);
        type.NextDueDate.Should().Be(day.AddMonths(12));
    }

    [Fact]
    public async Task CreateType_WithoutLastInterventionDate_CreatesNoRecord_AndIsToRenseigner()
    {
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();

        var created = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", TypeRequest("Entretien annuel", 12, null));
        created.StatusCode.Should().Be(HttpStatusCode.Created);

        var history = await (await client.GetAsync($"/api/v1/devices/{deviceId}/interventions")).Content.ReadAsJsonAsync<InterventionsResponseDto>();
        history!.Interventions.Should().BeEmpty("the application never guesses a date");

        var types = await (await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances")).Content.ReadAsJsonAsync<MaintenanceWithStatusDto[]>();
        var type = types!.Single();
        type.NextDueDate.Should().BeNull("« À renseigner »: no due date until the first record");
        type.Status.Should().Be("to_fill");
        type.LastInterventionDate.Should().BeNull();
    }

    [Fact]
    public async Task CreateType_WithLastInterventionDate_Today_IsAccepted()
    {
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();

        var created = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances",
            TypeRequest("Aujourd'hui", 12, Today));

        created.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task CreateType_WithLastInterventionDateInTheFuture_Returns400_AndStoresNothing()
    {
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();

        var response = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances",
            TypeRequest("Futur", 12, Today.AddDays(1)));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var types = await (await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances")).Content.ReadAsJsonAsync<MaintenanceWithStatusDto[]>();
        types.Should().BeEmpty();
    }

    [Fact]
    public async Task CreateType_WithLastInterventionDate_IsJudgedAgainstTheCallersToday()
    {
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        var callersDay = Today.AddDays(-1);

        var accepted = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances?today={Iso(callersDay)}",
            TypeRequest("Hier", 12, callersDay));
        var refused = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances?today={Iso(callersDay)}",
            TypeRequest("Aujourd'hui du serveur", 12, Today));

        accepted.StatusCode.Should().Be(HttpStatusCode.Created);
        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateType_WithLastInterventionDateBefore1900_Returns400()
    {
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();

        var response = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances",
            new { name = "Trop ancien", intervalMonths = 12, lastInterventionDate = "1899-12-31" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateType_WithLastInterventionDate_AndNoPeriod_Returns400()
    {
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();

        var response = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances",
            new { name = "Sans période", intervalMonths = (int?)null, lastInterventionDate = Iso(Today.AddMonths(-1)) });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var types = await (await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances")).Content.ReadAsJsonAsync<MaintenanceWithStatusDto[]>();
        types.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Unknown")]
    [InlineData("Older")]
    [InlineData("Month")]
    [InlineData("Date")]
    public async Task CreateType_WithTheRemovedLastInterventionProperty_IgnoresIt_AndCreatesNoRecord(string kind)
    {
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();

        // `lastIntervention {kind, date, year, month}` no longer exists: an old client sending it gets a plain type without record.
        var response = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances",
            new { name = "Ancien client", intervalMonths = 12, lastIntervention = new { kind, date = "2025-03-14", year = 2025, month = 3 } });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var history = await (await client.GetAsync($"/api/v1/devices/{deviceId}/interventions")).Content.ReadAsJsonAsync<InterventionsResponseDto>();
        history!.Interventions.Should().BeEmpty("the removed property has no effect");
        var types = await (await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances")).Content.ReadAsJsonAsync<MaintenanceWithStatusDto[]>();
        var type = types!.Single();
        type.LastInterventionDate.Should().BeNull();
        type.NextDueDate.Should().BeNull();
        type.Status.Should().Be("to_fill");
    }

    [Fact]
    public async Task ToRenseigner_IsExcludedFromDueDates_Dashboard_AndEveryCounter()
    {
        var (client, houseId, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", TypeRequest("À renseigner", 12, null));
        await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", TypeRequest("Datée", 12, DueInTenDays(12)));

        var dueDates = await (await client.GetAsync("/api/v1/due-dates")).Content.ReadAsJsonAsync<DueDatesResponseDto>();
        dueDates!.DueDates.Should().ContainSingle().Which.MaintenanceName.Should().Be("Datée");
        dueDates.PendingCount.Should().Be(1);
        dueDates.OverdueCount.Should().Be(0);

        var dashboard = await (await client.GetAsync("/api/v1/dashboard")).Content.ReadAsJsonAsync<DashboardDto>();
        dashboard!.Tasks.Should().ContainSingle().Which.MaintenanceName.Should().Be("Datée");
        dashboard.TotalCount.Should().Be(2, "every visible maintenance, « À renseigner » included");
        dashboard.PendingCount.Should().Be(1);
        dashboard.NextTask.Should().BeNull("neither the dated type (to handle) nor « À renseigner » is an up-to-date next task");

        var device = await (await client.GetAsync($"/api/v1/devices/{deviceId}")).Content.ReadAsJsonAsync<DeviceDetailDto>();
        device!.Maintenances.Should().HaveCount(2, "the type is listed, with no due date and the status none");
        device.Maintenances.Single(t => t.Name == "À renseigner").Status.Should().Be("to_fill");
        device.Maintenances.Single(t => t.Name == "À renseigner").NextDueDate.Should().BeNull();
        device.PendingCount.Should().Be(1);
        device.UpToDateCount.Should().Be(0);
        device.OverdueCount.Should().Be(0);
        device.Status.Should().Be("pending");
        device.Score.Should().Be(0, "only the dated type counts, and it is not up to date");

        var house = await (await client.GetAsync($"/api/v1/houses/{houseId}")).Content.ReadAsJsonAsync<HouseDetailDto>();
        house!.MaintenancesCount.Should().Be(2, "« À renseigner » is counted in the total");
        house.PendingCount.Should().Be(1);
        house.UpToDateCount.Should().Be(0);
        house.Devices.Single().NextMaintenanceName.Should().Be("Datée");
    }

    [Fact]
    public async Task ToRenseigner_Alone_LeavesDeviceAndHouseWithStatusNoneAndFullScore()
    {
        var (client, houseId, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", TypeRequest("À renseigner", 12, null));

        var device = await (await client.GetAsync($"/api/v1/devices/{deviceId}")).Content.ReadAsJsonAsync<DeviceDetailDto>();
        device!.Status.Should().Be("to_fill");
        device.PendingCount.Should().Be(0);
        device.OverdueCount.Should().Be(0);
        device.UpToDateCount.Should().Be(0);
        device.Score.Should().Be(100);

        var house = await (await client.GetAsync($"/api/v1/houses/{houseId}")).Content.ReadAsJsonAsync<HouseDetailDto>();
        house!.Status.Should().Be("to_fill");
        house.MaintenancesCount.Should().Be(1, "« À renseigner » is counted in the total");
        house.Score.Should().Be(100);
        house.Devices.Single().Status.Should().Be("to_fill");
        house.Devices.Single().NextDueDate.Should().BeNull();
        house.Devices.Single().NextMaintenanceName.Should().BeNull();

        var dashboard = await (await client.GetAsync("/api/v1/dashboard")).Content.ReadAsJsonAsync<DashboardDto>();
        dashboard!.Tasks.Should().BeEmpty();
        dashboard.TotalCount.Should().Be(1, "« À renseigner » is counted in the total");
        dashboard.NextTask.Should().BeNull();
        (await (await client.GetAsync("/api/v1/due-dates")).Content.ReadAsJsonAsync<DueDatesResponseDto>())!.DueDates.Should().BeEmpty();
    }

    [Fact]
    public async Task ToRenseigner_BecomesDatedAsSoonAsAFirstRecordIsLogged()
    {
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        var type = await (await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", TypeRequest("Filtres", 6, null)))
            .Content.ReadAsJsonAsync<MaintenanceDto>();
        var done = Today.AddMonths(-1);

        (await client.PostAsJsonAsync($"/api/v1/maintenances/{type!.Id}/interventions",
            new CreateInterventionRequestDto(date: done, cost: null, provider: null, notes: null))).StatusCode.Should().Be(HttpStatusCode.Created);

        var read = (await (await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances")).Content.ReadAsJsonAsync<MaintenanceWithStatusDto[]>())!.Single();
        read.NextDueDate.Should().Be(done.AddMonths(6));
        read.Status.Should().Be("up_to_date");
    }

    // Monthly grid on `day` (1..28): the first occurrence on or after `today`, today included.
    private static DateOnly FirstMonthlyOnOrAfter(DateOnly today, int day)
    {
        var candidate = new DateOnly(today.Year, today.Month, day);
        return candidate >= today ? candidate : candidate.AddMonths(1);
    }

    [Theory]
    [InlineData(-1)] // the grid date of this month has just passed (or is last month's, on the 1st): not overdue
    [InlineData(0)]  // today is a grid date: it is the due date
    [InlineData(1)]  // the grid date is tomorrow
    public async Task FixedDate_WithoutRecord_IsDueOnTheFirstGridDateFromTheCallersToday(int dayOffset)
    {
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        // The caller's day is the day before the server's UTC day (a caller west of Greenwich).
        var today = Today.AddDays(-1);
        var anchorDay = (today.Day - 1 + dayOffset + 28) % 28 + 1; // 1..28, never clamped by a short month
        var expected = FirstMonthlyOnOrAfter(today, anchorDay);

        var created = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances?today={Iso(today)}",
            new { name = "Relevé", intervalMonths = 1, scheduleMode = "FixedDate", anchorDay });
        created.StatusCode.Should().Be(HttpStatusCode.Created);

        var types = await (await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances?today={Iso(today)}")).Content.ReadAsJsonAsync<MaintenanceWithStatusDto[]>();
        var type = types!.Single();
        type.NextDueDate.Should().Be(expected);
        type.Status.Should().NotBe("overdue", "a past date typed at creation does not make a type without record overdue");
        type.LastInterventionDate.Should().BeNull();
        var history = await (await client.GetAsync($"/api/v1/devices/{deviceId}/interventions")).Content.ReadAsJsonAsync<InterventionsResponseDto>();
        history!.Interventions.Should().BeEmpty();
    }

    [Fact]
    public async Task DeleteLastRecord_RecalculatesFromPrevious_ThenBecomesToRenseigner()
    {
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        var type = await (await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances",
            TypeRequest("Ramonage", 12, null))).Content.ReadAsJsonAsync<MaintenanceDto>();
        var older = await (await client.PostAsJsonAsync($"/api/v1/maintenances/{type!.Id}/interventions",
            new CreateInterventionRequestDto(date: new DateOnly(2025, 1, 10), cost: null, provider: null, notes: null)))
            .Content.ReadAsJsonAsync<InterventionDto>();
        var latest = await (await client.PostAsJsonAsync($"/api/v1/maintenances/{type.Id}/interventions",
            new CreateInterventionRequestDto(date: new DateOnly(2025, 6, 10), cost: null, provider: null, notes: null)))
            .Content.ReadAsJsonAsync<InterventionDto>();

        async Task<MaintenanceWithStatusDto> Read() =>
            (await (await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances")).Content.ReadAsJsonAsync<MaintenanceWithStatusDto[]>())!.Single();

        (await Read()).NextDueDate.Should().Be(new DateOnly(2026, 6, 10));

        (await client.DeleteAsync($"/api/v1/interventions/{latest!.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Read()).NextDueDate.Should().Be(new DateOnly(2026, 1, 10), "recomputed from the previous record");

        (await client.DeleteAsync($"/api/v1/interventions/{older!.Id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        var afterAll = await Read();
        afterAll.NextDueDate.Should().BeNull("no record left: « À renseigner » again, no guessed date");
        afterAll.Status.Should().Be("to_fill");
    }

    [Fact]
    public async Task Export_Json_HasNoBaselineField_AndCarriesTheToRenseignerType()
    {
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", TypeRequest("Filtres à renseigner", 12, null));

        var response = await client.GetAsync("/api/v1/users/me/export");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var raw = await response.Content.ReadAsStringAsync();
        raw.Should().NotContainEquivalentOf("baseline", "the baseline due date no longer exists");
        using var doc = System.Text.Json.JsonDocument.Parse(raw);
        var type = doc.RootElement.GetProperty("houses").EnumerateArray()
            .SelectMany(h => h.GetProperty("devices").EnumerateArray())
            .SelectMany(d => d.GetProperty("maintenances").EnumerateArray())
            .Single(t => t.GetProperty("name").GetString() == "Filtres à renseigner");
        type.GetProperty("status").GetString().Should().Be("to_fill");
    }

    // One export per hour and per user: the CSV has its own user.
    [Fact]
    public async Task Export_Csv_HasNoBaselineColumn()
    {
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", TypeRequest("Filtres à renseigner", 12, null));

        var csv = await client.GetAsync("/api/v1/users/me/export?format=csv");

        csv.StatusCode.Should().Be(HttpStatusCode.OK);
        using var archive = new System.IO.Compression.ZipArchive(await csv.Content.ReadAsStreamAsync());
        using var reader = new StreamReader(archive.GetEntry("maintenances.csv")!.Open());
        (await reader.ReadToEndAsync()).Should().NotContainEquivalentOf("baseline");
    }

    [Fact]
    public async Task UpdateRecord_ChangesTheDueDate()
    {
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        var type = await (await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances",
            TypeRequest("Filtre", 6, new DateOnly(2025, 1, 1)))).Content.ReadAsJsonAsync<MaintenanceDto>();
        var history = await (await client.GetAsync($"/api/v1/devices/{deviceId}/interventions")).Content.ReadAsJsonAsync<InterventionsResponseDto>();
        var record = history!.Interventions.Single();

        var update = await client.PutAsJsonAsync($"/api/v1/interventions/{record.Id}",
            new UpdateInterventionRequestDto(new DateOnly(2025, 4, 15), 80m, "Pro", "Précisé"));
        update.StatusCode.Should().Be(HttpStatusCode.OK);

        var types = await (await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances")).Content.ReadAsJsonAsync<MaintenanceWithStatusDto[]>();
        types!.Single(t => t.Id == type!.Id).NextDueDate.Should().Be(new DateOnly(2025, 10, 15));
    }

    [Fact]
    public async Task IntervalMonths_24And18_AndUpdateRecalculates()
    {
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        var twoYears = await (await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances",
            TypeRequest("Détartrage", 24, new DateOnly(2025, 2, 1)))).Content.ReadAsJsonAsync<MaintenanceDto>();
        var eighteenMonths = await (await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances",
            TypeRequest("Tous les 18 mois", 18, new DateOnly(2025, 2, 1)))).Content.ReadAsJsonAsync<MaintenanceDto>();
        eighteenMonths!.IntervalMonths.Should().Be(18);

        var types = await (await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances")).Content.ReadAsJsonAsync<MaintenanceWithStatusDto[]>();
        types!.Single(t => t.Id == twoYears!.Id).NextDueDate.Should().Be(new DateOnly(2027, 2, 1));
        types.Single(t => t.Id == eighteenMonths.Id).NextDueDate.Should().Be(new DateOnly(2026, 8, 1));

        // M4: changing the interval recalculates from the last record.
        var update = await client.PutAsJsonAsync($"/api/v1/maintenances/{eighteenMonths.Id}",
            new UpdateMaintenanceRequestDto(null, IntervalMonths: 3));
        var updated = await update.Content.ReadAsJsonAsync<MaintenanceDto>();
        updated!.IntervalMonths.Should().Be(3);
        types = await (await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances")).Content.ReadAsJsonAsync<MaintenanceWithStatusDto[]>();
        types!.Single(t => t.Id == eighteenMonths.Id).NextDueDate.Should().Be(new DateOnly(2025, 5, 1));
    }

    [Fact]
    public async Task CreateDevice_WithCatalogueMaintenance_CreatesBothAtOnce()
    {
        var (client, houseId, _) = await CreateAuthenticatedClientWithDeviceAsync();

        var response = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices",
            new CreateDeviceRequestDto(
                maintenance: new DeviceMaintenanceRequestDto(intervalMonths: 12,
                    scheduleMode: null, anchorDay: null, anchorMonth: null, anchorYear: null,
                    lastInterventionDate: new DateOnly(2026, 3, 1), notes: null, name: "Entretien annuel"),
                name: "Chaudière gaz", type: "Chaudière Gaz", brand: null, model: null, installDate: null));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var device = await response.Content.ReadAsJsonAsync<DeviceDto>();

        var detail = await (await client.GetAsync($"/api/v1/devices/{device!.Id}")).Content.ReadAsJsonAsync<DeviceDetailDto>();
        var type = detail!.Maintenances.Should().ContainSingle().Subject;
        type.Name.Should().Be("Entretien annuel");
        type.NextDueDate.Should().Be(new DateOnly(2027, 3, 1));
        detail.MaintenanceCount.Should().Be(1);
        detail.Status.Should().Be("up_to_date");
        detail.UpToDateCount.Should().Be(1);
        detail.MaintenancesCount.Should().Be(1);
    }

    [Fact]
    public async Task Summaries_ExposeStatusAndCounts_ForHousesAndDevices()
    {
        var (client, houseId, emptyDeviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        var device = await (await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices",
            new CreateDeviceRequestDto(maintenance: null, name: "VMC", type: "VMC", brand: null, model: null, installDate: null)))
            .Content.ReadAsJsonAsync<DeviceDto>();
        var overdue = await (await client.PostAsJsonAsync($"/api/v1/devices/{device!.Id}/maintenances",
            TypeRequest("Bouches", 1, new DateOnly(2025, 1, 1)))).Content.ReadAsJsonAsync<MaintenanceDto>();
        await client.PostAsJsonAsync($"/api/v1/devices/{device.Id}/maintenances", TypeRequest("Filtre", 12, DueInTenDays(12)));
        // « À renseigner »: no status, so outside the house totals (3, not 4) — but a defined type, so counted by the device.
        await client.PostAsJsonAsync($"/api/v1/devices/{device.Id}/maintenances", TypeRequest("Capteur", 12, null));
        var today = Today;
        await client.PostAsJsonAsync($"/api/v1/devices/{device.Id}/maintenances",
            TypeRequest("Moteur", 12, today));

        var house = await (await client.GetAsync($"/api/v1/houses/{houseId}")).Content.ReadAsJsonAsync<HouseDetailDto>();
        house!.Status.Should().Be("overdue");
        house.OverdueCount.Should().Be(1);
        house.PendingCount.Should().Be(1);
        house.UpToDateCount.Should().Be(1);
        house.MaintenancesCount.Should().Be(4);

        var vmc = house.Devices.Single(d => d.Id == device.Id);
        vmc.Status.Should().Be("overdue");
        vmc.OverdueCount.Should().Be(1, "was never sent before the redesign");
        vmc.PendingCount.Should().Be(1, "pending no longer includes overdue");
        vmc.UpToDateCount.Should().Be(1);
        vmc.MaintenancesCount.Should().Be(4, "the device counts every defined type, « À renseigner » included (openapi)");
        // P09 C4 row: the most urgent maintenance (earliest due date) and its name.
        vmc.NextMaintenanceName.Should().Be("Bouches");
        vmc.NextDueDate.Should().Be(new DateOnly(2025, 2, 1));
        var empty = house.Devices.Single(d => d.Id == emptyDeviceId);
        empty.Status.Should().Be("none");
        empty.NextDueDate.Should().BeNull();
        empty.NextMaintenanceName.Should().BeNull();

        var devices = await (await client.GetAsync($"/api/v1/houses/{houseId}/devices")).Content.ReadAsJsonAsync<DeviceSummaryDto[]>();
        devices!.Single(d => d.Id == device.Id).NextMaintenanceName.Should().Be("Bouches");

        var list = await (await client.GetAsync("/api/v1/houses")).Content.ReadAsJsonAsync<HousesListResponseDto>();
        var summary = list!.Houses.Single(h => h.Id == houseId);
        summary.Status.Should().Be("overdue");
        summary.UpToDateCount.Should().Be(1);
        summary.MaintenancesCount.Should().Be(4);
        overdue.Should().NotBeNull();
    }

    #endregion
}

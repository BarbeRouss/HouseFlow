using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using HouseFlow.Application.DTOs;
using Microsoft.EntityFrameworkCore;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Devices;

/// <summary>
/// Archiving a device (#598): the device keeps its history but leaves the lists, the statuses, the counters, the score and
/// the dashboard, refuses every write (409 <c>device_archived</c>) and comes back, with its due dates, when unarchived.
/// Rights by role are in the authorization matrix (<c>RestAuthorizationMatrix</c>).
/// </summary>
[Collection("Integration")]
public class ArchiveDeviceTests
{
    private readonly IntegrationTestFixture _fixture;

    public ArchiveDeviceTests(IntegrationTestFixture fixture) => _fixture = fixture;

    private async Task<HttpClient> RegisterAsync(string? email = null)
    {
        var client = _fixture.CreateApiClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequestDto(
            email: email ?? $"archive-{Guid.NewGuid():N}@example.com", firstName: "Archive", lastName: "Test",
            password: "Password123!", consentAccepted: true));
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadAsJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);
        return client;
    }

    private static async Task<Guid> AddDeviceAsync(HttpClient client, Guid houseId, string name, string type = "Chaudière Gaz")
    {
        var response = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", new { name, type });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadAsJsonAsync<DeviceDto>())!.Id;
    }

    /// <summary>A maintenance type of <paramref name="intervalMonths"/> months last done on <paramref name="last"/>.</summary>
    private static async Task<Guid> AddMaintenanceAsync(HttpClient client, Guid deviceId, int intervalMonths, DateOnly last, string name = "Entretien")
    {
        var response = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances",
            new { name, intervalMonths, lastInterventionDate = last });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadAsJsonAsync<MaintenanceDto>())!.Id;
    }

    private static async Task<DeviceDto> ArchiveAsync(HttpClient client, Guid deviceId)
    {
        var response = await client.PostAsync($"/api/v1/devices/{deviceId}/archive", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadAsJsonAsync<DeviceDto>())!;
    }

    private static async Task<DeviceDto> UnarchiveAsync(HttpClient client, Guid deviceId)
    {
        var response = await client.PostAsync($"/api/v1/devices/{deviceId}/unarchive", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadAsJsonAsync<DeviceDto>())!;
    }

    private static Task<HouseDetailDto> GetHouseAsync(HttpClient client, Guid houseId, bool includeArchived = false) =>
        client.GetFromJsonAsync<HouseDetailDto>($"/api/v1/houses/{houseId}{(includeArchived ? "?includeArchived=true" : "")}", JsonOptions)!;

    private static Task<HousesListResponseDto> GetHousesAsync(HttpClient client) =>
        client.GetFromJsonAsync<HousesListResponseDto>("/api/v1/houses", JsonOptions)!;

    private static Task<DeviceDetailDto> GetDeviceAsync(HttpClient client, Guid deviceId) =>
        client.GetFromJsonAsync<DeviceDetailDto>($"/api/v1/devices/{deviceId}", JsonOptions)!;

    private static Task<DashboardDto> GetDashboardAsync(HttpClient client) =>
        client.GetFromJsonAsync<DashboardDto>("/api/v1/dashboard", JsonOptions)!;

    /// <summary>A house with one device late on its annual service and one device up to date.</summary>
    private async Task<(HttpClient Client, Guid HouseId, Guid LateDevice, Guid LateMaintenance, Guid FineDevice)> LateAndFineAsync()
    {
        var client = await RegisterAsync();
        var houseId = await client.CreateHouseAsync("Maison d'archive");
        var late = await AddDeviceAsync(client, houseId, "Vieille chaudière");
        var lateMaintenance = await AddMaintenanceAsync(client, late, 12, Today.AddMonths(-14));
        var fine = await AddDeviceAsync(client, houseId, "VMC", "VMC");
        await AddMaintenanceAsync(client, fine, 12, Today.AddDays(-5));
        return (client, houseId, late, lateMaintenance, fine);
    }

    [Fact]
    public async Task Archive_TakesTheDeviceOutOfStatusesCountersListsAndDashboard()
    {
        var (client, houseId, late, _, fine) = await LateAndFineAsync();
        var before = await GetHouseAsync(client, houseId);
        before.Status.Should().Be("overdue");
        before.OverdueCount.Should().Be(1);
        before.DevicesCount.Should().Be(2);
        (await GetDashboardAsync(client)).Tasks.Should().ContainSingle(t => t.Status == "overdue");

        var archived = await ArchiveAsync(client, late);

        archived.ArchivedAt.Should().NotBeNull().And.BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        var house = await GetHouseAsync(client, houseId);
        house.Devices.Select(d => d.Id).Should().Equal(fine);
        house.DevicesCount.Should().Be(1);
        house.DeviceTypes.Should().Equal("VMC");
        house.Status.Should().Be("up_to_date");
        house.OverdueCount.Should().Be(0);
        house.PendingCount.Should().Be(0);
        house.MaintenancesCount.Should().Be(1);
        house.UpToDateCount.Should().Be(1);
        house.ArchivedDevices.Should().BeNull("only asked for with includeArchived");

        var summary = (await GetHousesAsync(client)).Houses.Single(h => h.Id == houseId);
        summary.DevicesCount.Should().Be(1);
        summary.DeviceTypes.Should().Equal("VMC");
        summary.Status.Should().Be("up_to_date");
        summary.OverdueCount.Should().Be(0);
        summary.MaintenancesCount.Should().Be(1);

        var dashboard = await GetDashboardAsync(client);
        dashboard.Tasks.Should().BeEmpty();
        dashboard.OverdueCount.Should().Be(0);
        dashboard.ToHandleCount.Should().Be(0);
        dashboard.TotalCount.Should().Be(1);
        dashboard.ToFill.Should().BeEmpty();
        dashboard.Status.Should().Be("up_to_date");
    }

    [Fact]
    public async Task Archive_DeviceNeverRecordedToFill_LeavesTheToFillSectionToo()
    {
        var client = await RegisterAsync();
        var houseId = await client.CreateHouseAsync();
        var device = await AddDeviceAsync(client, houseId, "Poêle");
        (await client.PostAsJsonAsync($"/api/v1/devices/{device}/maintenances", new { name = "Ramonage", intervalMonths = 12 }))
            .EnsureSuccessStatusCode();
        (await GetDashboardAsync(client)).ToFill.Should().ContainSingle();

        await ArchiveAsync(client, device);

        var dashboard = await GetDashboardAsync(client);
        dashboard.ToFill.Should().BeEmpty();
        dashboard.ToFillCount.Should().Be(0);
        (await GetHouseAsync(client, houseId)).ToFillCount.Should().Be(0);
    }

    [Fact]
    public async Task IncludeArchived_ListsTheArchivedDevicesApart_MostRecentFirst_WithoutStatus()
    {
        var (client, houseId, late, _, fine) = await LateAndFineAsync();
        var third = await AddDeviceAsync(client, houseId, "Alarme", "Alarme");
        await ArchiveAsync(client, late);
        await Task.Delay(20); // distinct archive dates
        await ArchiveAsync(client, third);

        var house = await GetHouseAsync(client, houseId, includeArchived: true);

        house.Devices.Select(d => d.Id).Should().Equal(fine);
        house.DevicesCount.Should().Be(1, "the counters never include the archived devices");
        house.Status.Should().Be("up_to_date");
        house.ArchivedDevices!.Select(d => d.Id).Should().Equal(third, late);
        var archivedLate = house.ArchivedDevices!.Single(d => d.Id == late);
        archivedLate.ArchivedAt.Should().NotBeNull();
        archivedLate.Status.Should().Be("none");
        archivedLate.OverdueCount.Should().Be(0);
        archivedLate.PendingCount.Should().Be(0);
        archivedLate.UpToDateCount.Should().Be(0);
        archivedLate.MaintenancesCount.Should().Be(1, "the maintenances are kept");
        archivedLate.NextDueDate.Should().BeNull();
        archivedLate.NextMaintenanceName.Should().BeNull();
    }

    [Fact]
    public async Task ArchivedDevice_StaysReadable_WithoutDueDateNorStatus_AndKeepsItsHistory()
    {
        var (client, _, late, lateMaintenance, _) = await LateAndFineAsync();
        var done = Today.AddMonths(-14);
        (await client.PostAsJsonAsync($"/api/v1/maintenances/{lateMaintenance}/interventions",
            new { date = done.AddDays(1), cost = 120m, provider = "Plombier", notes = "RAS" })).EnsureSuccessStatusCode();
        await ArchiveAsync(client, late);

        var device = await GetDeviceAsync(client, late);

        device.ArchivedAt.Should().NotBeNull();
        device.Status.Should().Be("none");
        device.OverdueCount.Should().Be(0);
        device.PendingCount.Should().Be(0);
        device.UpToDateCount.Should().Be(0);
        device.MaintenancesCount.Should().Be(1);
        var maintenance = device.Maintenances.Should().ContainSingle().Subject;
        maintenance.Status.Should().Be("none");
        maintenance.NextDueDate.Should().BeNull();
        maintenance.DaysUntilDue.Should().BeNull();
        maintenance.LastInterventionDate.Should().Be(done.AddDays(1), "« Dernière intervention » stays shown");

        var history = await client.GetFromJsonAsync<InterventionsResponseDto>($"/api/v1/devices/{late}/interventions", JsonOptions);
        history!.Interventions.Should().HaveCount(2).And.Contain(i => i.Cost == 120m && i.Notes == "RAS");
        history.TotalSpent.Should().Be(120m);
    }

    [Fact]
    public async Task Unarchive_BringsTheDeviceBack_WithItsOverdueDueDate()
    {
        var (client, houseId, late, _, _) = await LateAndFineAsync();
        await ArchiveAsync(client, late);

        var restored = await UnarchiveAsync(client, late);

        restored.ArchivedAt.Should().BeNull();
        var house = await GetHouseAsync(client, houseId, includeArchived: true);
        house.Status.Should().Be("overdue");
        house.OverdueCount.Should().Be(1);
        house.DevicesCount.Should().Be(2);
        house.ArchivedDevices.Should().BeEmpty();
        var device = await GetDeviceAsync(client, late);
        device.ArchivedAt.Should().BeNull();
        device.Status.Should().Be("overdue");
        device.Maintenances.Single().Status.Should().Be("overdue");
        device.Maintenances.Single().NextDueDate.Should().NotBeNull();
        (await GetDashboardAsync(client)).Tasks.Should().ContainSingle(t => t.Status == "overdue");
    }

    [Fact]
    public async Task ArchiveAndUnarchive_AreIdempotent_AnArchivedDeviceKeepsItsOriginalDate()
    {
        var (client, _, late, _, _) = await LateAndFineAsync();

        var first = await ArchiveAsync(client, late);
        await Task.Delay(20);
        var second = await ArchiveAsync(client, late);
        second.ArchivedAt.Should().Be(first.ArchivedAt);

        (await UnarchiveAsync(client, late)).ArchivedAt.Should().BeNull();
        (await UnarchiveAsync(client, late)).ArchivedAt.Should().BeNull();
    }

    [Fact]
    public async Task LastActiveDeviceArchived_HouseHasNoDeviceStatus_ButKeepsTheArchivedSection()
    {
        var client = await RegisterAsync();
        var houseId = await client.CreateHouseAsync();
        var device = await AddDeviceAsync(client, houseId, "Seule chaudière");
        await AddMaintenanceAsync(client, device, 12, Today.AddMonths(-14));
        await ArchiveAsync(client, device);

        var house = await GetHouseAsync(client, houseId, includeArchived: true);

        house.DevicesCount.Should().Be(0);
        house.Devices.Should().BeEmpty();
        house.Status.Should().Be("none");
        house.MaintenancesCount.Should().Be(0);
        house.ArchivedDevices.Should().ContainSingle().Which.Id.Should().Be(device);
        var summary = (await GetHousesAsync(client)).Houses.Single(h => h.Id == houseId);
        summary.Status.Should().Be("none");
        summary.DevicesCount.Should().Be(0);
    }

    [Fact]
    public async Task WritesOnAnArchivedDevice_AreRefused_409_DeviceArchived()
    {
        var (client, _, late, lateMaintenance, _) = await LateAndFineAsync();
        var interventionResponse = await client.PostAsJsonAsync($"/api/v1/maintenances/{lateMaintenance}/interventions",
            new { date = Today.AddDays(-1) });
        var interventionId = (await interventionResponse.Content.ReadAsJsonAsync<InterventionCreatedDto>())!.Id;
        await ArchiveAsync(client, late);

        var refused = new Dictionary<string, HttpResponseMessage>
        {
            ["updateDevice"] = await client.PutAsJsonAsync($"/api/v1/devices/{late}", new { name = "Renommée" }),
            ["createMaintenance"] = await client.PostAsJsonAsync($"/api/v1/devices/{late}/maintenances", new { name = "Autre", intervalMonths = 6 }),
            ["updateMaintenance"] = await client.PutAsJsonAsync($"/api/v1/maintenances/{lateMaintenance}", new { name = "Renommé" }),
            ["deleteMaintenance"] = await client.DeleteAsync($"/api/v1/maintenances/{lateMaintenance}"),
            ["createIntervention"] = await client.PostAsJsonAsync($"/api/v1/maintenances/{lateMaintenance}/interventions", new { date = Today }),
            ["updateIntervention"] = await client.PutAsJsonAsync($"/api/v1/interventions/{interventionId}", new { notes = "Corrigé" }),
            ["deleteIntervention"] = await client.DeleteAsync($"/api/v1/interventions/{interventionId}"),
        };

        foreach (var (operation, response) in refused)
        {
            response.StatusCode.Should().Be(HttpStatusCode.Conflict, operation);
            (await response.ReadErrorCodeAsync()).Should().Be("device_archived", operation);
        }

        // Nothing moved.
        var device = await GetDeviceAsync(client, late);
        device.Name.Should().Be("Vieille chaudière");
        device.Maintenances.Should().ContainSingle().Which.Name.Should().Be("Entretien");
        (await client.GetFromJsonAsync<InterventionsResponseDto>($"/api/v1/devices/{late}/interventions", JsonOptions))!
            .Interventions.Should().HaveCount(2).And.Contain(i => i.Id == interventionId);

        // Back to normal once unarchived.
        await UnarchiveAsync(client, late);
        (await client.PutAsJsonAsync($"/api/v1/devices/{late}", new { name = "Renommée" })).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ArchivedDevice_CanStillBeDeleted_WithItsHistory()
    {
        var (client, houseId, late, lateMaintenance, _) = await LateAndFineAsync();
        await ArchiveAsync(client, late);

        (await client.DeleteAsync($"/api/v1/devices/{late}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await client.GetAsync($"/api/v1/devices/{late}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await GetHouseAsync(client, houseId, includeArchived: true)).ArchivedDevices.Should().BeEmpty();
        await using var db = await _fixture.CreateDbContextAsync();
        (await db.Maintenances.AnyAsync(m => m.Id == lateMaintenance)).Should().BeFalse("the cascade removes the maintenances");
    }

    [Fact]
    public async Task DeletingAHouse_AlsoDeletesItsArchivedDevices()
    {
        var (client, houseId, late, _, _) = await LateAndFineAsync();
        await ArchiveAsync(client, late);

        (await client.DeleteAsync($"/api/v1/houses/{houseId}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        await using var db = await _fixture.CreateDbContextAsync();
        (await db.Devices.AnyAsync(d => d.HouseId == houseId)).Should().BeFalse();
    }

    [Fact]
    public async Task UnknownDevice_IsNotFound_AndAReaderIsForbidden()
    {
        var owner = await RegisterAsync();
        var houseId = await owner.CreateHouseAsync();
        var device = await AddDeviceAsync(owner, houseId, "Chaudière");

        (await owner.PostAsync($"/api/v1/devices/{Guid.NewGuid()}/archive", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await owner.PostAsync($"/api/v1/devices/{Guid.NewGuid()}/unarchive", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var readerEmail = NewInviteeEmail();
        var invitation = await (await owner.PostAsJsonAsync($"/api/v1/houses/{houseId}/invitations",
            new { email = readerEmail, role = "CollaboratorRO" })).Content.ReadAsJsonAsync<InvitationDto>();
        var reader = await RegisterAsync(readerEmail);
        (await reader.PostAsync($"/api/v1/invitations/{invitation!.Token}/accept", null)).EnsureSuccessStatusCode();

        (await reader.PostAsync($"/api/v1/devices/{device}/archive", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await ArchiveAsync(owner, device);
        (await reader.PostAsync($"/api/v1/devices/{device}/unarchive", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // A reader sees the archived device (no write button is shown for it), and the archived list.
        var seen = await GetDeviceAsync(reader, device);
        seen.ArchivedAt.Should().NotBeNull();
        seen.Capabilities.CanEditDevices.Should().BeFalse();
        (await GetHouseAsync(reader, houseId, includeArchived: true)).ArchivedDevices.Should().ContainSingle();
    }

    [Fact]
    public async Task InvitationPreview_ChipsLeaveOutArchivedDevices()
    {
        var owner = await RegisterAsync();
        var houseId = await owner.CreateHouseAsync();
        await AddDeviceAsync(owner, houseId, "Chaudière", "Chaudière Gaz");
        var old = await AddDeviceAsync(owner, houseId, "Vieux poêle", "Poêle à bois");
        await ArchiveAsync(owner, old);
        var invitation = await (await owner.PostAsJsonAsync($"/api/v1/houses/{houseId}/invitations",
            new { email = NewInviteeEmail(), role = "Tenant" })).Content.ReadAsJsonAsync<InvitationDto>();

        var info = await _fixture.CreateApiClient().GetFromJsonAsync<InvitationInfoDto>($"/api/v1/invitations/{invitation!.Token}", JsonOptions);

        info!.HouseDeviceTypes.Should().Equal("Chaudière Gaz");
    }

    [Fact]
    public async Task Export_Json_ContainsTheArchivedDeviceWithItsDate_AndItsMaintenancesWithoutStatus()
    {
        var (client, _, late, _, fine) = await LateAndFineAsync();
        await ArchiveAsync(client, late);

        var response = await client.GetAsync("/api/v1/users/me/export");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        var devices = json.RootElement.GetProperty("houses")[0].GetProperty("devices").EnumerateArray().ToList();
        devices.Should().HaveCount(2);
        var archived = devices.Single(d => d.GetProperty("id").GetGuid() == late);
        archived.GetProperty("archivedAt").ValueKind.Should().Be(JsonValueKind.String);
        archived.GetProperty("maintenances")[0].GetProperty("status").GetString().Should().Be("none");
        archived.GetProperty("maintenances")[0].GetProperty("interventions").GetArrayLength().Should().Be(1);
        var active = devices.Single(d => d.GetProperty("id").GetGuid() == fine);
        active.GetProperty("archivedAt").ValueKind.Should().Be(JsonValueKind.Null);
    }
}

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using HouseFlow.Application.DTOs;
using HouseFlow.Core.Entities;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Maintenance;

/// <summary>
/// #416 — the memo of a maintenance type (<c>notes</c>): « penser à acheter un nouveau filtre » for the next occurrence.
/// Create / update semantics (absent = unchanged, blank = cleared, trimmed, 2000 max) and every read that feeds a
/// maintenance row: the device detail, the maintenance-type list, the upcoming tasks, the dashboard and the data export.
/// Write rights (403 for tenant / reader) are checked in <c>RbacPermissionTests</c>.
/// </summary>
[Collection("Integration")]
public class MaintenanceNotesTests
{
    private readonly IntegrationTestFixture _fixture;

    public MaintenanceNotesTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    private async Task<(HttpClient client, Guid deviceId)> CreateClientWithDeviceAsync()
    {
        var client = _fixture.CreateApiClient();
        var register = await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterRequestDto(firstName: "Memo", lastName: "Tester", email: $"memo-{Guid.NewGuid():N}@example.com",
                password: "Password123!", consentAccepted: true));
        register.EnsureSuccessStatusCode();
        var auth = await register.Content.ReadAsJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var houseId = await client.CreateHouseAsync();
        var deviceResponse = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices",
            new CreateDeviceRequestDto(maintenance: null, name: "Poêle", type: "Poêle à Bois", brand: null, model: null, installDate: null));
        deviceResponse.EnsureSuccessStatusCode();
        var device = await deviceResponse.Content.ReadAsJsonAsync<DeviceDto>();
        return (client, device!.Id);
    }

    private static async Task<MaintenanceDto> CreateTypeAsync(HttpClient client, Guid deviceId, string? notes)
    {
        var response = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances",
            new CreateMaintenanceRequestDto("Ramonage", Periodicity.Annual, null, Notes: notes));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadAsJsonAsync<MaintenanceDto>())!;
    }

    private static async Task<HttpResponseMessage> UpdateNotesAsync(HttpClient client, Guid maintenanceId, string? notes) =>
        await client.PutAsJsonAsync($"/api/v1/maintenances/{maintenanceId}",
            new UpdateMaintenanceRequestDto(Name: null, Periodicity: null, CustomDays: null, Notes: notes));

    private static async Task<MaintenanceWithStatusDto> ListedAsync(HttpClient client, Guid deviceId, Guid maintenanceId)
    {
        var list = await (await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances"))
            .Content.ReadAsJsonAsync<List<MaintenanceWithStatusDto>>();
        return list!.Single(t => t.Id == maintenanceId);
    }

    // ---------------------------------------------------------------- create

    [Fact]
    public async Task Create_WithoutMemo_HasNone()
    {
        var (client, deviceId) = await CreateClientWithDeviceAsync();

        var type = await CreateTypeAsync(client, deviceId, notes: null);

        type.Notes.Should().BeNull();
        (await ListedAsync(client, deviceId, type.Id)).Notes.Should().BeNull();
    }

    [Fact]
    public async Task Create_WithMemo_StoresItTrimmed_AndReturnsItEverywhere()
    {
        var (client, deviceId) = await CreateClientWithDeviceAsync();

        var type = await CreateTypeAsync(client, deviceId, "  Acheter un nouveau filtre\nDemander le ramonage  ");

        type.Notes.Should().Be("Acheter un nouveau filtre\nDemander le ramonage", "the memo is stored trimmed, line breaks kept");
        (await ListedAsync(client, deviceId, type.Id)).Notes.Should().Be(type.Notes);
        var detail = await (await client.GetAsync($"/api/v1/devices/{deviceId}")).Content.ReadAsJsonAsync<DeviceDetailDto>();
        detail!.Maintenances.Single(t => t.Id == type.Id).Notes.Should().Be(type.Notes);
    }

    [Fact]
    public async Task Create_WithBlankMemo_HasNone()
    {
        var (client, deviceId) = await CreateClientWithDeviceAsync();

        var type = await CreateTypeAsync(client, deviceId, "   \n ");

        type.Notes.Should().BeNull();
    }

    [Fact]
    public async Task Create_WithMemoOf2000Characters_Succeeds_And2001Is400()
    {
        var (client, deviceId) = await CreateClientWithDeviceAsync();

        var ok = await CreateTypeAsync(client, deviceId, new string('a', 2000));
        ok.Notes.Should().HaveLength(2000);

        var tooLong = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances",
            new CreateMaintenanceRequestDto("Trop long", Periodicity.Annual, null, Notes: new string('a', 2001)));
        tooLong.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateDevice_WithMemoOnItsFirstMaintenance_StoresIt()
    {
        var (client, _) = await CreateClientWithDeviceAsync();
        var houseId = (await (await client.GetAsync("/api/v1/houses")).Content.ReadAsJsonAsync<HousesListResponseDto>())!.Houses.First().Id;

        var response = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices",
            new CreateDeviceRequestDto(
                maintenance: new DeviceMaintenanceRequestDto(
                    customDays: null, customMonths: null, scheduleMode: null, anchorDay: null, anchorMonth: null, anchorYear: null,
                    lastIntervention: new LastInterventionDto(null, LastInterventionKind.Unknown, null, null),
                    notes: "Penser au filtre", name: "Entretien annuel", periodicity: HouseFlow.Contracts.Periodicity.Annual),
                name: "Chaudière", type: "Chaudière Gaz", brand: null, model: null, installDate: null));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var device = await response.Content.ReadAsJsonAsync<DeviceDto>();
        var detail = await (await client.GetAsync($"/api/v1/devices/{device!.Id}")).Content.ReadAsJsonAsync<DeviceDetailDto>();
        detail!.Maintenances.Single().Notes.Should().Be("Penser au filtre");
    }

    // ---------------------------------------------------------------- update

    [Fact]
    public async Task Update_AddsThenChangesTheMemo()
    {
        var (client, deviceId) = await CreateClientWithDeviceAsync();
        var type = await CreateTypeAsync(client, deviceId, notes: null);

        var added = await UpdateNotesAsync(client, type.Id, " Racheter un filtre ");
        added.StatusCode.Should().Be(HttpStatusCode.OK);
        (await added.Content.ReadAsJsonAsync<MaintenanceDto>())!.Notes.Should().Be("Racheter un filtre");

        var changed = await UpdateNotesAsync(client, type.Id, "Racheter deux filtres");
        (await changed.Content.ReadAsJsonAsync<MaintenanceDto>())!.Notes.Should().Be("Racheter deux filtres");
        (await ListedAsync(client, deviceId, type.Id)).Notes.Should().Be("Racheter deux filtres");
    }

    [Fact]
    public async Task Update_WithoutNotes_KeepsTheMemo()
    {
        var (client, deviceId) = await CreateClientWithDeviceAsync();
        var type = await CreateTypeAsync(client, deviceId, "À garder");

        // Another field only: the memo (absent or null in the body) is untouched.
        var response = await client.PutAsJsonAsync($"/api/v1/maintenances/{type.Id}",
            new UpdateMaintenanceRequestDto(Name: "Ramonage annuel", Periodicity: null, CustomDays: null));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsJsonAsync<MaintenanceDto>())!.Notes.Should().Be("À garder");
        (await ListedAsync(client, deviceId, type.Id)).Notes.Should().Be("À garder");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Update_WithEmptyOrBlankNotes_ClearsTheMemo(string blank)
    {
        var (client, deviceId) = await CreateClientWithDeviceAsync();
        var type = await CreateTypeAsync(client, deviceId, "À effacer");

        var response = await UpdateNotesAsync(client, type.Id, blank);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsJsonAsync<MaintenanceDto>())!.Notes.Should().BeNull();
        (await ListedAsync(client, deviceId, type.Id)).Notes.Should().BeNull();
    }

    [Fact]
    public async Task Update_With2001Characters_Is400_AndKeepsTheMemo()
    {
        var (client, deviceId) = await CreateClientWithDeviceAsync();
        var type = await CreateTypeAsync(client, deviceId, "Avant");

        var response = await UpdateNotesAsync(client, type.Id, new string('b', 2001));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ListedAsync(client, deviceId, type.Id)).Notes.Should().Be("Avant");
    }

    [Fact]
    public async Task LoggingAMaintenance_DoesNotClearTheMemo()
    {
        var (client, deviceId) = await CreateClientWithDeviceAsync();
        var type = await CreateTypeAsync(client, deviceId, "Penser au ramonage");

        var log = await client.PostAsJsonAsync($"/api/v1/maintenances/{type.Id}/interventions",
            new CreateInterventionRequestDto(date: DateTime.UtcNow.Date, cost: null, provider: null, notes: "Fait"));
        log.StatusCode.Should().Be(HttpStatusCode.Created);

        (await ListedAsync(client, deviceId, type.Id)).Notes.Should().Be("Penser au ramonage");
    }

    // ---------------------------------------------------------------- reads that feed MaintenanceRow

    [Fact]
    public async Task Memo_IsOnDueDates_AndOnTheDashboard_TasksAndNextTask()
    {
        var (client, deviceId) = await CreateClientWithDeviceAsync();
        // « Plus ancien »: due today, so the type is a task to handle.
        var due = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances",
            new CreateMaintenanceRequestDto("En retard", Periodicity.Annual, null,
                LastIntervention: new LastInterventionDto(null, LastInterventionKind.Older, null, null), Notes: "Mémo de la tâche due"));
        var dueType = await due.Content.ReadAsJsonAsync<MaintenanceDto>();

        var upcoming = await (await client.GetAsync("/api/v1/due-dates")).Content.ReadAsJsonAsync<DueDatesResponseDto>();
        upcoming!.DueDates.Single(t => t.MaintenanceId == dueType!.Id).Notes.Should().Be("Mémo de la tâche due");

        var dashboard = await (await client.GetAsync("/api/v1/dashboard")).Content.ReadAsJsonAsync<DashboardDto>();
        dashboard!.Tasks.Single(t => t.MaintenanceId == dueType!.Id).Notes.Should().Be("Mémo de la tâche due");

        // Nothing to handle: the dashboard shows the next up-to-date task, memo included.
        var (client2, deviceId2) = await CreateClientWithDeviceAsync();
        var upToDate = await client2.PostAsJsonAsync($"/api/v1/devices/{deviceId2}/maintenances",
            new CreateMaintenanceRequestDto("À jour", Periodicity.Annual, null,
                LastIntervention: new LastInterventionDto(null, LastInterventionKind.Month, DateTime.UtcNow.Month, DateTime.UtcNow.Year), Notes: "Mémo de la prochaine"));
        upToDate.StatusCode.Should().Be(HttpStatusCode.Created);
        var dashboard2 = await (await client2.GetAsync("/api/v1/dashboard")).Content.ReadAsJsonAsync<DashboardDto>();
        dashboard2!.Tasks.Should().BeEmpty();
        dashboard2.NextTask.Should().NotBeNull();
        dashboard2.NextTask!.Notes.Should().Be("Mémo de la prochaine");
    }

    [Fact]
    public async Task Memo_IsInTheDataExport_Json()
    {
        var (client, deviceId) = await CreateClientWithDeviceAsync();
        await CreateTypeAsync(client, deviceId, "Mémo exporté");

        var json = await (await client.GetAsync("/api/v1/users/me/export")).Content.ReadAsJsonAsync<UserDataExportDto>();
        json!.Houses.SelectMany(h => h.Devices).SelectMany(d => d.Maintenances)
            .Should().ContainSingle(t => t.Notes == "Mémo exporté");
    }

    // Un export par heure et par utilisateur : le CSV a donc son propre utilisateur.
    [Fact]
    public async Task Memo_IsInTheDataExport_Csv()
    {
        var (client, deviceId) = await CreateClientWithDeviceAsync();
        await CreateTypeAsync(client, deviceId, "Mémo exporté");

        var csv = await client.GetAsync("/api/v1/users/me/export?format=csv");
        csv.StatusCode.Should().Be(HttpStatusCode.OK);
        using var archive = new System.IO.Compression.ZipArchive(await csv.Content.ReadAsStreamAsync());
        using var reader = new StreamReader(archive.GetEntry("maintenances.csv")!.Open());
        (await reader.ReadToEndAsync()).Should().Contain("Mémo exporté");
    }
}

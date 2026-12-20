using HouseFlow.Application.Common;
using FluentAssertions;
using HouseFlow.Application.DTOs;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Devices;

[Collection("Integration")]
public class DevicesTests
{
    private readonly IntegrationTestFixture _fixture;

    public DevicesTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    private HttpClient CreateClient() => _fixture.CreateApiClient();

    private async Task<(HttpClient client, string token, Guid houseId)> CreateAuthenticatedClientWithHouseAsync()
    {
        var client = CreateClient();
        var email = $"test-{Guid.NewGuid()}@example.com";
        var registerRequest = new RegisterRequestDto(email: email, firstName: "Test", lastName: "User", password: "Password123!", consentAccepted: true);

        var response = await client.PostAsJsonAsync("/api/v1/auth/register", registerRequest);
        response.EnsureSuccessStatusCode();

        var authResponse = await response.Content.ReadAsJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authResponse!.AccessToken);

        // Registration creates no house any more (onboarding P05 does): create one
        var houseId = await client.CreateHouseAsync();

        return (client, authResponse.AccessToken, houseId);
    }

    private static CreateDeviceRequestDto CreateValidDeviceRequest(string? name = null) => new(
        maintenance: null,
        name: name ?? $"Appareil Test {Guid.NewGuid().ToString("N")[..8]}",
        type: "Chaudiere Gaz",
        brand: "Viessmann",
        model: "Vitodens 200",
        installDate: Today.AddYears(-2)
    );

    #region Create Device Tests

    [Fact]
    public async Task CreateDevice_InOwnHouse_ReturnsDevice()
    {
        // Arrange
        var (client, _, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var request = CreateValidDeviceRequest("Ma Chaudiere");

        // Act
        var response = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var device = await response.Content.ReadAsJsonAsync<DeviceDto>();
        device.Should().NotBeNull();
        device!.Id.Should().NotBeEmpty();
        device.Name.Should().Be("Ma Chaudiere");
        device.Type.Should().Be("Chaudiere Gaz");
        device.Brand.Should().Be("Viessmann");
        device.Model.Should().Be("Vitodens 200");
        device.HouseId.Should().Be(houseId);

        // Verify Location header
        response.Headers.Location.Should().NotBeNull();
        response.Headers.Location!.ToString().Should().Contain(device.Id.ToString());
    }

    [Fact]
    public async Task CreateDevice_WithPompeHydrophoreType_ReturnsDevice()
    {
        // Arrange
        var (client, _, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var request = new CreateDeviceRequestDto(
            maintenance: null,
            name: "Pompe Sous-sol",
            type: "Pompe hydrophore",
            brand: "Grundfos",
            model: "MQ3-45",
            installDate: Today.AddYears(-1)
        );

        // Act
        var response = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var device = await response.Content.ReadAsJsonAsync<DeviceDto>();
        device.Should().NotBeNull();
        device!.Type.Should().Be("Pompe hydrophore");
    }

    [Fact]
    public async Task CreateDevice_InOtherUserHouse_Returns403Forbidden()
    {
        // Arrange - Create User 1 with house
        var (client1, _, houseId1) = await CreateAuthenticatedClientWithHouseAsync();

        // Create User 2
        var (client2, _, _) = await CreateAuthenticatedClientWithHouseAsync();

        var request = CreateValidDeviceRequest();

        // Act - User 2 tries to create device in User 1's house
        var response = await client2.PostAsJsonAsync($"/api/v1/houses/{houseId1}/devices", request);

        // Assert - Returns Forbidden (403) - user doesn't have access to this house
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CreateDevice_WithoutAuth_Returns401Unauthorized()
    {
        // Arrange
        var client = CreateClient(); // No authentication
        var request = CreateValidDeviceRequest();
        var fakeHouseId = Guid.NewGuid();

        // Act
        var response = await client.PostAsJsonAsync($"/api/v1/houses/{fakeHouseId}/devices", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreateDevice_WithEmptyName_Returns400BadRequest()
    {
        // Arrange
        var (client, _, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var request = new CreateDeviceRequestDto(
            maintenance: null,
            name: "",
            type: "Chaudiere",
            brand: null,
            model: null,
            installDate: null
        );

        // Act
        var response = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateDevice_WithEmptyType_Returns400BadRequest()
    {
        // Arrange
        var (client, _, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var request = new CreateDeviceRequestDto(
            maintenance: null,
            name: "Test Device",
            type: "",
            brand: null,
            model: null,
            installDate: null
        );

        // Act
        var response = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateDevice_WithInvalidEmbeddedMaintenance_Returns400AndCreatesNoDevice()
    {
        var (client, _, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var request = new CreateDeviceRequestDto(
            maintenance: new DeviceMaintenanceRequestDto(
                intervalMonths: 12, scheduleMode: HouseFlow.Contracts.ScheduleMode.FixedDate, anchorDay: null, anchorMonth: null, anchorYear: null,
                lastInterventionDate: null, notes: null, name: "Entretien annuel"),
            name: "Chaudière", type: "Chaudière Gaz", brand: null, model: null, installDate: null);

        var response = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, "a fixed date needs an anchor day");
        var devices = await (await client.GetAsync($"/api/v1/houses/{houseId}")).Content.ReadDevicesAsync();
        devices.Should().BeEmpty("device and maintenance type are created together or not at all");
    }

    [Fact]
    public async Task CreateDevice_WithEmbeddedLastInterventionDate_CreatesTheRecordOnTheExactDay()
    {
        var (client, _, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var day = Today.AddMonths(-1).AddDays(-2);
        var request = new CreateDeviceRequestDto(
            maintenance: new DeviceMaintenanceRequestDto(
                intervalMonths: 12, scheduleMode: null, anchorDay: null, anchorMonth: null, anchorYear: null,
                lastInterventionDate: day,
                notes: null, name: "Entretien annuel"),
            name: "Chaudière", type: "Chaudière Gaz", brand: null, model: null, installDate: null);

        var response = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", request);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var device = await response.Content.ReadAsJsonAsync<DeviceDto>();
        var history = await (await client.GetAsync($"/api/v1/devices/{device!.Id}/interventions")).Content.ReadAsJsonAsync<InterventionsResponseDto>();
        var record = history!.Interventions.Should().ContainSingle().Subject;
        record.Date.Should().Be(day);
        record.Notes.Should().BeNull();
    }

    [Fact]
    public async Task CreateDevice_WithEmbeddedMaintenanceWithoutLastInterventionDate_CreatesNoRecord_AndTheTypeIsToRenseigner()
    {
        var (client, _, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var request = new CreateDeviceRequestDto(
            maintenance: new DeviceMaintenanceRequestDto(
                intervalMonths: 12, scheduleMode: null, anchorDay: null, anchorMonth: null, anchorYear: null,
                lastInterventionDate: null, notes: null, name: "Entretien annuel"),
            name: "Chaudière", type: "Chaudière Gaz", brand: null, model: null, installDate: null);

        var response = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", request);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var device = await response.Content.ReadAsJsonAsync<DeviceDto>();
        var history = await (await client.GetAsync($"/api/v1/devices/{device!.Id}/interventions")).Content.ReadAsJsonAsync<InterventionsResponseDto>();
        history!.Interventions.Should().BeEmpty();

        var detail = await (await client.GetAsync($"/api/v1/devices/{device.Id}")).Content.ReadAsJsonAsync<DeviceDetailDto>();
        var type = detail!.Maintenances.Should().ContainSingle().Subject;
        type.Name.Should().Be("Entretien annuel");
        type.NextDueDate.Should().BeNull("« À renseigner »: the application never guesses a due date");
        type.Status.Should().Be("to_fill");
        detail.Status.Should().Be("to_fill");
        detail.PendingCount.Should().Be(0);
        detail.OverdueCount.Should().Be(0);
        detail.UpToDateCount.Should().Be(0);

        var house = await (await client.GetAsync($"/api/v1/houses/{houseId}")).Content.ReadAsJsonAsync<HouseDetailDto>();
        house!.MaintenancesCount.Should().Be(1, "a type to fill in is counted in the total");
        house.Status.Should().Be("to_fill");
        var dueDates = await (await client.GetAsync("/api/v1/due-dates")).Content.ReadAsJsonAsync<DueDatesResponseDto>();
        dueDates!.DueDates.Should().BeEmpty();
    }

    [Fact]
    public async Task CreateDevice_WithEmbeddedLastInterventionDateInTheFuture_Returns400AndCreatesNoDevice()
    {
        var (client, _, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var request = new CreateDeviceRequestDto(
            maintenance: new DeviceMaintenanceRequestDto(
                intervalMonths: 12, scheduleMode: null, anchorDay: null, anchorMonth: null, anchorYear: null,
                lastInterventionDate: Today.AddDays(1),
                notes: null, name: "Entretien annuel"),
            name: "Chaudière", type: "Chaudière Gaz", brand: null, model: null, installDate: null);

        var response = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var devices = await (await client.GetAsync($"/api/v1/houses/{houseId}")).Content.ReadDevicesAsync();
        devices.Should().BeEmpty();
    }

    [Fact]
    public async Task CreateDevice_WithEmbeddedLastInterventionDate_AndNoPeriod_Returns400AndCreatesNoDevice()
    {
        var (client, _, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var request = new CreateDeviceRequestDto(
            maintenance: new DeviceMaintenanceRequestDto(
                intervalMonths: null, scheduleMode: null, anchorDay: null, anchorMonth: null, anchorYear: null,
                lastInterventionDate: Today.AddMonths(-1),
                notes: null, name: "Piles"),
            name: "Détecteur", type: "Détecteur de Fumée", brand: null, model: null, installDate: null);

        var response = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", request);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var devices = await (await client.GetAsync($"/api/v1/houses/{houseId}")).Content.ReadDevicesAsync();
        devices.Should().BeEmpty("device and maintenance type are created together or not at all");
    }

    [Fact]
    public async Task CreateDevice_WithTheRemovedEmbeddedLastInterventionProperty_IgnoresIt_AndCreatesNoRecord()
    {
        var (client, _, houseId) = await CreateAuthenticatedClientWithHouseAsync();

        var response = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", new
        {
            name = "Chaudière",
            type = "Chaudière Gaz",
            maintenance = new
            {
                name = "Entretien annuel",
                intervalMonths = 12,
                lastIntervention = new { kind = "Date", date = Today.AddMonths(-1).ToString("yyyy-MM-dd") },
            },
        });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var device = await response.Content.ReadAsJsonAsync<DeviceDto>();
        var history = await (await client.GetAsync($"/api/v1/devices/{device!.Id}/interventions")).Content.ReadAsJsonAsync<InterventionsResponseDto>();
        history!.Interventions.Should().BeEmpty("the removed property has no effect");
        var detail = await (await client.GetAsync($"/api/v1/devices/{device.Id}")).Content.ReadAsJsonAsync<DeviceDetailDto>();
        detail!.Maintenances.Single().NextDueDate.Should().BeNull();
    }

    [Fact]
    public async Task Devices_UnknownHouse_Return404()
    {
        var (client, _, _) = await CreateAuthenticatedClientWithHouseAsync();
        var unknownHouse = Guid.NewGuid();

        var list = await client.GetAsync($"/api/v1/houses/{unknownHouse}");
        list.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await list.ReadErrorCodeAsync()).Should().Be("not_found");

        var create = await client.PostAsJsonAsync($"/api/v1/houses/{unknownHouse}/devices", CreateValidDeviceRequest());
        create.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    #endregion

    #region Removed list routes (#524)

    [Fact]
    public async Task RemovedListRoutes_AreNotServedAnymore_AndTheDetailsCarryTheLists()
    {
        // Arrange
        var (client, _, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var created = await (await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", CreateValidDeviceRequest("Chaudière")))
            .Content.ReadAsJsonAsync<DeviceDto>();
        await client.PostAsJsonAsync($"/api/v1/devices/{created!.Id}/maintenances", new CreateMaintenanceRequestDto("Entretien annuel", 12));

        // Act: the paths still exist for POST, so a GET is refused (405) rather than unknown (404)
        var devices = await client.GetAsync($"/api/v1/houses/{houseId}/devices");
        var maintenances = await client.GetAsync($"/api/v1/devices/{created.Id}/maintenances");

        // Assert
        devices.StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
        maintenances.StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
        (await client.GetDevicesAsync(houseId)).Should().ContainSingle().Which.Id.Should().Be(created.Id);
        (await client.GetMaintenancesAsync(created.Id)).Should().ContainSingle().Which.Name.Should().Be("Entretien annuel");
    }

    #endregion

    #region Get Device Tests

    [Fact]
    public async Task GetDevice_AsOwner_ReturnsDeviceWithMaintenances()
    {
        // Arrange
        var (client, _, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var createRequest = CreateValidDeviceRequest("Mon Appareil Detail");

        var createResponse = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", createRequest);
        var createdDevice = await createResponse.Content.ReadAsJsonAsync<DeviceDto>();

        // Act
        var response = await client.GetAsync($"/api/v1/devices/{createdDevice!.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var deviceDetail = await response.Content.ReadAsJsonAsync<DeviceDetailDto>();
        deviceDetail.Should().NotBeNull();
        deviceDetail!.Id.Should().Be(createdDevice.Id);
        deviceDetail.Name.Should().Be("Mon Appareil Detail");
        deviceDetail.Maintenances.Should().NotBeNull();
    }

    [Fact]
    public async Task GetDevice_NotOwner_Returns403Forbidden()
    {
        // Arrange - Create device with User 1
        var (client1, _, houseId1) = await CreateAuthenticatedClientWithHouseAsync();
        var createResponse = await client1.PostAsJsonAsync($"/api/v1/houses/{houseId1}/devices", CreateValidDeviceRequest());
        var createdDevice = await createResponse.Content.ReadAsJsonAsync<DeviceDto>();

        // Create User 2
        var (client2, _, _) = await CreateAuthenticatedClientWithHouseAsync();

        // Act - User 2 tries to access User 1's device
        var response = await client2.GetAsync($"/api/v1/devices/{createdDevice!.Id}");

        // Assert - API returns Forbidden for unauthorized access
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetDevices_ForOwnHouse_ReturnsDevicesList()
    {
        // Arrange
        var (client, _, houseId) = await CreateAuthenticatedClientWithHouseAsync();

        // Create 2 devices
        await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", CreateValidDeviceRequest("Device 1"));
        await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", CreateValidDeviceRequest("Device 2"));

        // Act
        var response = await client.GetAsync($"/api/v1/houses/{houseId}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var devices = await response.Content.ReadDevicesAsync();
        devices.Should().NotBeNull();
        devices.Should().HaveCount(2);
        devices.Should().Contain(d => d.Name == "Device 1");
        devices.Should().Contain(d => d.Name == "Device 2");
    }

    #endregion

    #region Update Device Tests

    [Fact]
    public async Task UpdateDevice_AsOwner_UpdatesSuccessfully()
    {
        // Arrange
        var (client, _, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var createResponse = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", CreateValidDeviceRequest("Old Name"));
        var createdDevice = await createResponse.Content.ReadAsJsonAsync<DeviceDto>();

        var updateRequest = new UpdateDeviceRequestDto(
            name: "New Name",
            type: "Pompe a Chaleur",
            brand: "Daikin",
            model: "Altherma 3",
            installDate: Today.AddYears(-1)
        );

        // Act
        var response = await client.PutAsJsonAsync($"/api/v1/devices/{createdDevice!.Id}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var updatedDevice = await response.Content.ReadAsJsonAsync<DeviceDto>();
        updatedDevice.Should().NotBeNull();
        updatedDevice!.Name.Should().Be("New Name");
        updatedDevice.Type.Should().Be("Pompe a Chaleur");
        updatedDevice.Brand.Should().Be("Daikin");
        updatedDevice.Model.Should().Be("Altherma 3");
    }

    [Fact]
    public async Task UpdateDevice_NullOptionalFields_ClearsThemAndKeepsNameAndType()
    {
        // Arrange — M2 edit where the user emptied brand, model and installation date
        var (client, _, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var createResponse = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices",
            new CreateDeviceRequestDto(maintenance: null, name: "Chaudière", type: "Chaudière Gaz",
                brand: "Viessmann", model: "Vitodens", installDate: Today.AddYears(-3)));
        var createdDevice = await createResponse.Content.ReadAsJsonAsync<DeviceDto>();

        // Act
        var response = await client.PutAsJsonAsync($"/api/v1/devices/{createdDevice!.Id}",
            new UpdateDeviceRequestDto(name: null, type: null, brand: null, model: null, installDate: null));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = await response.Content.ReadAsJsonAsync<DeviceDto>();
        updated!.Name.Should().Be("Chaudière");
        updated.Type.Should().Be("Chaudière Gaz");
        updated.Brand.Should().BeNull();
        updated.Model.Should().BeNull();
        updated.InstallDate.Should().BeNull();
    }

    [Fact]
    public async Task UpdateDevice_NotOwner_Returns403Forbidden()
    {
        // Arrange - Create device with User 1
        var (client1, _, houseId1) = await CreateAuthenticatedClientWithHouseAsync();
        var createResponse = await client1.PostAsJsonAsync($"/api/v1/houses/{houseId1}/devices", CreateValidDeviceRequest());
        var createdDevice = await createResponse.Content.ReadAsJsonAsync<DeviceDto>();

        // Create User 2
        var (client2, _, _) = await CreateAuthenticatedClientWithHouseAsync();

        var updateRequest = new UpdateDeviceRequestDto(name: "Hacked Name", type: null, brand: null, model: null, installDate: null);

        // Act - User 2 tries to update User 1's device
        var response = await client2.PutAsJsonAsync($"/api/v1/devices/{createdDevice!.Id}", updateRequest);

        // Assert - API returns Forbidden for unauthorized access
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    #endregion

    #region Delete Device Tests

    [Fact]
    public async Task DeleteDevice_AsOwner_DeletesCascade()
    {
        // Arrange
        var (client, _, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var createResponse = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", CreateValidDeviceRequest());
        var createdDevice = await createResponse.Content.ReadAsJsonAsync<DeviceDto>();

        // Act
        var deleteResponse = await client.DeleteAsync($"/api/v1/devices/{createdDevice!.Id}");

        // Assert
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Verify device no longer exists
        var getResponse = await client.GetAsync($"/api/v1/devices/{createdDevice.Id}");
        getResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeleteDevice_NotOwner_Returns403Forbidden()
    {
        // Arrange - Create device with User 1
        var (client1, _, houseId1) = await CreateAuthenticatedClientWithHouseAsync();
        var createResponse = await client1.PostAsJsonAsync($"/api/v1/houses/{houseId1}/devices", CreateValidDeviceRequest());
        var createdDevice = await createResponse.Content.ReadAsJsonAsync<DeviceDto>();

        // Create User 2
        var (client2, _, _) = await CreateAuthenticatedClientWithHouseAsync();

        // Act - User 2 tries to delete User 1's device
        var response = await client2.DeleteAsync($"/api/v1/devices/{createdDevice!.Id}");

        // Assert - API returns Forbidden for unauthorized access
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Verify device still exists for User 1
        var getResponse = await client1.GetAsync($"/api/v1/devices/{createdDevice.Id}");
        getResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    #endregion
}

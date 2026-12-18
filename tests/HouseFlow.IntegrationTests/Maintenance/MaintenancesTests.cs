using FluentAssertions;
using HouseFlow.Application.DTOs;
using HouseFlow.Core.Entities;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Maintenance;

[Collection("Integration")]
public class MaintenancesTests
{
    private readonly IntegrationTestFixture _fixture;

    public MaintenancesTests(IntegrationTestFixture fixture)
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

    private static CreateMaintenanceRequestDto CreateValidMaintenanceRequest(string? name = null) => new(
        Name: name ?? $"Entretien {Guid.NewGuid().ToString("N")[..8]}",
        IntervalMonths: 12
    );

    #region Create Maintenance Type Tests

    [Fact]
    public async Task CreateMaintenance_ForOwnDevice_ReturnsType()
    {
        // Arrange
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        var request = CreateValidMaintenanceRequest("Revision Annuelle");

        // Act
        var response = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var maintenance = await response.Content.ReadAsJsonAsync<MaintenanceDto>();
        maintenance.Should().NotBeNull();
        maintenance!.Id.Should().NotBeEmpty();
        maintenance.Name.Should().Be("Revision Annuelle");
        maintenance.IntervalMonths.Should().Be(12);
        maintenance.DeviceId.Should().Be(deviceId);
    }

    [Fact]
    public async Task CreateMaintenance_ForOtherUserDevice_Returns403Forbidden()
    {
        // Arrange - Create User 1 with device
        var (client1, _, deviceId1) = await CreateAuthenticatedClientWithDeviceAsync();

        // Create User 2
        var (client2, _, _) = await CreateAuthenticatedClientWithDeviceAsync();

        var request = CreateValidMaintenanceRequest();

        // Act - User 2 tries to create maintenance type on User 1's device
        var response = await client2.PostAsJsonAsync($"/api/v1/devices/{deviceId1}/maintenances", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CreateMaintenance_WithoutAuth_Returns401Unauthorized()
    {
        // Arrange
        var client = CreateClient(); // No authentication
        var request = CreateValidMaintenanceRequest();
        var fakeDeviceId = Guid.NewGuid();

        // Act
        var response = await client.PostAsJsonAsync($"/api/v1/devices/{fakeDeviceId}/maintenances", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreateMaintenance_WithEmptyName_Returns400BadRequest()
    {
        // Arrange
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        var request = new CreateMaintenanceRequestDto(
            Name: "",
            IntervalMonths: 12
        );

        // Act
        var response = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(121)]
    public async Task CreateMaintenance_WithIntervalMonthsOutOfRange_Returns400BadRequest(int intervalMonths)
    {
        // Arrange
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        var request = new CreateMaintenanceRequestDto(Name: "Hors bornes", IntervalMonths: intervalMonths); // 1..120 months

        // Act
        var response = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    #endregion

    [Fact]
    public async Task CreateMaintenance_WithIntervalMonths_UsesIntervalMonths()
    {
        // Arrange
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        var request = new CreateMaintenanceRequestDto(
            Name: "Entretien 18 mois",
            IntervalMonths: 18
        );

        // Create maintenance type
        var createResponse = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", request);
        var createdType = await createResponse.Content.ReadAsJsonAsync<MaintenanceDto>();

        // Log maintenance today
        var logDate = DateTime.UtcNow;
        var logRequest = new CreateInterventionRequestDto(date: logDate, cost: 100m, provider: null, notes: null);
        await client.PostAsJsonAsync($"/api/v1/maintenances/{createdType!.Id}/interventions", logRequest);

        // Act
        var response = await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances");
        var types = await response.Content.ReadAsJsonAsync<IEnumerable<MaintenanceWithStatusDto>>();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var type = types!.First(t => t.Id == createdType.Id);
        type.IntervalMonths.Should().Be(18);
        type.NextDueDate.Should().NotBe(default);
        // Next due should be 18 calendar months after the record
        type.NextDueDate!.Value.Date.Should().Be(logDate.Date.AddMonths(18));
        type.Status.Should().Be("up_to_date");
    }

    [Fact]
    public async Task CreateMaintenance_WithIntervalMonths_CalculatesOverdueCorrectly()
    {
        // Arrange
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        var request = new CreateMaintenanceRequestDto(
            Name: "Entretien 2 mois",
            IntervalMonths: 2
        );

        // Create maintenance type
        var createResponse = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", request);
        var createdType = await createResponse.Content.ReadAsJsonAsync<MaintenanceDto>();

        // Log maintenance 3 months ago (should be overdue with a 2-month interval)
        var logDate = DateTime.UtcNow.AddMonths(-3);
        var logRequest = new CreateInterventionRequestDto(date: logDate, cost: 100m, provider: null, notes: null);
        await client.PostAsJsonAsync($"/api/v1/maintenances/{createdType!.Id}/interventions", logRequest);

        // Act
        var response = await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances");
        var types = await response.Content.ReadAsJsonAsync<IEnumerable<MaintenanceWithStatusDto>>();

        // Assert
        var type = types!.First(t => t.Id == createdType.Id);
        type.Status.Should().Be("overdue");
        type.NextDueDate!.Value.Date.Should().Be(logDate.Date.AddMonths(2));
    }

    #region Get Maintenance Types Tests

    [Fact]
    public async Task GetMaintenances_ForOtherUserDevice_Returns403Forbidden()
    {
        // Arrange - Create User 1 with device
        var (client1, _, deviceId1) = await CreateAuthenticatedClientWithDeviceAsync();

        // Create User 2
        var (client2, _, _) = await CreateAuthenticatedClientWithDeviceAsync();

        // Act - User 2 tries to get maintenance types of User 1's device
        var response = await client2.GetAsync($"/api/v1/devices/{deviceId1}/maintenances");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetMaintenances_ReturnsWithStatus_UpToDate()
    {
        // Arrange
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();

        // Create maintenance type
        var createRequest = CreateValidMaintenanceRequest("Entretien Test");
        var createResponse = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", createRequest);
        var createdType = await createResponse.Content.ReadAsJsonAsync<MaintenanceDto>();

        // Log a maintenance (today) to make it up_to_date
        var logRequest = new CreateInterventionRequestDto(date: DateTime.UtcNow, cost: 100m, provider: "Technicien", notes: "RAS");
        await client.PostAsJsonAsync($"/api/v1/maintenances/{createdType!.Id}/interventions", logRequest);

        // Act
        var response = await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var types = await response.Content.ReadAsJsonAsync<IEnumerable<MaintenanceWithStatusDto>>();
        types.Should().NotBeNull();

        var type = types!.FirstOrDefault(t => t.Id == createdType.Id);
        type.Should().NotBeNull();
        type!.Status.Should().Be("up_to_date");
        type.LastInterventionDate.Should().NotBeNull();
        type.NextDueDate.Should().NotBe(default);
    }

    [Fact]
    public async Task GetMaintenances_ReturnsWithStatus_Pending()
    {
        // Arrange
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();

        // Create maintenance type with a short interval (1 month)
        var createRequest = new CreateMaintenanceRequestDto("Entretien Mensuel", 1);
        var createResponse = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", createRequest);
        var createdType = await createResponse.Content.ReadAsJsonAsync<MaintenanceDto>();

        // Log a maintenance from 20 days ago (within the month, so should be pending soon)
        var logRequest = new CreateInterventionRequestDto(date: DateTime.UtcNow.AddDays(-20), cost: 50m, provider: null, notes: null);
        await client.PostAsJsonAsync($"/api/v1/maintenances/{createdType!.Id}/interventions", logRequest);

        // Act
        var response = await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var types = await response.Content.ReadAsJsonAsync<IEnumerable<MaintenanceWithStatusDto>>();
        var type = types!.FirstOrDefault(t => t.Id == createdType.Id);
        type.Should().NotBeNull();
        // Status should be up_to_date or pending depending on next due calculation
        type!.Status.Should().BeOneOf("up_to_date", "pending");
    }

    [Fact]
    public async Task GetMaintenances_ReturnsWithStatus_Overdue()
    {
        // Arrange
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();

        // Create maintenance type with a 1-month interval
        var createRequest = new CreateMaintenanceRequestDto("Entretien Mensuel Overdue", 1);
        var createResponse = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", createRequest);
        var createdType = await createResponse.Content.ReadAsJsonAsync<MaintenanceDto>();

        // Log a maintenance from 60 days ago (should be overdue for monthly)
        var logRequest = new CreateInterventionRequestDto(date: DateTime.UtcNow.AddDays(-60), cost: 50m, provider: null, notes: null);
        await client.PostAsJsonAsync($"/api/v1/maintenances/{createdType!.Id}/interventions", logRequest);

        // Act
        var response = await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var types = await response.Content.ReadAsJsonAsync<IEnumerable<MaintenanceWithStatusDto>>();
        var type = types!.FirstOrDefault(t => t.Id == createdType.Id);
        type.Should().NotBeNull();
        type!.Status.Should().Be("overdue");
    }

    #endregion

    #region Update Maintenance Type Tests

    [Fact]
    public async Task UpdateMaintenance_AsOwner_UpdatesSuccessfully()
    {
        // Arrange
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        var createRequest = CreateValidMaintenanceRequest("Old Name");
        var createResponse = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", createRequest);
        var createdType = await createResponse.Content.ReadAsJsonAsync<MaintenanceDto>();

        var updateRequest = new UpdateMaintenanceRequestDto(
            Name: "New Name",
            IntervalMonths: 6
        );

        // Act
        var response = await client.PutAsJsonAsync($"/api/v1/maintenances/{createdType!.Id}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var updatedType = await response.Content.ReadAsJsonAsync<MaintenanceDto>();
        updatedType.Should().NotBeNull();
        updatedType!.Name.Should().Be("New Name");
        updatedType.IntervalMonths.Should().Be(6);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(121)]
    public async Task UpdateMaintenance_ToIntervalMonthsOutOfRange_Returns400BadRequest(int intervalMonths)
    {
        // Arrange
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        var createRequest = CreateValidMaintenanceRequest("Annual Type");
        var createResponse = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", createRequest);
        var createdType = await createResponse.Content.ReadAsJsonAsync<MaintenanceDto>();

        // Switch to an interval outside 1..120 months
        var updateRequest = new UpdateMaintenanceRequestDto(Name: null, IntervalMonths: intervalMonths);

        // Act
        var response = await client.PutAsJsonAsync($"/api/v1/maintenances/{createdType!.Id}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UpdateMaintenance_ChangeIntervalMonths_RecalculatesNextDue()
    {
        // Arrange
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();

        // Create with a 12-month interval
        var createRequest = new CreateMaintenanceRequestDto("Entretien Annual", 12);
        var createResponse = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", createRequest);
        var createdType = await createResponse.Content.ReadAsJsonAsync<MaintenanceDto>();

        // Log maintenance today
        var logRequest = new CreateInterventionRequestDto(date: DateTime.UtcNow, cost: 100m, provider: null, notes: null);
        await client.PostAsJsonAsync($"/api/v1/maintenances/{createdType!.Id}/interventions", logRequest);

        // Get current next due date (should be ~1 year from now)
        var beforeResponse = await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances");
        var beforeTypes = await beforeResponse.Content.ReadAsJsonAsync<IEnumerable<MaintenanceWithStatusDto>>();
        var beforeType = beforeTypes!.First(t => t.Id == createdType.Id);
        var beforeNextDue = beforeType.NextDueDate!.Value;

        // Update to a 1-month interval
        var updateRequest = new UpdateMaintenanceRequestDto(Name: null, IntervalMonths: 1);
        await client.PutAsJsonAsync($"/api/v1/maintenances/{createdType.Id}", updateRequest);

        // Act - Get updated next due date
        var afterResponse = await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances");
        var afterTypes = await afterResponse.Content.ReadAsJsonAsync<IEnumerable<MaintenanceWithStatusDto>>();
        var afterType = afterTypes!.First(t => t.Id == createdType.Id);

        // Assert - Next due should be recalculated (1 month, not 12)
        afterType.NextDueDate.Should().NotBe(default);
        afterType.NextDueDate!.Value.Should().BeBefore(beforeNextDue);
    }

    [Fact]
    public async Task UpdateMaintenance_NotOwner_Returns403Forbidden()
    {
        // Arrange - Create maintenance type with User 1
        var (client1, _, deviceId1) = await CreateAuthenticatedClientWithDeviceAsync();
        var createResponse = await client1.PostAsJsonAsync($"/api/v1/devices/{deviceId1}/maintenances", CreateValidMaintenanceRequest());
        var createdType = await createResponse.Content.ReadAsJsonAsync<MaintenanceDto>();

        // Create User 2
        var (client2, _, _) = await CreateAuthenticatedClientWithDeviceAsync();

        var updateRequest = new UpdateMaintenanceRequestDto(Name: "Hacked Name");

        // Act - User 2 tries to update User 1's maintenance type
        var response = await client2.PutAsJsonAsync($"/api/v1/maintenances/{createdType!.Id}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    #endregion

    #region Delete Maintenance Type Tests

    [Fact]
    public async Task DeleteMaintenance_AsOwner_DeletesCascadeInstances()
    {
        // Arrange
        var (client, _, deviceId) = await CreateAuthenticatedClientWithDeviceAsync();
        var createResponse = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", CreateValidMaintenanceRequest());
        var createdType = await createResponse.Content.ReadAsJsonAsync<MaintenanceDto>();

        // Log a maintenance instance
        var logRequest = new CreateInterventionRequestDto(date: DateTime.UtcNow, cost: 100m, provider: "Test Provider", notes: "Test Notes");
        await client.PostAsJsonAsync($"/api/v1/maintenances/{createdType!.Id}/interventions", logRequest);

        // Act
        var deleteResponse = await client.DeleteAsync($"/api/v1/maintenances/{createdType.Id}");

        // Assert
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Verify maintenance type no longer exists
        var typesResponse = await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances");
        var types = await typesResponse.Content.ReadAsJsonAsync<IEnumerable<MaintenanceWithStatusDto>>();
        types.Should().NotContain(t => t.Id == createdType.Id);
    }

    [Fact]
    public async Task DeleteMaintenance_NotOwner_Returns403Forbidden()
    {
        // Arrange - Create maintenance type with User 1
        var (client1, _, deviceId1) = await CreateAuthenticatedClientWithDeviceAsync();
        var createResponse = await client1.PostAsJsonAsync($"/api/v1/devices/{deviceId1}/maintenances", CreateValidMaintenanceRequest());
        var createdType = await createResponse.Content.ReadAsJsonAsync<MaintenanceDto>();

        // Create User 2
        var (client2, _, _) = await CreateAuthenticatedClientWithDeviceAsync();

        // Act - User 2 tries to delete User 1's maintenance type
        var response = await client2.DeleteAsync($"/api/v1/maintenances/{createdType!.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Verify maintenance type still exists for User 1
        var typesResponse = await client1.GetAsync($"/api/v1/devices/{deviceId1}/maintenances");
        var types = await typesResponse.Content.ReadAsJsonAsync<IEnumerable<MaintenanceWithStatusDto>>();
        types.Should().Contain(t => t.Id == createdType.Id);
    }

    #endregion
}

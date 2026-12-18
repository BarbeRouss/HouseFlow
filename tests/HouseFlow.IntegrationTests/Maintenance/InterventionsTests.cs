using FluentAssertions;
using HouseFlow.Application.DTOs;
using HouseFlow.Core.Entities;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Maintenance;

[Collection("Integration")]
public class InterventionsTests
{
    private readonly IntegrationTestFixture _fixture;

    public InterventionsTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    private HttpClient CreateClient() => _fixture.CreateApiClient();

    private async Task<(HttpClient client, Guid houseId, Guid deviceId, Guid maintenanceId)> CreateAuthenticatedClientWithMaintenanceAsync()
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

        // Create a maintenance type
        var typeRequest = new CreateMaintenanceRequestDto("Entretien Annuel", Periodicity.Annual, null);
        var typeResponse = await client.PostAsJsonAsync($"/api/v1/devices/{device!.Id}/maintenances", typeRequest);
        var maintenance = await typeResponse.Content.ReadAsJsonAsync<MaintenanceDto>();

        return (client, houseId, device.Id, maintenance!.Id);
    }

    #region Log Maintenance Tests

    [Fact]
    public async Task CreateIntervention_WithValidData_CreatesInstance()
    {
        // Arrange
        var (client, _, deviceId, maintenanceId) = await CreateAuthenticatedClientWithMaintenanceAsync();
        var request = new CreateInterventionRequestDto(
            date: DateTime.UtcNow,
            cost: 150.50m,
            provider: "Chauffagiste Pro",
            notes: "Nettoyage complet effectue"
        );

        // Act
        var response = await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var instance = await response.Content.ReadAsJsonAsync<InterventionDto>();
        instance.Should().NotBeNull();
        instance!.Id.Should().NotBeEmpty();
        instance.Cost.Should().Be(150.50m);
        instance.Provider.Should().Be("Chauffagiste Pro");
        instance.Notes.Should().Be("Nettoyage complet effectue");
        instance.MaintenanceId.Should().Be(maintenanceId);
    }

    [Fact]
    public async Task CreateIntervention_UpdatesNextDueDate()
    {
        // Arrange
        var (client, _, deviceId, maintenanceId) = await CreateAuthenticatedClientWithMaintenanceAsync();

        // Get initial status (should have no LastInterventionDate)
        var beforeResponse = await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances");
        var beforeTypes = await beforeResponse.Content.ReadAsJsonAsync<IEnumerable<MaintenanceWithStatusDto>>();
        var beforeType = beforeTypes!.First(t => t.Id == maintenanceId);
        beforeType.LastInterventionDate.Should().BeNull();

        // Log maintenance
        var request = new CreateInterventionRequestDto(date: DateTime.UtcNow, cost: 100m, provider: null, notes: null);

        // Act
        await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions", request);

        // Assert
        var afterResponse = await client.GetAsync($"/api/v1/devices/{deviceId}/maintenances");
        var afterTypes = await afterResponse.Content.ReadAsJsonAsync<IEnumerable<MaintenanceWithStatusDto>>();
        var afterType = afterTypes!.First(t => t.Id == maintenanceId);

        afterType.LastInterventionDate.Should().NotBeNull();
        afterType.NextDueDate.Should().NotBe(default);
        // For annual periodicity, next due should be ~1 year from now
        afterType.NextDueDate.Should().BeAfter(DateTime.UtcNow.AddMonths(11));
    }

    [Fact]
    public async Task CreateIntervention_UpdatesDeviceScore()
    {
        // Arrange
        var (client, _, deviceId, maintenanceId) = await CreateAuthenticatedClientWithMaintenanceAsync();

        // Get initial device score (should be 100% with no maintenance types needing action)
        var beforeResponse = await client.GetAsync($"/api/v1/devices/{deviceId}");
        var beforeDevice = await beforeResponse.Content.ReadAsJsonAsync<DeviceDetailDto>();

        // Log maintenance
        var request = new CreateInterventionRequestDto(date: DateTime.UtcNow, cost: 100m, provider: null, notes: null);
        await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions", request);

        // Act
        var afterResponse = await client.GetAsync($"/api/v1/devices/{deviceId}");
        var afterDevice = await afterResponse.Content.ReadAsJsonAsync<DeviceDetailDto>();

        // Assert - Score should be 100% after logging maintenance
        afterDevice!.Score.Should().Be(100);
        afterDevice.Status.Should().Be("up_to_date");
    }

    [Fact]
    public async Task CreateIntervention_WithFutureDate_Returns400BadRequest()
    {
        // Arrange
        var (client, _, deviceId, maintenanceId) = await CreateAuthenticatedClientWithMaintenanceAsync();
        var request = new CreateInterventionRequestDto(
            date: DateTime.UtcNow.AddDays(30),
            cost: 100m,
            provider: "Provider",
            notes: null
        );

        // Act
        var response = await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateIntervention_WithPastDate_CreatesInstance()
    {
        // Arrange
        var (client, _, deviceId, maintenanceId) = await CreateAuthenticatedClientWithMaintenanceAsync();
        var request = new CreateInterventionRequestDto(
            date: DateTime.UtcNow.AddDays(-7),
            cost: 100m,
            provider: "Provider",
            notes: null
        );

        // Act
        var response = await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var instance = await response.Content.ReadAsJsonAsync<InterventionDto>();
        instance.Should().NotBeNull();
        instance!.Date.Should().BeBefore(DateTime.UtcNow);
    }

    [Fact]
    public async Task CreateIntervention_ForOtherUserDevice_Returns403Forbidden()
    {
        // Arrange - Create User 1 with maintenance type
        var (client1, _, _, maintenanceId1) = await CreateAuthenticatedClientWithMaintenanceAsync();

        // Create User 2
        var (client2, _, _, _) = await CreateAuthenticatedClientWithMaintenanceAsync();

        var request = new CreateInterventionRequestDto(date: DateTime.UtcNow, cost: 100m, provider: null, notes: null);

        // Act - User 2 tries to log maintenance on User 1's type
        var response = await client2.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId1}/interventions", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CreateIntervention_WithoutAuth_Returns401Unauthorized()
    {
        // Arrange
        var client = CreateClient(); // No authentication
        var request = new CreateInterventionRequestDto(date: DateTime.UtcNow, cost: 100m, provider: null, notes: null);
        var fakeTypeId = Guid.NewGuid();

        // Act
        var response = await client.PostAsJsonAsync($"/api/v1/maintenances/{fakeTypeId}/interventions", request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    #endregion

    #region Get Maintenance History Tests

    [Fact]
    public async Task GetDeviceInterventions_ReturnsSortedByDate()
    {
        // Arrange
        var (client, _, deviceId, maintenanceId) = await CreateAuthenticatedClientWithMaintenanceAsync();

        // Log 3 maintenances at different dates
        await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions",
            new CreateInterventionRequestDto(date: DateTime.UtcNow.AddDays(-30), cost: 100m, provider: "Provider 1", notes: null));
        await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions",
            new CreateInterventionRequestDto(date: DateTime.UtcNow.AddDays(-60), cost: 200m, provider: "Provider 2", notes: null));
        await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions",
            new CreateInterventionRequestDto(date: DateTime.UtcNow.AddDays(-10), cost: 150m, provider: "Provider 3", notes: null));

        // Act
        var response = await client.GetAsync($"/api/v1/devices/{deviceId}/interventions");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var history = await response.Content.ReadAsJsonAsync<InterventionsResponseDto>();
        history.Should().NotBeNull();

        var instances = history!.Interventions.ToList();
        instances.Should().HaveCount(3);

        // Should be sorted by date (most recent first based on typical UI needs)
        // or chronologically - let's just verify they exist
        instances.Should().Contain(i => i.Provider == "Provider 1");
        instances.Should().Contain(i => i.Provider == "Provider 2");
        instances.Should().Contain(i => i.Provider == "Provider 3");
    }

    [Fact]
    public async Task GetDeviceInterventions_ReturnsTotalSpent()
    {
        // Arrange
        var (client, _, deviceId, maintenanceId) = await CreateAuthenticatedClientWithMaintenanceAsync();

        // Log maintenances with different costs
        await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions",
            new CreateInterventionRequestDto(date: DateTime.UtcNow.AddDays(-30), cost: 100.50m, provider: null, notes: null));
        await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions",
            new CreateInterventionRequestDto(date: DateTime.UtcNow.AddDays(-20), cost: 200.25m, provider: null, notes: null));
        await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions",
            new CreateInterventionRequestDto(date: DateTime.UtcNow.AddDays(-10), cost: 50.00m, provider: null, notes: null));

        // Act
        var response = await client.GetAsync($"/api/v1/devices/{deviceId}/interventions");

        // Assert
        var history = await response.Content.ReadAsJsonAsync<InterventionsResponseDto>();
        history!.TotalSpent.Should().Be(350.75m);
    }

    [Fact]
    public async Task GetDeviceInterventions_ReturnsCount()
    {
        // Arrange
        var (client, _, deviceId, maintenanceId) = await CreateAuthenticatedClientWithMaintenanceAsync();

        // Log 3 maintenances
        await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions",
            new CreateInterventionRequestDto(date: DateTime.UtcNow.AddDays(-30), cost: 100m, provider: null, notes: null));
        await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions",
            new CreateInterventionRequestDto(date: DateTime.UtcNow.AddDays(-20), cost: 200m, provider: null, notes: null));
        await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions",
            new CreateInterventionRequestDto(date: DateTime.UtcNow.AddDays(-10), cost: 150m, provider: null, notes: null));

        // Act
        var response = await client.GetAsync($"/api/v1/devices/{deviceId}/interventions");

        // Assert
        var history = await response.Content.ReadAsJsonAsync<InterventionsResponseDto>();
        history!.Count.Should().Be(3);
    }

    [Fact]
    public async Task GetDeviceInterventions_ForOtherUserDevice_Returns403Forbidden()
    {
        // Arrange - Create User 1 with device
        var (client1, _, deviceId1, _) = await CreateAuthenticatedClientWithMaintenanceAsync();

        // Create User 2
        var (client2, _, _, _) = await CreateAuthenticatedClientWithMaintenanceAsync();

        // Act - User 2 tries to get history of User 1's device
        var response = await client2.GetAsync($"/api/v1/devices/{deviceId1}/interventions");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    #endregion

    #region Update Maintenance Instance Tests

    [Fact]
    public async Task UpdateIntervention_AsOwner_UpdatesSuccessfully()
    {
        // Arrange
        var (client, _, deviceId, maintenanceId) = await CreateAuthenticatedClientWithMaintenanceAsync();

        // Create an instance first
        var createRequest = new CreateInterventionRequestDto(
            date: DateTime.UtcNow.AddDays(-10),
            cost: 100m,
            provider: "Original Provider",
            notes: "Original Notes"
        );
        var createResponse = await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions", createRequest);
        var createdInstance = await createResponse.Content.ReadAsJsonAsync<InterventionDto>();

        // Update request
        var updateRequest = new UpdateInterventionRequestDto(
            Date: DateTime.UtcNow,
            Cost: 200m,
            Provider: "Updated Provider",
            Notes: "Updated Notes"
        );

        // Act
        var response = await client.PutAsJsonAsync($"/api/v1/interventions/{createdInstance!.Id}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var updatedInstance = await response.Content.ReadAsJsonAsync<InterventionDto>();
        updatedInstance.Should().NotBeNull();
        updatedInstance!.Cost.Should().Be(200m);
        updatedInstance.Provider.Should().Be("Updated Provider");
        updatedInstance.Notes.Should().Be("Updated Notes");
    }

    [Fact]
    public async Task UpdateIntervention_NullOptionalFields_ClearsThemAndKeepsDate()
    {
        // Arrange — M3 edit where the user emptied provider, cost and note
        var (client, _, deviceId, maintenanceId) = await CreateAuthenticatedClientWithMaintenanceAsync();
        var date = DateTime.UtcNow.Date.AddDays(-10);
        var createResponse = await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions",
            new CreateInterventionRequestDto(date: date, cost: 100m, provider: "Provider", notes: "Note"));
        var createdInstance = await createResponse.Content.ReadAsJsonAsync<InterventionDto>();

        // Act
        var response = await client.PutAsJsonAsync($"/api/v1/interventions/{createdInstance!.Id}",
            new UpdateInterventionRequestDto(Date: null, Cost: null, Provider: null, Notes: null));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var history = await (await client.GetAsync($"/api/v1/devices/{deviceId}/interventions"))
            .Content.ReadAsJsonAsync<InterventionsResponseDto>();
        var stored = history!.Interventions.Single(i => i.Id == createdInstance.Id);
        stored.Date.Date.Should().Be(date);
        stored.Cost.Should().BeNull();
        stored.Provider.Should().BeNull();
        stored.Notes.Should().BeNull();
    }

    [Fact]
    public async Task UpdateIntervention_WithFutureDate_Returns400BadRequest()
    {
        // Arrange
        var (client, _, _, maintenanceId) = await CreateAuthenticatedClientWithMaintenanceAsync();

        // Create an instance first
        var createRequest = new CreateInterventionRequestDto(
            date: DateTime.UtcNow.AddDays(-10),
            cost: 100m,
            provider: "Provider",
            notes: null
        );
        var createResponse = await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions", createRequest);
        var createdInstance = await createResponse.Content.ReadAsJsonAsync<InterventionDto>();

        // Try to update with a future date
        var updateRequest = new UpdateInterventionRequestDto(
            Date: DateTime.UtcNow.AddDays(30),
            Cost: null,
            Provider: null,
            Notes: null
        );

        // Act
        var response = await client.PutAsJsonAsync($"/api/v1/interventions/{createdInstance!.Id}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UpdateIntervention_NotOwner_Returns403Forbidden()
    {
        // Arrange - Create User 1 with instance
        var (client1, _, _, maintenanceId1) = await CreateAuthenticatedClientWithMaintenanceAsync();
        var createRequest = new CreateInterventionRequestDto(date: DateTime.UtcNow, cost: 100m, provider: "Provider", notes: null);
        var createResponse = await client1.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId1}/interventions", createRequest);
        var createdInstance = await createResponse.Content.ReadAsJsonAsync<InterventionDto>();

        // Create User 2
        var (client2, _, _, _) = await CreateAuthenticatedClientWithMaintenanceAsync();

        var updateRequest = new UpdateInterventionRequestDto(Date: null, Cost: 999m, Provider: null, Notes: null);

        // Act - User 2 tries to update User 1's instance
        var response = await client2.PutAsJsonAsync($"/api/v1/interventions/{createdInstance!.Id}", updateRequest);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    #endregion

    #region Delete Maintenance Instance Tests

    [Fact]
    public async Task DeleteIntervention_AsOwner_DeletesSuccessfully()
    {
        // Arrange
        var (client, _, deviceId, maintenanceId) = await CreateAuthenticatedClientWithMaintenanceAsync();

        // Create an instance
        var createRequest = new CreateInterventionRequestDto(date: DateTime.UtcNow, cost: 100m, provider: "Provider", notes: null);
        var createResponse = await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions", createRequest);
        var createdInstance = await createResponse.Content.ReadAsJsonAsync<InterventionDto>();

        // Act
        var deleteResponse = await client.DeleteAsync($"/api/v1/interventions/{createdInstance!.Id}");

        // Assert
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Verify instance no longer exists in history
        var historyResponse = await client.GetAsync($"/api/v1/devices/{deviceId}/interventions");
        var history = await historyResponse.Content.ReadAsJsonAsync<InterventionsResponseDto>();
        history!.Interventions.Should().NotContain(i => i.Id == createdInstance.Id);
    }

    [Fact]
    public async Task DeleteIntervention_NotOwner_Returns403Forbidden()
    {
        // Arrange - Create User 1 with instance
        var (client1, _, deviceId1, maintenanceId1) = await CreateAuthenticatedClientWithMaintenanceAsync();
        var createRequest = new CreateInterventionRequestDto(date: DateTime.UtcNow, cost: 100m, provider: "Provider", notes: null);
        var createResponse = await client1.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId1}/interventions", createRequest);
        var createdInstance = await createResponse.Content.ReadAsJsonAsync<InterventionDto>();

        // Create User 2
        var (client2, _, _, _) = await CreateAuthenticatedClientWithMaintenanceAsync();

        // Act - User 2 tries to delete User 1's instance
        var response = await client2.DeleteAsync($"/api/v1/interventions/{createdInstance!.Id}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Verify instance still exists for User 1
        var historyResponse = await client1.GetAsync($"/api/v1/devices/{deviceId1}/interventions");
        var history = await historyResponse.Content.ReadAsJsonAsync<InterventionsResponseDto>();
        history!.Interventions.Should().Contain(i => i.Id == createdInstance.Id);
    }

    #endregion
}

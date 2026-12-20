using FluentAssertions;
using HouseFlow.Application.DTOs;
using HouseFlow.Core.Entities;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Scores;

[Collection("Integration")]
public class ScoresTests
{
    private readonly IntegrationTestFixture _fixture;

    public ScoresTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    private HttpClient CreateClient() => _fixture.CreateApiClient();

    private async Task<(HttpClient client, Guid houseId)> CreateAuthenticatedClientWithHouseAsync()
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

        return (client, houseId);
    }

    private async Task<Guid> CreateDeviceAsync(HttpClient client, Guid houseId, string name = "Test Device")
    {
        var request = new CreateDeviceRequestDto(maintenance: null, name: name, type: "Chaudiere Gaz", brand: "Viessmann", model: "Vitodens", installDate: null);
        var response = await client.PostAsJsonAsync($"/api/v1/houses/{houseId}/devices", request);
        var device = await response.Content.ReadAsJsonAsync<DeviceDto>();
        return device!.Id;
    }

    private async Task<Guid> CreateMaintenanceAsync(HttpClient client, Guid deviceId, int intervalMonths = 12, DateOnly? lastInterventionDate = null)
    {
        var request = new CreateMaintenanceRequestDto($"Entretien {Guid.NewGuid().ToString("N")[..8]}", intervalMonths, lastInterventionDate);
        var response = await client.PostAsJsonAsync($"/api/v1/devices/{deviceId}/maintenances", request);
        var type = await response.Content.ReadAsJsonAsync<MaintenanceDto>();
        return type!.Id;
    }

    /// <summary>Last intervention date that makes a type of <paramref name="intervalMonths"/> months due in 10 days (« À faire »).</summary>
    private static DateOnly DueInTenDays(int intervalMonths) => Today.AddMonths(-intervalMonths).AddDays(10);

    private async Task CreateInterventionAsync(HttpClient client, Guid maintenanceId, DateOnly date)
    {
        var request = new CreateInterventionRequestDto(date: date, cost: 100m, provider: null, notes: null);
        await client.PostAsJsonAsync($"/api/v1/maintenances/{maintenanceId}/interventions", request);
    }

    #region House Score Tests

    [Fact]
    public async Task HouseScore_CalculatesFromDeviceScores()
    {
        // Arrange
        var (client, houseId) = await CreateAuthenticatedClientWithHouseAsync();

        // Create 2 devices
        var device1Id = await CreateDeviceAsync(client, houseId, "Device 1");
        var device2Id = await CreateDeviceAsync(client, houseId, "Device 2");

        // Device 1: 1 maintenance type, up to date (100%)
        var type1Id = await CreateMaintenanceAsync(client, device1Id, 12);
        await CreateInterventionAsync(client, type1Id, Today); // logged today = up_to_date

        // Device 2: 1 maintenance type, overdue (0%)
        var type2Id = await CreateMaintenanceAsync(client, device2Id, 1);
        await CreateInterventionAsync(client, type2Id, Today.AddDays(-60)); // 60 days ago with monthly = overdue

        // Act
        var response = await client.GetAsync($"/api/v1/houses/{houseId}");
        var houseDetail = await response.Content.ReadAsJsonAsync<HouseDetailDto>();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        houseDetail.Should().NotBeNull();
        // Device 1 = 100%, Device 2 = 0%, House = 50% (1 up_to_date out of 2 types)
        houseDetail!.Score.Should().Be(50);
    }

    [Fact]
    public async Task HouseScore_NoDevices_Returns100()
    {
        // Arrange
        var (client, houseId) = await CreateAuthenticatedClientWithHouseAsync();

        // Delete any auto-created devices (if any)
        var devicesResponse = await client.GetAsync($"/api/v1/houses/{houseId}");
        var houseDetail = await devicesResponse.Content.ReadAsJsonAsync<HouseDetailDto>();

        foreach (var device in houseDetail!.Devices)
        {
            await client.DeleteAsync($"/api/v1/devices/{device.Id}");
        }

        // Act
        var response = await client.GetAsync($"/api/v1/houses/{houseId}");
        var house = await response.Content.ReadAsJsonAsync<HouseDetailDto>();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        house!.Score.Should().Be(100);
        house.DevicesCount.Should().Be(0);
    }

    #endregion

    #region Device Score Tests

    [Fact]
    public async Task DeviceScore_AllMaintenanceUpToDate_Returns100()
    {
        // Arrange
        var (client, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var deviceId = await CreateDeviceAsync(client, houseId);

        // Create 2 maintenance types, both up to date
        var type1Id = await CreateMaintenanceAsync(client, deviceId, 12);
        var type2Id = await CreateMaintenanceAsync(client, deviceId, 6);

        // Log maintenance today for both
        await CreateInterventionAsync(client, type1Id, Today);
        await CreateInterventionAsync(client, type2Id, Today);

        // Act
        var response = await client.GetAsync($"/api/v1/devices/{deviceId}");
        var device = await response.Content.ReadAsJsonAsync<DeviceDetailDto>();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        device!.Score.Should().Be(100);
        device.Status.Should().Be("up_to_date");
    }

    [Fact]
    public async Task DeviceScore_WithOverdue_ReturnsLowerScore()
    {
        // Arrange
        var (client, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var deviceId = await CreateDeviceAsync(client, houseId);

        // Create 2 maintenance types
        var type1Id = await CreateMaintenanceAsync(client, deviceId, 12);
        var type2Id = await CreateMaintenanceAsync(client, deviceId, 1);

        // Type 1: up to date (logged today)
        await CreateInterventionAsync(client, type1Id, Today);

        // Type 2: overdue (logged 60 days ago with a 1-month interval)
        await CreateInterventionAsync(client, type2Id, Today.AddDays(-60));

        // Act
        var response = await client.GetAsync($"/api/v1/devices/{deviceId}");
        var device = await response.Content.ReadAsJsonAsync<DeviceDetailDto>();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        device!.Score.Should().Be(50); // 1 out of 2 up_to_date
        device.Status.Should().Be("overdue");
    }

    [Fact]
    public async Task DeviceScore_WithPending_ReturnsLowerScore()
    {
        // Arrange
        var (client, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var deviceId = await CreateDeviceAsync(client, houseId);

        // Create 2 maintenance types
        var type1Id = await CreateMaintenanceAsync(client, deviceId, 12);
        var type2Id = await CreateMaintenanceAsync(client, deviceId, 1);

        // Type 1: up to date (logged today)
        await CreateInterventionAsync(client, type1Id, Today);

        // Type 2: pending (logged 25 days ago with a 1-month interval - due in ~5 days)
        await CreateInterventionAsync(client, type2Id, Today.AddDays(-28));

        // Act
        var response = await client.GetAsync($"/api/v1/devices/{deviceId}");
        var device = await response.Content.ReadAsJsonAsync<DeviceDetailDto>();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        device!.Score.Should().Be(50); // 1 out of 2 up_to_date
        device.Status.Should().Be("pending");
    }

    [Fact]
    public async Task DeviceScore_NoMaintenances_Returns100()
    {
        // Arrange
        var (client, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var deviceId = await CreateDeviceAsync(client, houseId);

        // No maintenance types added

        // Act
        var response = await client.GetAsync($"/api/v1/devices/{deviceId}");
        var device = await response.Content.ReadAsJsonAsync<DeviceDetailDto>();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        device!.Score.Should().Be(100);
        device.Status.Should().Be("none"); // no maintenance type: neither up to date nor due
        device.MaintenancesCount.Should().Be(0);
    }

    #endregion

    [Fact]
    public async Task DeviceAndHouseScore_IgnoreToRenseignerTypes()
    {
        // Arrange
        var (client, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var deviceId = await CreateDeviceAsync(client, houseId);

        // Type 1: up to date (logged today). Type 2: a period but no record = « À renseigner »: no due date, counted nowhere.
        var type1Id = await CreateMaintenanceAsync(client, deviceId, 12);
        await CreateInterventionAsync(client, type1Id, Today);
        await CreateMaintenanceAsync(client, deviceId, 12);

        // Act
        var device = await (await client.GetAsync($"/api/v1/devices/{deviceId}")).Content.ReadAsJsonAsync<DeviceDetailDto>();
        var house = await (await client.GetAsync($"/api/v1/houses/{houseId}")).Content.ReadAsJsonAsync<HouseDetailDto>();

        // Assert: 1 out of 1 counted type is up to date (not 1 out of 2)
        device!.Score.Should().Be(100);
        device.Status.Should().Be("up_to_date");
        device.PendingCount.Should().Be(0);
        house!.Score.Should().Be(100);
        house.Status.Should().Be("up_to_date");
        house.MaintenancesCount.Should().Be(2, "every maintenance is counted; the fraction is up_to_date + pending + overdue");
    }

    #region Global Score Tests

    [Fact]
    public async Task GlobalScore_CalculatesFromAllHouses()
    {
        // Arrange
        var (client, houseId1) = await CreateAuthenticatedClientWithHouseAsync();

        // Create a second house
        var createHouseRequest = new CreateHouseRequestDto(colorKey: null, name: "Second House", address: null, zipCode: null, city: null);
        var createHouseResponse = await client.PostAsJsonAsync("/api/v1/houses", createHouseRequest);
        var secondHouse = await createHouseResponse.Content.ReadAsJsonAsync<HouseDto>();
        var houseId2 = secondHouse!.Id;

        // House 1: 1 device with 1 type, up to date (100%)
        var device1Id = await CreateDeviceAsync(client, houseId1);
        var type1Id = await CreateMaintenanceAsync(client, device1Id, 12);
        await CreateInterventionAsync(client, type1Id, Today);

        // House 2: 1 device with 1 type, overdue (0%)
        var device2Id = await CreateDeviceAsync(client, houseId2);
        var type2Id = await CreateMaintenanceAsync(client, device2Id, 1);
        await CreateInterventionAsync(client, type2Id, Today.AddDays(-60));

        // Act
        var response = await client.GetAsync("/api/v1/houses");
        var houses = await response.Content.ReadAsJsonAsync<HousesListResponseDto>();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        houses!.GlobalScore.Should().Be(50); // Average of 100% and 0%
    }

    [Fact]
    public async Task GlobalScore_NoHouses_Returns100()
    {
        // Arrange
        var client = CreateClient();
        var email = $"test-{Guid.NewGuid()}@example.com";
        var registerRequest = new RegisterRequestDto(firstName: "Test", lastName: "User", email: email, password: "Password123!", consentAccepted: true);

        var registerResponse = await client.PostAsJsonAsync("/api/v1/auth/register", registerRequest);
        var authResponse = await registerResponse.Content.ReadAsJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authResponse!.AccessToken);

        // Registration creates no house any more; delete any that might exist
        var housesResponse = await client.GetAsync("/api/v1/houses");
        var houses = await housesResponse.Content.ReadAsJsonAsync<HousesListResponseDto>();

        foreach (var house in houses!.Houses)
        {
            await client.DeleteAsync($"/api/v1/houses/{house.Id}");
        }

        // Act
        var response = await client.GetAsync("/api/v1/houses");
        var result = await response.Content.ReadAsJsonAsync<HousesListResponseDto>();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        result!.GlobalScore.Should().Be(100);
        result.Houses.Should().BeEmpty();
    }

    #endregion

    #region Count Tests

    [Fact]
    public async Task PendingCount_CountsCorrectly()
    {
        // Arrange
        var (client, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var deviceId = await CreateDeviceAsync(client, houseId);

        // Create 3 maintenance types
        var type1Id = await CreateMaintenanceAsync(client, deviceId, 12);
        var type2Id = await CreateMaintenanceAsync(client, deviceId, 1);
        // Type 3: pending too, created with a last intervention date that makes it due in 10 days
        // (a type without any record is « À renseigner »: no due date, never counted)
        var type3Id = await CreateMaintenanceAsync(client, deviceId, 12, DueInTenDays(12));

        // Type 1: up to date
        await CreateInterventionAsync(client, type1Id, Today);

        // Type 2: pending (due in ~3 days)
        await CreateInterventionAsync(client, type2Id, Today.AddDays(-28));

        // Act
        var response = await client.GetAsync($"/api/v1/devices/{deviceId}");
        var device = await response.Content.ReadAsJsonAsync<DeviceDetailDto>();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        // 2 pending (type2 + type3)
        device!.PendingCount.Should().Be(2);
    }

    [Fact]
    public async Task OverdueCount_CountsCorrectly()
    {
        // Arrange
        var (client, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var deviceId = await CreateDeviceAsync(client, houseId);

        // Create 3 maintenance types
        var type1Id = await CreateMaintenanceAsync(client, deviceId, 12);
        var type2Id = await CreateMaintenanceAsync(client, deviceId, 1);
        var type3Id = await CreateMaintenanceAsync(client, deviceId, 1);

        // Type 1: up to date
        await CreateInterventionAsync(client, type1Id, Today);

        // Type 2: overdue (60 days ago for monthly)
        await CreateInterventionAsync(client, type2Id, Today.AddDays(-60));

        // Type 3: overdue (45 days ago for monthly)
        await CreateInterventionAsync(client, type3Id, Today.AddDays(-45));

        // Act - Check house level for overdue count
        var response = await client.GetAsync($"/api/v1/houses/{houseId}");
        var house = await response.Content.ReadAsJsonAsync<HouseDetailDto>();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        house!.OverdueCount.Should().Be(2);
    }

    [Fact]
    public async Task House_PendingCount_AggregatesFromDevices()
    {
        // Arrange
        var (client, houseId) = await CreateAuthenticatedClientWithHouseAsync();

        // Create 2 devices
        var device1Id = await CreateDeviceAsync(client, houseId, "Device 1");
        var device2Id = await CreateDeviceAsync(client, houseId, "Device 2");

        // Device 1: 1 pending type
        var type1Id = await CreateMaintenanceAsync(client, device1Id, 1);
        await CreateInterventionAsync(client, type1Id, Today.AddDays(-28)); // pending

        // Device 2: 2 pending types (last intervention dates that make them due in 10 days)
        await CreateMaintenanceAsync(client, device2Id, 12, DueInTenDays(12));
        await CreateMaintenanceAsync(client, device2Id, 24, DueInTenDays(24));

        // Act
        var response = await client.GetAsync($"/api/v1/houses/{houseId}");
        var house = await response.Content.ReadAsJsonAsync<HouseDetailDto>();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        // 3 pending total (1 from device1 + 2 from device2)
        house!.PendingCount.Should().Be(3);
    }

    [Fact]
    public async Task House_OverdueCount_AggregatesFromDevices()
    {
        // Arrange
        var (client, houseId) = await CreateAuthenticatedClientWithHouseAsync();

        // Create 2 devices
        var device1Id = await CreateDeviceAsync(client, houseId, "Device 1");
        var device2Id = await CreateDeviceAsync(client, houseId, "Device 2");

        // Device 1: 1 overdue type
        var type1Id = await CreateMaintenanceAsync(client, device1Id, 1);
        await CreateInterventionAsync(client, type1Id, Today.AddDays(-60)); // overdue

        // Device 2: 2 overdue types
        var type2Id = await CreateMaintenanceAsync(client, device2Id, 1);
        var type3Id = await CreateMaintenanceAsync(client, device2Id, 1);
        await CreateInterventionAsync(client, type2Id, Today.AddDays(-45)); // overdue
        await CreateInterventionAsync(client, type3Id, Today.AddDays(-50)); // overdue

        // Act
        var response = await client.GetAsync($"/api/v1/houses/{houseId}");
        var house = await response.Content.ReadAsJsonAsync<HouseDetailDto>();

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        // 3 overdue total (1 from device1 + 2 from device2)
        house!.OverdueCount.Should().Be(3);
    }

    #endregion
}

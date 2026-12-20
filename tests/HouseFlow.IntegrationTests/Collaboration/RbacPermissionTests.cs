using FluentAssertions;
using HouseFlow.Application.DTOs;
using HouseFlow.Core.Entities;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Collaboration;

/// <summary>
/// Comprehensive RBAC tests: sets up an Owner house with 4 roles (Owner, CollaboratorRW, CollaboratorRO, Tenant)
/// and a device with maintenance, then validates every permission boundary.
/// </summary>
[Collection("Integration")]
public class RbacPermissionTests
{
    private readonly IntegrationTestFixture _fixture;

    public RbacPermissionTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    private HttpClient CreateClient() => _fixture.CreateApiClient();

    private async Task<(HttpClient client, string token)> RegisterUserAsync(string firstName, string lastName, string? email = null)
    {
        var client = CreateClient();
        email ??= $"test-{Guid.NewGuid()}@example.com";
        var registerRequest = new RegisterRequestDto(email: email, firstName: firstName, lastName: lastName, password: "Password123!", consentAccepted: true);

        var response = await client.PostAsJsonAsync("/api/v1/auth/register", registerRequest);
        response.EnsureSuccessStatusCode();

        var authResponse = await response.Content.ReadAsJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authResponse!.AccessToken);

        return (client, authResponse.AccessToken);
    }

    // Registration creates no house any more (onboarding P05 does): the owner creates it.
    private static Task<Guid> GetFirstHouseIdAsync(HttpClient client) => client.CreateHouseAsync();

    private async Task<HttpClient> InviteAndAcceptAsync(HttpClient ownerClient, Guid houseId, string role)
    {
        // Only the account holding the invitation email may accept it.
        var inviteeEmail = NewInviteeEmail();
        var createResponse = await ownerClient.PostAsJsonAsync(
            $"/api/v1/houses/{houseId}/invitations",
            new CreateInvitationRequestDto(email: inviteeEmail, role: role));
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created, $"Owner should be able to create {role} invitation");
        var invitation = await createResponse.Content.ReadAsJsonAsync<InvitationDto>();

        var (memberClient, _) = await RegisterUserAsync($"{role}First", $"{role}Last", inviteeEmail);
        var acceptResponse = await memberClient.PostAsync($"/api/v1/invitations/{invitation!.Token}/accept", null);
        acceptResponse.StatusCode.Should().Be(HttpStatusCode.OK, $"New user should be able to accept {role} invitation");

        return memberClient;
    }

    /// <summary>
    /// Helper: sets up a full house with Owner + device + maintenance + all 4 roles.
    /// Returns clients for each role and resource IDs.
    /// </summary>
    private async Task<TestHouseContext> SetupFullHouseAsync()
    {
        // 1. Register Owner
        var (ownerClient, _) = await RegisterUserAsync("Owner", "Boss");
        var houseId = await GetFirstHouseIdAsync(ownerClient);

        // 2. Create a device
        var deviceResponse = await ownerClient.PostAsJsonAsync(
            $"/api/v1/houses/{houseId}/devices",
            new CreateDeviceRequestDto(maintenance: null, name: "Chaudière Test", type: "Chaudière Gaz", brand: "Viessmann", model: "Vitodens 200", installDate: Today.AddYears(-2)));
        deviceResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var device = await deviceResponse.Content.ReadAsJsonAsync<DeviceDto>();

        // 3. Create a maintenance type
        var mtResponse = await ownerClient.PostAsJsonAsync(
            $"/api/v1/devices/{device!.Id}/maintenances",
            new CreateMaintenanceRequestDto("Entretien annuel", 12));
        mtResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var maintenance = await mtResponse.Content.ReadAsJsonAsync<MaintenanceDto>();

        // 4. Log a maintenance instance (with cost data)
        var logResponse = await ownerClient.PostAsJsonAsync(
            $"/api/v1/maintenances/{maintenance!.Id}/interventions",
            new CreateInterventionRequestDto(date: Today.AddMonths(-1), cost: 150.00m, provider: "TechniGaz", notes: "Entretien annuel effectué"));
        logResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var intervention = await logResponse.Content.ReadAsJsonAsync<InterventionDto>();

        // 5. Invite all roles
        var collabRWClient = await InviteAndAcceptAsync(ownerClient, houseId, "CollaboratorRW");
        var collabROClient = await InviteAndAcceptAsync(ownerClient, houseId, "CollaboratorRO");
        var tenantClient = await InviteAndAcceptAsync(ownerClient, houseId, "Tenant");

        return new TestHouseContext
        {
            HouseId = houseId,
            DeviceId = device.Id,
            MaintenanceId = maintenance.Id,
            InterventionId = intervention!.Id,
            OwnerClient = ownerClient,
            CollabRWClient = collabRWClient,
            CollabROClient = collabROClient,
            TenantClient = tenantClient
        };
    }

    private record TestHouseContext
    {
        public Guid HouseId { get; init; }
        public Guid DeviceId { get; init; }
        public Guid MaintenanceId { get; init; }
        public Guid InterventionId { get; init; }
        public required HttpClient OwnerClient { get; init; }
        public required HttpClient CollabRWClient { get; init; }
        public required HttpClient CollabROClient { get; init; }
        public required HttpClient TenantClient { get; init; }
    }

    // ========================================================================
    // HOUSE ACCESS
    // ========================================================================

    #region House Read Access (all roles can read)

    [Fact]
    public async Task House_AllRoles_CanViewHouseDetail()
    {
        var ctx = await SetupFullHouseAsync();

        foreach (var (client, role) in new[] {
            (ctx.OwnerClient, "Owner"),
            (ctx.CollabRWClient, "CollaboratorRW"),
            (ctx.CollabROClient, "CollaboratorRO"),
            (ctx.TenantClient, "Tenant") })
        {
            var response = await client.GetAsync($"/api/v1/houses/{ctx.HouseId}");
            response.StatusCode.Should().Be(HttpStatusCode.OK, $"{role} should be able to view house");

            var house = await response.Content.ReadAsJsonAsync<HouseDetailDto>();
            house!.UserRole.Should().Be(role, $"UserRole should be {role}");
        }
    }

    [Fact]
    public async Task House_AllRoles_SeeSharedHouseInList()
    {
        var ctx = await SetupFullHouseAsync();

        foreach (var (client, role) in new[] {
            (ctx.CollabRWClient, "CollaboratorRW"),
            (ctx.CollabROClient, "CollaboratorRO"),
            (ctx.TenantClient, "Tenant") })
        {
            var response = await client.GetAsync("/api/v1/houses");
            var houses = await response.Content.ReadAsJsonAsync<HousesListResponseDto>();
            houses!.Houses.Should().Contain(h => h.Id == ctx.HouseId, $"{role} should see shared house in list");

            var sharedHouse = houses.Houses.First(h => h.Id == ctx.HouseId);
            sharedHouse.UserRole.Should().Be(role);
        }
    }

    #endregion

    #region House Write Access (only Owner and CollaboratorRW)

    [Fact]
    public async Task House_Owner_CanUpdateHouse()
    {
        var ctx = await SetupFullHouseAsync();
        var updateRequest = new UpdateHouseRequestDto(colorKey: null, name: "Maison Modifiée", address: null, zipCode: null, city: null);
        var response = await ctx.OwnerClient.PutAsJsonAsync($"/api/v1/houses/{ctx.HouseId}", updateRequest);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task House_CollaboratorRW_CannotUpdateHouse()
    {
        var ctx = await SetupFullHouseAsync();
        var updateRequest = new UpdateHouseRequestDto(colorKey: null, name: "Tentative Hack", address: null, zipCode: null, city: null);
        var response = await ctx.CollabRWClient.PutAsJsonAsync($"/api/v1/houses/{ctx.HouseId}", updateRequest);
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task House_CollaboratorRO_CannotUpdateHouse()
    {
        var ctx = await SetupFullHouseAsync();
        var updateRequest = new UpdateHouseRequestDto(colorKey: null, name: "Tentative Hack", address: null, zipCode: null, city: null);
        var response = await ctx.CollabROClient.PutAsJsonAsync($"/api/v1/houses/{ctx.HouseId}", updateRequest);
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task House_Tenant_CannotUpdateHouse()
    {
        var ctx = await SetupFullHouseAsync();
        var updateRequest = new UpdateHouseRequestDto(colorKey: null, name: "Tentative Hack", address: null, zipCode: null, city: null);
        var response = await ctx.TenantClient.PutAsJsonAsync($"/api/v1/houses/{ctx.HouseId}", updateRequest);
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task House_OnlyOwner_CanDeleteHouse()
    {
        // Use a separate house for this destructive test
        var (ownerClient, _) = await RegisterUserAsync("DelOwner", "Test");
        var createResponse = await ownerClient.PostAsJsonAsync("/api/v1/houses",
            new CreateHouseRequestDto(colorKey: null, name: "Maison à Supprimer", address: null, zipCode: null, city: null));
        var house = await createResponse.Content.ReadAsJsonAsync<HouseDto>();

        var collabClient = await InviteAndAcceptAsync(ownerClient, house!.Id, "CollaboratorRW");

        // CollabRW cannot delete
        var deleteResponse = await collabClient.DeleteAsync($"/api/v1/houses/{house.Id}");
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Owner can delete
        var ownerDeleteResponse = await ownerClient.DeleteAsync($"/api/v1/houses/{house.Id}");
        ownerDeleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    #endregion

    // ========================================================================
    // DEVICE ACCESS
    // ========================================================================

    #region Device Read Access (all roles can read)

    [Fact]
    public async Task Device_AllRoles_CanViewDeviceDetail()
    {
        var ctx = await SetupFullHouseAsync();

        foreach (var (client, role) in new[] {
            (ctx.OwnerClient, "Owner"),
            (ctx.CollabRWClient, "CollaboratorRW"),
            (ctx.CollabROClient, "CollaboratorRO"),
            (ctx.TenantClient, "Tenant") })
        {
            var response = await client.GetAsync($"/api/v1/devices/{ctx.DeviceId}");
            response.StatusCode.Should().Be(HttpStatusCode.OK, $"{role} should be able to view device");
        }
    }

    [Fact]
    public async Task Device_AllRoles_CanListHouseDevices()
    {
        var ctx = await SetupFullHouseAsync();

        foreach (var (client, role) in new[] {
            (ctx.OwnerClient, "Owner"),
            (ctx.CollabRWClient, "CollaboratorRW"),
            (ctx.CollabROClient, "CollaboratorRO"),
            (ctx.TenantClient, "Tenant") })
        {
            var response = await client.GetAsync($"/api/v1/houses/{ctx.HouseId}");
            response.StatusCode.Should().Be(HttpStatusCode.OK, $"{role} should be able to list devices");
        }
    }

    #endregion

    #region Device Write Access (Owner + CollaboratorRW only)

    [Fact]
    public async Task Device_Owner_CanCreateDevice()
    {
        var ctx = await SetupFullHouseAsync();
        var response = await ctx.OwnerClient.PostAsJsonAsync(
            $"/api/v1/houses/{ctx.HouseId}/devices",
            new CreateDeviceRequestDto(maintenance: null, name: "Nouveau Device Owner", type: "Alarme", brand: null, model: null, installDate: null));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Device_CollaboratorRW_CanCreateDevice()
    {
        var ctx = await SetupFullHouseAsync();
        var response = await ctx.CollabRWClient.PostAsJsonAsync(
            $"/api/v1/houses/{ctx.HouseId}/devices",
            new CreateDeviceRequestDto(maintenance: null, name: "Nouveau Device CollabRW", type: "Alarme", brand: null, model: null, installDate: null));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Device_CollaboratorRO_CannotCreateDevice()
    {
        var ctx = await SetupFullHouseAsync();
        var response = await ctx.CollabROClient.PostAsJsonAsync(
            $"/api/v1/houses/{ctx.HouseId}/devices",
            new CreateDeviceRequestDto(maintenance: null, name: "Tentative RO", type: "Alarme", brand: null, model: null, installDate: null));
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Device_Tenant_CannotCreateDevice()
    {
        var ctx = await SetupFullHouseAsync();
        var response = await ctx.TenantClient.PostAsJsonAsync(
            $"/api/v1/houses/{ctx.HouseId}/devices",
            new CreateDeviceRequestDto(maintenance: null, name: "Tentative Tenant", type: "Alarme", brand: null, model: null, installDate: null));
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Device_CollaboratorRO_CannotDeleteDevice()
    {
        var ctx = await SetupFullHouseAsync();
        var response = await ctx.CollabROClient.DeleteAsync($"/api/v1/devices/{ctx.DeviceId}");
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Device_Tenant_CannotDeleteDevice()
    {
        var ctx = await SetupFullHouseAsync();
        var response = await ctx.TenantClient.DeleteAsync($"/api/v1/devices/{ctx.DeviceId}");
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    #endregion

    // ========================================================================
    // MAINTENANCE TYPE ACCESS
    // ========================================================================

    #region Maintenance Type (Owner + CollaboratorRW can create; RO and Tenant cannot)

    [Fact]
    public async Task Maintenance_Owner_CanCreate()
    {
        var ctx = await SetupFullHouseAsync();
        var response = await ctx.OwnerClient.PostAsJsonAsync(
            $"/api/v1/devices/{ctx.DeviceId}/maintenances",
            new CreateMaintenanceRequestDto("Ramonage Owner", 12));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Maintenance_CollaboratorRW_CanCreate()
    {
        var ctx = await SetupFullHouseAsync();
        var response = await ctx.CollabRWClient.PostAsJsonAsync(
            $"/api/v1/devices/{ctx.DeviceId}/maintenances",
            new CreateMaintenanceRequestDto("Ramonage CollabRW", 12));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Maintenance_CollaboratorRO_CannotCreate()
    {
        var ctx = await SetupFullHouseAsync();
        var response = await ctx.CollabROClient.PostAsJsonAsync(
            $"/api/v1/devices/{ctx.DeviceId}/maintenances",
            new CreateMaintenanceRequestDto("Tentative RO", 12));
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Maintenance_Tenant_CannotCreate()
    {
        var ctx = await SetupFullHouseAsync();
        var response = await ctx.TenantClient.PostAsJsonAsync(
            $"/api/v1/devices/{ctx.DeviceId}/maintenances",
            new CreateMaintenanceRequestDto("Tentative Tenant", 12));
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Maintenance_UpdateAndDelete_OnlyEditors()
    {
        var ctx = await SetupFullHouseAsync();
        var update = new UpdateMaintenanceRequestDto("Renamed", null, null);

        foreach (var (client, role) in new[] { (ctx.CollabROClient, "CollaboratorRO"), (ctx.TenantClient, "Tenant") })
        {
            (await client.PutAsJsonAsync($"/api/v1/maintenances/{ctx.MaintenanceId}", update))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden, $"{role} cannot edit a maintenance type (R5)");
            (await client.DeleteAsync($"/api/v1/maintenances/{ctx.MaintenanceId}"))
                .StatusCode.Should().Be(HttpStatusCode.Forbidden, $"{role} cannot delete a maintenance type (R5)");
        }

        (await ctx.CollabRWClient.PutAsJsonAsync($"/api/v1/maintenances/{ctx.MaintenanceId}", update))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await ctx.CollabRWClient.DeleteAsync($"/api/v1/maintenances/{ctx.MaintenanceId}"))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    #endregion

    // ========================================================================
    // MAINTENANCE LOG ACCESS
    // ========================================================================

    #region Log Maintenance (Owner + CollabRW always; Tenant only if canLogInterventions; RO never)

    [Fact]
    public async Task CreateIntervention_Owner_CanLog()
    {
        var ctx = await SetupFullHouseAsync();
        var response = await ctx.OwnerClient.PostAsJsonAsync(
            $"/api/v1/maintenances/{ctx.MaintenanceId}/interventions",
            new CreateInterventionRequestDto(date: Today, cost: 100m, provider: "TestProvider", notes: "By Owner"));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task CreateIntervention_CollaboratorRW_CanLog()
    {
        var ctx = await SetupFullHouseAsync();
        var response = await ctx.CollabRWClient.PostAsJsonAsync(
            $"/api/v1/maintenances/{ctx.MaintenanceId}/interventions",
            new CreateInterventionRequestDto(date: Today, cost: 100m, provider: "TestProvider", notes: "By CollabRW"));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task CreateIntervention_CollaboratorRO_CannotLog()
    {
        var ctx = await SetupFullHouseAsync();
        var response = await ctx.CollabROClient.PostAsJsonAsync(
            $"/api/v1/maintenances/{ctx.MaintenanceId}/interventions",
            new CreateInterventionRequestDto(date: Today, cost: 100m, provider: "TestProvider", notes: "By CollabRO"));
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CreateIntervention_Tenant_CanLogByDefault()
    {
        var ctx = await SetupFullHouseAsync();
        // Tenant has canLogInterventions=true by default
        var response = await ctx.TenantClient.PostAsJsonAsync(
            $"/api/v1/maintenances/{ctx.MaintenanceId}/interventions",
            new CreateInterventionRequestDto(date: Today, cost: 100m, provider: "TestProvider", notes: "By Tenant"));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task CreateIntervention_Tenant_CannotLogWhenDisabled()
    {
        var ctx = await SetupFullHouseAsync();

        // Owner disables canLogInterventions for tenant
        var membersResponse = await ctx.OwnerClient.GetAsync($"/api/v1/houses/{ctx.HouseId}/members");
        var members = await membersResponse.Content.ReadAsJsonAsync<HouseMemberDto[]>();
        var tenant = members!.First(m => m.Role == "Tenant");

        await ctx.OwnerClient.PutAsJsonAsync(
            $"/api/v1/members/{tenant.Id}/permissions",
            new UpdateMemberPermissionsRequestDto(false, null));

        // Tenant tries to log — should fail
        var response = await ctx.TenantClient.PostAsJsonAsync(
            $"/api/v1/maintenances/{ctx.MaintenanceId}/interventions",
            new CreateInterventionRequestDto(date: Today, cost: 100m, provider: "TestProvider", notes: "Blocked Tenant"));
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    #endregion

    #region Maintenance History Read Access

    [Fact]
    public async Task MaintenanceHistory_AllRoles_CanViewHistory()
    {
        var ctx = await SetupFullHouseAsync();

        foreach (var (client, role) in new[] {
            (ctx.OwnerClient, "Owner"),
            (ctx.CollabRWClient, "CollaboratorRW"),
            (ctx.CollabROClient, "CollaboratorRO"),
            (ctx.TenantClient, "Tenant") })
        {
            var response = await client.GetAsync($"/api/v1/devices/{ctx.DeviceId}/interventions");
            response.StatusCode.Should().Be(HttpStatusCode.OK, $"{role} should be able to view maintenance history");
        }
    }

    #endregion

    #region Maintenance records (R5: tenant may edit, not delete; RO neither)

    [Fact]
    public async Task MaintenanceRecord_Tenant_CanEditButNotDelete()
    {
        var ctx = await SetupFullHouseAsync();

        var edit = await ctx.TenantClient.PutAsJsonAsync(
            $"/api/v1/interventions/{ctx.InterventionId}",
            new UpdateInterventionRequestDto(null, null, null, "Edited by tenant"));
        edit.StatusCode.Should().Be(HttpStatusCode.OK);

        var delete = await ctx.TenantClient.DeleteAsync($"/api/v1/interventions/{ctx.InterventionId}");
        delete.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task MaintenanceRecord_TenantWithoutCostRight_EditKeepsCostAndProvider()
    {
        var ctx = await SetupFullHouseAsync();

        // The tenant (no canViewCosts by default) never sees cost / provider: sending null must not clear them.
        var edit = await ctx.TenantClient.PutAsJsonAsync(
            $"/api/v1/interventions/{ctx.InterventionId}",
            new UpdateInterventionRequestDto(null, null, null, "Edited by tenant"));
        edit.StatusCode.Should().Be(HttpStatusCode.OK);
        var returned = await edit.Content.ReadAsJsonAsync<InterventionDto>();
        returned!.Cost.Should().BeNull("the response must not leak costs to the tenant");
        returned.Provider.Should().BeNull();

        var history = await (await ctx.OwnerClient.GetAsync($"/api/v1/devices/{ctx.DeviceId}/interventions"))
            .Content.ReadAsJsonAsync<InterventionsResponseDto>();
        var stored = history!.Interventions.Single(i => i.Id == ctx.InterventionId);
        stored.Cost.Should().Be(150.00m);
        stored.Provider.Should().Be("TechniGaz");
        stored.Notes.Should().Be("Edited by tenant");
    }

    [Fact]
    public async Task MaintenanceRecord_TenantWithoutCostRight_CreateIgnoresCostAndProvider()
    {
        var ctx = await SetupFullHouseAsync();

        // Same rule as the edit: the tenant has no say on costs — sent anyway, they are neither
        // stored nor echoed back.
        var log = await ctx.TenantClient.PostAsJsonAsync(
            $"/api/v1/maintenances/{ctx.MaintenanceId}/interventions",
            new CreateInterventionRequestDto(date: Today, cost: 500m, provider: "TenantProv", notes: "Par le locataire"));
        log.StatusCode.Should().Be(HttpStatusCode.Created);
        var returned = await log.Content.ReadAsJsonAsync<InterventionDto>();
        returned!.Cost.Should().BeNull();
        returned.Provider.Should().BeNull();

        var history = await (await ctx.OwnerClient.GetAsync($"/api/v1/devices/{ctx.DeviceId}/interventions"))
            .Content.ReadAsJsonAsync<InterventionsResponseDto>();
        var stored = history!.Interventions.Single(i => i.Id == returned.Id);
        stored.Cost.Should().BeNull();
        stored.Provider.Should().BeNull();
        stored.Notes.Should().Be("Par le locataire");
    }

    [Fact]
    public async Task MaintenanceRecord_CreateAndEditResponses_CarryTheDateAsACalendarDay()
    {
        var ctx = await SetupFullHouseAsync();

        // Conventions: a calendar day travels as yyyy-MM-dd, with no time and no time zone, in every response.
        var log = await ctx.OwnerClient.PostAsJsonAsync(
            $"/api/v1/maintenances/{ctx.MaintenanceId}/interventions",
            new { date = "2026-01-15" });
        log.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = System.Text.Json.JsonDocument.Parse(await log.Content.ReadAsStringAsync()).RootElement;
        created.GetProperty("date").GetString().Should().Be("2026-01-15");

        var edit = await ctx.OwnerClient.PutAsJsonAsync(
            $"/api/v1/interventions/{created.GetProperty("id").GetString()}",
            new { date = "2026-01-10" });
        edit.StatusCode.Should().Be(HttpStatusCode.OK);
        System.Text.Json.JsonDocument.Parse(await edit.Content.ReadAsStringAsync()).RootElement
            .GetProperty("date").GetString().Should().Be("2026-01-10");
    }

    [Fact]
    public async Task Members_ListReportsEffectiveRights_ForEveryRole()
    {
        var ctx = await SetupFullHouseAsync();

        var members = await (await ctx.OwnerClient.GetAsync($"/api/v1/houses/{ctx.HouseId}/members"))
            .Content.ReadAsJsonAsync<List<HouseMemberDto>>();

        var byRole = members!.ToDictionary(m => m.Role);
        byRole["Owner"].CanViewCosts.Should().BeTrue();
        byRole["CollaboratorRW"].CanViewCosts.Should().BeTrue();
        byRole["CollaboratorRO"].CanViewCosts.Should().BeTrue();
        byRole["CollaboratorRO"].CanLogInterventions.Should().BeFalse("a read-only collaborator cannot log (R5)");
        byRole["Tenant"].CanViewCosts.Should().BeFalse("the tenant's own setting, off by default");
        byRole["Tenant"].CanLogInterventions.Should().BeTrue();
    }

    [Fact]
    public async Task MaintenanceRecord_CollaboratorRO_CannotEditNorDelete()
    {
        var ctx = await SetupFullHouseAsync();

        var edit = await ctx.CollabROClient.PutAsJsonAsync(
            $"/api/v1/interventions/{ctx.InterventionId}",
            new UpdateInterventionRequestDto(null, null, null, "Edited by RO"));
        edit.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var delete = await ctx.CollabROClient.DeleteAsync($"/api/v1/interventions/{ctx.InterventionId}");
        delete.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task MaintenanceRecord_CollaboratorRW_CanDelete()
    {
        var ctx = await SetupFullHouseAsync();

        var delete = await ctx.CollabRWClient.DeleteAsync($"/api/v1/interventions/{ctx.InterventionId}");
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task MaintenanceRecord_TenantWithLoggingRightOff_CannotEdit()
    {
        var ctx = await SetupFullHouseAsync();
        var members = await (await ctx.OwnerClient.GetAsync($"/api/v1/houses/{ctx.HouseId}/members")).Content.ReadAsJsonAsync<HouseMemberDto[]>();
        var tenant = members!.First(m => m.Role == "Tenant");
        (await ctx.OwnerClient.PutAsJsonAsync($"/api/v1/members/{tenant.Id}/permissions",
            new UpdateMemberPermissionsRequestDto(false, null))).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var edit = await ctx.TenantClient.PutAsJsonAsync(
            $"/api/v1/interventions/{ctx.InterventionId}",
            new UpdateInterventionRequestDto(null, null, null, "Edited without the right"));

        edit.StatusCode.Should().Be(HttpStatusCode.Forbidden, "editing a record follows the same right as logging one");
    }

    [Fact]
    public async Task MaintenanceRecord_Stranger_CannotEditNorDelete()
    {
        var ctx = await SetupFullHouseAsync();
        var (stranger, _) = await RegisterUserAsync("Stranger", "Danger");

        (await stranger.PutAsJsonAsync($"/api/v1/interventions/{ctx.InterventionId}",
            new UpdateInterventionRequestDto(null, null, null, "Hijack"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await stranger.DeleteAsync($"/api/v1/interventions/{ctx.InterventionId}"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    #endregion

    #region Capabilities exposed to the UI (R5)

    [Fact]
    public async Task Capabilities_MatchR5_OnHouseAndDeviceDetail()
    {
        var ctx = await SetupFullHouseAsync();

        var expected = new (HttpClient Client, string Role, CapabilitiesDto Caps)[]
        {
            (ctx.OwnerClient, "Owner", new CapabilitiesDto(true, true, true, true, true, true, true)),
            (ctx.CollabRWClient, "CollaboratorRW", new CapabilitiesDto(true, true, true, false, false, true, true)),
            (ctx.CollabROClient, "CollaboratorRO", new CapabilitiesDto(false, false, false, false, false, false, true)),
            (ctx.TenantClient, "Tenant", new CapabilitiesDto(true, false, false, false, false, false, false)),
        };

        foreach (var (client, role, caps) in expected)
        {
            var house = await (await client.GetAsync($"/api/v1/houses/{ctx.HouseId}")).Content.ReadAsJsonAsync<HouseDetailDto>();
            house!.UserRole.Should().Be(role);
            house.Capabilities.Should().Be(caps, $"house capabilities of {role}");

            var device = await (await client.GetAsync($"/api/v1/devices/{ctx.DeviceId}")).Content.ReadAsJsonAsync<DeviceDetailDto>();
            device!.UserRole.Should().Be(role);
            device.HouseName.Should().NotBeNullOrEmpty();
            device.Capabilities.Should().Be(caps, $"device capabilities of {role}");
        }
    }

    [Fact]
    public async Task Dashboard_TaskCanLogInterventions_FollowsRole()
    {
        var ctx = await SetupFullHouseAsync();
        // Make the task due so it is listed: last done two years ago, a 12-month type is overdue.
        var device = await (await ctx.OwnerClient.PostAsJsonAsync($"/api/v1/houses/{ctx.HouseId}/devices",
            new CreateDeviceRequestDto(maintenance: new DeviceMaintenanceRequestDto(
                intervalMonths: 12, scheduleMode: null, anchorDay: null, anchorMonth: null, anchorYear: null,
                lastInterventionDate: Today.AddYears(-2),
                notes: null, name: "Ramonage"),
                name: "Poêle", type: "Poêle à Bois", brand: null, model: null, installDate: null)))
            .Content.ReadAsJsonAsync<DeviceDto>();

        foreach (var (client, canLog) in new[] { (ctx.OwnerClient, true), (ctx.CollabRWClient, true), (ctx.CollabROClient, false), (ctx.TenantClient, true) })
        {
            var dashboard = await (await client.GetAsync("/api/v1/dashboard")).Content.ReadAsJsonAsync<DashboardDto>();
            dashboard!.Tasks.Should().Contain(t => t.DeviceId == device!.Id && t.CanLogInterventions == canLog);
        }
    }

    [Fact]
    public async Task Dashboard_ToFill_FollowsRole_AndIsInvisibleToOtherUsers()
    {
        var ctx = await SetupFullHouseAsync();
        var clients = new[] { (ctx.OwnerClient, true), (ctx.CollabRWClient, true), (ctx.CollabROClient, false), (ctx.TenantClient, true) };
        // The house set-up may already hold tasks: the « À renseigner » one only adds itself to the total.
        var totalsBefore = new List<int>();
        foreach (var (client, _) in clients)
            totalsBefore.Add((await (await client.GetAsync("/api/v1/dashboard")).Content.ReadAsJsonAsync<DashboardDto>())!.TotalCount);
        var device = await (await ctx.OwnerClient.PostAsJsonAsync($"/api/v1/houses/{ctx.HouseId}/devices",
            new CreateDeviceRequestDto(maintenance: new DeviceMaintenanceRequestDto(
                intervalMonths: 12, scheduleMode: null, anchorDay: null, anchorMonth: null, anchorYear: null,
                lastInterventionDate: null,
                notes: null, name: "Ramonage"),
                name: "Poêle", type: "Poêle à Bois", brand: null, model: null, installDate: null)))
            .Content.ReadAsJsonAsync<DeviceDto>();

        for (var i = 0; i < clients.Length; i++)
        {
            var (client, canLog) = clients[i];
            var dashboard = await (await client.GetAsync("/api/v1/dashboard")).Content.ReadAsJsonAsync<DashboardDto>();
            var row = dashboard!.ToFill.Single(t => t.DeviceId == device!.Id);
            row.NextDueDate.Should().BeNull();
            row.Status.Should().Be("to_fill");
            row.CanLogInterventions.Should().Be(canLog);
            dashboard.Tasks.Should().NotContain(t => t.DeviceId == device.Id);
            dashboard.TotalCount.Should().Be(totalsBefore[i] + 1, "the total counts the « À renseigner » one, no status counter moves");
        }

        var (stranger, _) = await RegisterUserAsync("Eve", "Stranger");
        (await (await stranger.GetAsync("/api/v1/dashboard")).Content.ReadAsJsonAsync<DashboardDto>())!.ToFill.Should().BeEmpty();
    }

    [Fact]
    public async Task Dashboard_TaskCapabilities_FollowRoleAndTenantCostRight()
    {
        var ctx = await SetupFullHouseAsync();
        var device = await (await ctx.OwnerClient.PostAsJsonAsync($"/api/v1/houses/{ctx.HouseId}/devices",
            new CreateDeviceRequestDto(maintenance: new DeviceMaintenanceRequestDto(
                intervalMonths: 12, scheduleMode: null, anchorDay: null, anchorMonth: null, anchorYear: null,
                lastInterventionDate: Today.AddYears(-2),
                notes: null, name: "Ramonage"),
                name: "Poêle", type: "Poêle à Bois", brand: null, model: null, installDate: null)))
            .Content.ReadAsJsonAsync<DeviceDto>();

        async Task<CapabilitiesDto> TaskCapsAsync(HttpClient client)
        {
            var dashboard = await (await client.GetAsync("/api/v1/dashboard")).Content.ReadAsJsonAsync<DashboardDto>();
            return dashboard!.Tasks.Single(t => t.DeviceId == device!.Id).Capabilities!;
        }

        (await TaskCapsAsync(ctx.OwnerClient)).Should().Be(new CapabilitiesDto(true, true, true, true, true, true, true));
        (await TaskCapsAsync(ctx.CollabRWClient)).Should().Be(new CapabilitiesDto(true, true, true, false, false, true, true));
        (await TaskCapsAsync(ctx.CollabROClient)).Should().Be(new CapabilitiesDto(false, false, false, false, false, false, true));
        (await TaskCapsAsync(ctx.TenantClient)).CanViewCosts.Should().BeFalse();

        // The owner grants the cost right to the tenant: the dashboard follows.
        var members = await (await ctx.OwnerClient.GetAsync($"/api/v1/houses/{ctx.HouseId}/members"))
            .Content.ReadAsJsonAsync<HouseMemberDto[]>();
        var tenant = members!.First(m => m.Role == "Tenant");
        (await ctx.OwnerClient.PutAsJsonAsync($"/api/v1/members/{tenant.Id}/permissions",
            new UpdateMemberPermissionsRequestDto(null, true))).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var tenantCaps = await TaskCapsAsync(ctx.TenantClient);
        tenantCaps.Should().Be(new CapabilitiesDto(true, false, false, false, false, false, true));
    }

    #endregion

    // ========================================================================
    // INVITATION PERMISSIONS
    // ========================================================================

    #region Invitation Creation (Owner can invite all; CollabRW only Tenant; others cannot)

    [Fact]
    public async Task Invitation_Owner_CanInviteAllRoles()
    {
        var ctx = await SetupFullHouseAsync();

        foreach (var role in new[] { "CollaboratorRW", "CollaboratorRO", "Tenant" })
        {
            var response = await ctx.OwnerClient.PostAsJsonAsync(
                $"/api/v1/houses/{ctx.HouseId}/invitations",
                new CreateInvitationRequestDto(email: NewInviteeEmail(), role: role));
            response.StatusCode.Should().Be(HttpStatusCode.Created, $"Owner should invite {role}");
        }
    }

    [Fact]
    public async Task Invitation_CollaboratorRW_CanInviteTenant()
    {
        // R5: a RW collaborator may invite a tenant (and only a tenant).
        var ctx = await SetupFullHouseAsync();

        var response = await ctx.CollabRWClient.PostAsJsonAsync(
            $"/api/v1/houses/{ctx.HouseId}/invitations",
            new CreateInvitationRequestDto(email: NewInviteeEmail(), role: "Tenant"));
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        (await response.Content.ReadAsJsonAsync<InvitationDto>())!.Role.Should().Be("Tenant");
    }

    [Fact]
    public async Task Invitation_CollaboratorRW_CannotInviteCollaborators()
    {
        var ctx = await SetupFullHouseAsync();

        foreach (var role in new[] { "CollaboratorRW", "CollaboratorRO" })
        {
            var response = await ctx.CollabRWClient.PostAsJsonAsync(
                $"/api/v1/houses/{ctx.HouseId}/invitations",
                new CreateInvitationRequestDto(email: NewInviteeEmail(), role: role));
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden, $"RW must not invite {role}");
            (await response.ReadErrorCodeAsync()).Should().Be("forbidden");
        }
    }

    [Fact]
    public async Task Invitation_ListInvitations_OwnerSeesAll_RWSeesTenantOnly_OthersForbidden()
    {
        var ctx = await SetupFullHouseAsync();
        (await ctx.OwnerClient.PostAsJsonAsync($"/api/v1/houses/{ctx.HouseId}/invitations",
            new CreateInvitationRequestDto(email: NewInviteeEmail(), role: "CollaboratorRO"))).EnsureSuccessStatusCode();
        (await ctx.OwnerClient.PostAsJsonAsync($"/api/v1/houses/{ctx.HouseId}/invitations",
            new CreateInvitationRequestDto(email: NewInviteeEmail(), role: "Tenant"))).EnsureSuccessStatusCode();

        var ownerList = await (await ctx.OwnerClient.GetAsync($"/api/v1/houses/{ctx.HouseId}/invitations"))
            .Content.ReadAsJsonAsync<InvitationDto[]>();
        ownerList!.Select(i => i.Role).Should().BeEquivalentTo(new[] { "CollaboratorRO", "Tenant" });

        var rwResponse = await ctx.CollabRWClient.GetAsync($"/api/v1/houses/{ctx.HouseId}/invitations");
        rwResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        (await rwResponse.Content.ReadAsJsonAsync<InvitationDto[]>())!.Select(i => i.Role)
            .Should().Equal("Tenant");

        foreach (var client in new[] { ctx.CollabROClient, ctx.TenantClient })
        {
            (await client.GetAsync($"/api/v1/houses/{ctx.HouseId}/invitations")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }
    }

    [Fact]
    public async Task Invitation_CollaboratorRO_CannotInvite()
    {
        var ctx = await SetupFullHouseAsync();
        var response = await ctx.CollabROClient.PostAsJsonAsync(
            $"/api/v1/houses/{ctx.HouseId}/invitations",
            new CreateInvitationRequestDto(email: NewInviteeEmail(), role: "Tenant"));
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Invitation_Tenant_CannotInvite()
    {
        var ctx = await SetupFullHouseAsync();
        var response = await ctx.TenantClient.PostAsJsonAsync(
            $"/api/v1/houses/{ctx.HouseId}/invitations",
            new CreateInvitationRequestDto(email: NewInviteeEmail(), role: "Tenant"));
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Invitation_CannotInviteOwnerRole()
    {
        var ctx = await SetupFullHouseAsync();
        var response = await ctx.OwnerClient.PostAsJsonAsync(
            $"/api/v1/houses/{ctx.HouseId}/invitations",
            new CreateInvitationRequestDto(email: NewInviteeEmail(), role: "Owner"));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    #endregion

    // ========================================================================
    // MEMBER MANAGEMENT
    // ========================================================================

    #region Member Management (only Owner can update roles, remove members)

    [Fact]
    public async Task MemberRole_OnlyOwner_CanChangeRoles()
    {
        var ctx = await SetupFullHouseAsync();

        // Get CollabRW member ID
        var membersResponse = await ctx.OwnerClient.GetAsync($"/api/v1/houses/{ctx.HouseId}/members");
        var members = await membersResponse.Content.ReadAsJsonAsync<HouseMemberDto[]>();
        var collabRW = members!.First(m => m.Role == "CollaboratorRW");

        // Owner can change role
        var ownerResponse = await ctx.OwnerClient.PutAsJsonAsync(
            $"/api/v1/members/{collabRW.Id}/role",
            new UpdateMemberRoleRequestDto("CollaboratorRO"));
        ownerResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task MemberRole_CollaboratorRW_CannotChangeRoles()
    {
        var ctx = await SetupFullHouseAsync();

        var membersResponse = await ctx.OwnerClient.GetAsync($"/api/v1/houses/{ctx.HouseId}/members");
        var members = await membersResponse.Content.ReadAsJsonAsync<HouseMemberDto[]>();
        var tenant = members!.First(m => m.Role == "Tenant");

        var response = await ctx.CollabRWClient.PutAsJsonAsync(
            $"/api/v1/members/{tenant.Id}/role",
            new UpdateMemberRoleRequestDto("CollaboratorRO"));
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RemoveMember_OnlyOwner_CanRemove()
    {
        var ctx = await SetupFullHouseAsync();

        var membersResponse = await ctx.OwnerClient.GetAsync($"/api/v1/houses/{ctx.HouseId}/members");
        var members = await membersResponse.Content.ReadAsJsonAsync<HouseMemberDto[]>();
        var collabRO = members!.First(m => m.Role == "CollaboratorRO");

        // CollabRW tries to remove CollabRO — should fail
        var rwResponse = await ctx.CollabRWClient.DeleteAsync($"/api/v1/members/{collabRO.Id}");
        rwResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Owner removes CollabRO — should succeed
        var ownerResponse = await ctx.OwnerClient.DeleteAsync($"/api/v1/members/{collabRO.Id}");
        ownerResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    #endregion

    // ========================================================================
    // CROSS-USER ISOLATION
    // ========================================================================

    #region Cross-User Isolation (stranger cannot access house/devices)

    [Fact]
    public async Task Isolation_StrangerUser_CannotAccessHouse()
    {
        var ctx = await SetupFullHouseAsync();
        var (strangerClient, _) = await RegisterUserAsync("Stranger", "Danger");

        var response = await strangerClient.GetAsync($"/api/v1/houses/{ctx.HouseId}");
        // Same convention across the API: 404 = unknown id, 403 = exists but not accessible.
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Isolation_StrangerUser_CannotAccessDevice()
    {
        var ctx = await SetupFullHouseAsync();
        var (strangerClient, _) = await RegisterUserAsync("Stranger", "Danger");

        var response = await strangerClient.GetAsync($"/api/v1/devices/{ctx.DeviceId}");
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Isolation_StrangerUser_CannotCreateInvitation()
    {
        var ctx = await SetupFullHouseAsync();
        var (strangerClient, _) = await RegisterUserAsync("Stranger", "Hacker");

        var response = await strangerClient.PostAsJsonAsync(
            $"/api/v1/houses/{ctx.HouseId}/invitations",
            new CreateInvitationRequestDto(email: NewInviteeEmail(), role: "CollaboratorRW"));
        response.StatusCode.Should().BeOneOf(HttpStatusCode.Forbidden, HttpStatusCode.NotFound);
    }

    #endregion

    #region Maintenance memo (#416)

    [Fact]
    public async Task MaintenanceMemo_OwnerAndRwCanWrite_ReadOnlyAndTenantCannot_EveryRoleReadsIt()
    {
        var ctx = await SetupFullHouseAsync();
        var url = $"/api/v1/maintenances/{ctx.MaintenanceId}";
        UpdateMaintenanceRequestDto Memo(string notes) => new(Name: null, Notes: notes);

        (await ctx.OwnerClient.PutAsJsonAsync(url, Memo("Acheter un filtre"))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await ctx.CollabRWClient.PutAsJsonAsync(url, Memo("Acheter deux filtres"))).StatusCode.Should().Be(HttpStatusCode.OK);

        // Same rights as the maintenance itself: the reader and the tenant get a 403 and the memo is left untouched.
        (await ctx.CollabROClient.PutAsJsonAsync(url, Memo("Pirate"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ctx.TenantClient.PutAsJsonAsync(url, Memo("Pirate"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        foreach (var client in new[] { ctx.OwnerClient, ctx.CollabRWClient, ctx.CollabROClient, ctx.TenantClient })
        {
            var detail = await (await client.GetAsync($"/api/v1/devices/{ctx.DeviceId}")).Content.ReadAsJsonAsync<DeviceDetailDto>();
            detail!.Maintenances.Single(t => t.Id == ctx.MaintenanceId).Notes.Should().Be("Acheter deux filtres");

            var dashboard = await (await client.GetAsync("/api/v1/dashboard")).Content.ReadAsJsonAsync<DashboardDto>();
            dashboard!.NextTask.Should().NotBeNull();
            dashboard.NextTask!.Notes.Should().Be("Acheter deux filtres");
        }
    }

    #endregion
}

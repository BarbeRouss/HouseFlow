using FluentAssertions;
using HouseFlow.Application.DTOs;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using static HouseFlow.IntegrationTests.TestHelpers;

namespace HouseFlow.IntegrationTests.Collaboration;

[Collection("Integration")]
public class MemberTests
{
    private readonly IntegrationTestFixture _fixture;

    public MemberTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    private HttpClient CreateClient() => _fixture.CreateApiClient();

    private async Task<(HttpClient client, Guid houseId)> CreateAuthenticatedClientWithHouseAsync()
    {
        var client = CreateClient();
        var email = $"test-{Guid.NewGuid()}@example.com";
        var registerRequest = new RegisterRequestDto(firstName: "Owner", lastName: "User", email: email, password: "Password123!", consentAccepted: true);

        var response = await client.PostAsJsonAsync("/api/v1/auth/register", registerRequest);
        response.EnsureSuccessStatusCode();

        var authResponse = await response.Content.ReadAsJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authResponse!.AccessToken);

        var houseId = await client.CreateHouseAsync();

        return (client, houseId);
    }

    private async Task<HttpClient> CreateAuthenticatedClientAsync(string? email = null)
    {
        var client = CreateClient();
        email ??= $"test-{Guid.NewGuid()}@example.com";
        var registerRequest = new RegisterRequestDto(firstName: "Member", lastName: "User", email: email, password: "Password123!", consentAccepted: true);

        var response = await client.PostAsJsonAsync("/api/v1/auth/register", registerRequest);
        response.EnsureSuccessStatusCode();

        var authResponse = await response.Content.ReadAsJsonAsync<AuthResponseDto>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authResponse!.AccessToken);

        return client;
    }

    private async Task<(HttpClient memberClient, Guid memberId)> AddMemberToHouseAsync(
        HttpClient ownerClient, Guid houseId, string role)
    {
        // Owner creates invitation
        var inviteeEmail = NewInviteeEmail();
        var createRequest = new CreateInvitationRequestDto(email: inviteeEmail, role: role);
        var createResponse = await ownerClient.PostAsJsonAsync($"/api/v1/houses/{houseId}/invitations", createRequest);
        var invitation = await createResponse.Content.ReadAsJsonAsync<InvitationDto>();

        // The invitee (the account holding the invitation email) accepts
        var memberClient = await CreateAuthenticatedClientAsync(inviteeEmail);
        (await memberClient.PostAsync($"/api/v1/invitations/{invitation!.Token}/accept", null)).EnsureSuccessStatusCode();

        // Get the member ID
        var membersResponse = await ownerClient.GetAsync($"/api/v1/houses/{houseId}/members");
        var members = await membersResponse.Content.ReadAsJsonAsync<HouseMemberDto[]>();
        var member = members!.First(m => m.Role == role);

        return (memberClient, member.Id);
    }

    #region Get House Members Tests

    [Fact]
    public async Task GetHouseMembers_AsOwner_ReturnsMembers()
    {
        var (ownerClient, houseId) = await CreateAuthenticatedClientWithHouseAsync();

        var response = await ownerClient.GetAsync($"/api/v1/houses/{houseId}/members");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var members = await response.Content.ReadAsJsonAsync<HouseMemberDto[]>();
        members.Should().NotBeNull();
        members!.Should().HaveCount(1); // Just the owner
        members[0].Role.Should().Be("Owner");
    }

    [Fact]
    public async Task GetHouseMembers_AfterInvitation_IncludesNewMember()
    {
        var (ownerClient, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        await AddMemberToHouseAsync(ownerClient, houseId, "CollaboratorRW");

        var response = await ownerClient.GetAsync($"/api/v1/houses/{houseId}/members");
        var members = await response.Content.ReadAsJsonAsync<HouseMemberDto[]>();

        members.Should().HaveCount(2);
        members.Should().Contain(m => m.Role == "Owner");
        members.Should().Contain(m => m.Role == "CollaboratorRW");
    }

    #endregion

    #region Update Member Role Tests

    [Fact]
    public async Task UpdateMemberRole_AsOwner_ChangesRole()
    {
        var (ownerClient, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var (_, memberId) = await AddMemberToHouseAsync(ownerClient, houseId, "CollaboratorRW");

        var updateRequest = new UpdateMemberRoleRequestDto("Tenant");
        var response = await ownerClient.PutAsJsonAsync($"/api/v1/members/{memberId}/role", updateRequest);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = await response.Content.ReadAsJsonAsync<HouseMemberDto>();
        updated!.Role.Should().Be("Tenant");
    }

    [Fact]
    public async Task UpdateMemberRole_ToOwner_Returns400()
    {
        var (ownerClient, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var (_, memberId) = await AddMemberToHouseAsync(ownerClient, houseId, "CollaboratorRW");

        var updateRequest = new UpdateMemberRoleRequestDto("Owner");
        var response = await ownerClient.PutAsJsonAsync($"/api/v1/members/{memberId}/role", updateRequest);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("7")]
    [InlineData("42")]
    [InlineData("NotARole")]
    public async Task UpdateMemberRole_UnknownRole_Returns400AndKeepsRole(string role)
    {
        var (ownerClient, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var (_, memberId) = await AddMemberToHouseAsync(ownerClient, houseId, "CollaboratorRW");

        var response = await ownerClient.PutAsJsonAsync($"/api/v1/members/{memberId}/role", new UpdateMemberRoleRequestDto(role));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, "a numeric string parses as an undefined HouseRole");
        var members = await (await ownerClient.GetAsync($"/api/v1/houses/{houseId}/members")).Content.ReadAsJsonAsync<HouseMemberDto[]>();
        members!.Single(m => m.Id == memberId).Role.Should().Be("CollaboratorRW");
    }

    [Fact]
    public async Task UpdateMemberRole_UnknownMember_Returns404WithCode()
    {
        var (ownerClient, _) = await CreateAuthenticatedClientWithHouseAsync();

        var response = await ownerClient.PutAsJsonAsync($"/api/v1/members/{Guid.NewGuid()}/role", new UpdateMemberRoleRequestDto("Tenant"));

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.ReadErrorCodeAsync()).Should().Be("not_found", "bare NotFound() results carry the contract code too");
    }

    [Fact]
    public async Task GetHouseMembers_UnknownHouse_Returns404_ExistingHouseNotMember_Returns403()
    {
        var (_, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var stranger = await CreateAuthenticatedClientAsync();

        var unknown = await stranger.GetAsync($"/api/v1/houses/{Guid.NewGuid()}/members");
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await unknown.ReadErrorCodeAsync()).Should().Be("not_found");

        var forbidden = await stranger.GetAsync($"/api/v1/houses/{houseId}/members");
        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await forbidden.ReadErrorCodeAsync()).Should().Be("forbidden");
    }

    #endregion

    #region Update Member Permissions Tests

    [Fact]
    public async Task UpdateMemberPermissions_TenantCanLogInterventions_Toggles()
    {
        var (ownerClient, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var (_, memberId) = await AddMemberToHouseAsync(ownerClient, houseId, "Tenant");

        // Disable canLogInterventions
        var updateRequest = new UpdateMemberPermissionsRequestDto(false, null);
        var response = await ownerClient.PutAsJsonAsync($"/api/v1/members/{memberId}/permissions", updateRequest);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Verify
        var membersResponse = await ownerClient.GetAsync($"/api/v1/houses/{houseId}/members");
        var members = await membersResponse.Content.ReadAsJsonAsync<HouseMemberDto[]>();
        var tenant = members!.First(m => m.Role == "Tenant");
        tenant.CanLogInterventions.Should().BeFalse();
    }

    #endregion

    #region Remove Member Tests

    [Fact]
    public async Task RemoveMember_AsOwner_RemovesMember()
    {
        var (ownerClient, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var (_, memberId) = await AddMemberToHouseAsync(ownerClient, houseId, "CollaboratorRW");

        var response = await ownerClient.DeleteAsync($"/api/v1/members/{memberId}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Verify member is gone
        var membersResponse = await ownerClient.GetAsync($"/api/v1/houses/{houseId}/members");
        var members = await membersResponse.Content.ReadAsJsonAsync<HouseMemberDto[]>();
        members.Should().HaveCount(1); // Only owner remains
    }

    [Fact]
    public async Task RemoveMember_NonOwner_Returns403()
    {
        var (ownerClient, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var (memberClient, _) = await AddMemberToHouseAsync(ownerClient, houseId, "CollaboratorRW");

        // Add another member
        var (_, member2Id) = await AddMemberToHouseAsync(ownerClient, houseId, "Tenant");

        // CollaboratorRW tries to remove Tenant — should fail (only owner can)
        var response = await memberClient.DeleteAsync($"/api/v1/members/{member2Id}");

        // CollaboratorRW should not be allowed to remove members
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    #endregion

    #region Get All Collaborators Tests

    [Fact]
    public async Task GetAllCollaborators_ReturnsOwnedHousesWithMembers()
    {
        var (ownerClient, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        await AddMemberToHouseAsync(ownerClient, houseId, "CollaboratorRW");

        var response = await ownerClient.GetAsync("/api/v1/collaborators");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadAsJsonAsync<AllCollaboratorsResponseDto>();
        result.Should().NotBeNull();
        result!.Houses.Should().NotBeEmpty();

        var houseCollaborators = result.Houses.FirstOrDefault(h => h.HouseId == houseId);
        houseCollaborators.Should().NotBeNull("the owned house should appear in collaborators list");
        houseCollaborators!.Members.Should().HaveCountGreaterThanOrEqualTo(1);
    }

    [Fact]
    public async Task GetAllCollaborators_UserOwningNoHouse_ReturnsEmptyHouses()
    {
        // P14 refuses the page (403) on this very answer: 200 + no house, never the members of a house shared with the caller.
        var (ownerClient, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var (memberClient, _) = await AddMemberToHouseAsync(ownerClient, houseId, "CollaboratorRW");
        var pendingEmail = NewInviteeEmail();
        (await ownerClient.PostAsJsonAsync($"/api/v1/houses/{houseId}/invitations",
            new CreateInvitationRequestDto(email: pendingEmail, role: "Tenant"))).EnsureSuccessStatusCode();

        var asMember = await memberClient.GetAsync("/api/v1/collaborators");
        var asStranger = await (await CreateAuthenticatedClientAsync()).GetAsync("/api/v1/collaborators");

        foreach (var response in new[] { asMember, asStranger })
        {
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            var result = await response.Content.ReadAsJsonAsync<AllCollaboratorsResponseDto>();
            result!.Houses.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task GetAllCollaborators_OwnerDoesNotSeeAnotherOwnersHouse()
    {
        var (ownerA, houseA) = await CreateAuthenticatedClientWithHouseAsync();
        var (ownerB, houseB) = await CreateAuthenticatedClientWithHouseAsync();
        await AddMemberToHouseAsync(ownerA, houseA, "CollaboratorRO");
        await AddMemberToHouseAsync(ownerB, houseB, "Tenant");

        var resultA = await (await ownerA.GetAsync("/api/v1/collaborators")).Content.ReadAsJsonAsync<AllCollaboratorsResponseDto>();

        resultA!.Houses.Select(h => h.HouseId).Should().Equal(houseA);
        resultA.Houses.Single().Members.Should().ContainSingle().Which.Role.Should().Be("CollaboratorRO");
    }

    [Fact]
    public async Task GetAllCollaborators_ListsPendingInvitationsWithoutAcceptedOnes()
    {
        var (ownerClient, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var pendingEmail = NewInviteeEmail();
        (await ownerClient.PostAsJsonAsync($"/api/v1/houses/{houseId}/invitations",
            new CreateInvitationRequestDto(email: pendingEmail, role: "CollaboratorRW"))).EnsureSuccessStatusCode();

        var result = await (await ownerClient.GetAsync("/api/v1/collaborators")).Content.ReadAsJsonAsync<AllCollaboratorsResponseDto>();

        var house = result!.Houses.Single(h => h.HouseId == houseId);
        house.Members.Should().BeEmpty("the owner is not listed and nobody accepted yet");
        house.PendingInvitations.Should().ContainSingle().Which.Email.Should().Be(pendingEmail);
    }

    #endregion

    #region RBAC - Shared House Access Tests

    [Fact]
    public async Task SharedHouse_CollaboratorRW_CanSeeHouse()
    {
        var (ownerClient, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var (memberClient, _) = await AddMemberToHouseAsync(ownerClient, houseId, "CollaboratorRW");

        var response = await memberClient.GetAsync($"/api/v1/houses/{houseId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var house = await response.Content.ReadAsJsonAsync<HouseDetailDto>();
        house.Should().NotBeNull();
        house!.UserRole.Should().Be("CollaboratorRW");
    }

    [Fact]
    public async Task SharedHouse_CollaboratorRO_CanSeeHouseButNotEdit()
    {
        var (ownerClient, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var (memberClient, _) = await AddMemberToHouseAsync(ownerClient, houseId, "CollaboratorRO");

        // Can see house
        var getResponse = await memberClient.GetAsync($"/api/v1/houses/{houseId}");
        getResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        // Cannot edit house
        var updateRequest = new UpdateHouseRequestDto(colorKey: null, name: "Hacked Name", address: null, zipCode: null, city: null);
        var updateResponse = await memberClient.PutAsJsonAsync($"/api/v1/houses/{houseId}", updateRequest);
        updateResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task SharedHouse_Tenant_CanSeeHouse()
    {
        var (ownerClient, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var (tenantClient, _) = await AddMemberToHouseAsync(ownerClient, houseId, "Tenant");

        var response = await tenantClient.GetAsync($"/api/v1/houses/{houseId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var house = await response.Content.ReadAsJsonAsync<HouseDetailDto>();
        house!.UserRole.Should().Be("Tenant");
    }

    [Fact]
    public async Task HouseList_IncludesSharedHouses()
    {
        var (ownerClient, houseId) = await CreateAuthenticatedClientWithHouseAsync();
        var (memberClient, _) = await AddMemberToHouseAsync(ownerClient, houseId, "CollaboratorRW");

        var response = await memberClient.GetAsync("/api/v1/houses");
        var houses = await response.Content.ReadAsJsonAsync<HousesListResponseDto>();

        // Registration creates no house: an invited member only has the shared house
        houses!.Houses.Should().ContainSingle().Which.Id.Should().Be(houseId);
    }

    #endregion
}

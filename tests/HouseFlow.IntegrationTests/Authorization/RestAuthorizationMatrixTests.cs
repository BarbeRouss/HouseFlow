using System.Net;
using System.Text.Json;
using FluentAssertions;

namespace HouseFlow.IntegrationTests.Authorization;

/// <summary>
/// Runs every cell of <see cref="RestAuthorizationMatrix"/> against the real API (#529): real JWT and real API
/// keys, no simulated handler. Reads use the data set shared by the class; every case that destroys or changes
/// what it runs on gets resources of its own, so the result of a case never depends on the order they run in.
/// </summary>
[Collection("Integration")]
public class RestAuthorizationMatrixTests
{
    private readonly IntegrationTestFixture _fixture;

    public RestAuthorizationMatrixTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    private static readonly IReadOnlyDictionary<string, (Row Row, Actor Actor)> Cases =
        RestAuthorizationMatrix.Rows
            .SelectMany(row => Enum.GetValues<Actor>().Select(actor => (Row: row, Actor: actor)))
            .ToDictionary(c => c.Row.CaseKey(c.Actor));

    private static IEnumerable<object[]> CasesWhere(Func<Expect, bool> filter) =>
        Cases.Where(c => filter(c.Value.Row.Expectations[c.Value.Actor])).Select(c => new object[] { c.Key });

    /// <summary>The cells where the rule gives an exact status and the API follows it.</summary>
    public static IEnumerable<object[]> ExpectedStatusCases() => CasesWhere(e => e is Expect.Status);

    /// <summary>The cells where the API does not follow the rule yet (tracked by an issue).</summary>
    public static IEnumerable<object[]> KnownGapCases() => CasesWhere(e => e is Expect.KnownGap);

    /// <summary>The operations that name a resource by an identifier (every family of house operations, invitations, keys, consents, users).</summary>
    public static IEnumerable<object[]> UnknownIdCases() =>
        RestAuthorizationMatrix.Rows.Where(r => r.PrepareUnknownId is not null).Select(r => new object[] { r.Key });

    private async Task<int> StatusOfAsync(string caseKey)
    {
        var world = await MatrixWorld.GetAsync(_fixture);
        var (row, actor) = Cases[caseKey];
        var prepared = await row.Prepare(world, actor);
        using var response = await world.SendAsync(prepared);
        return (int)response.StatusCode;
    }

    [Theory]
    [MemberData(nameof(ExpectedStatusCases))]
    public async Task Case_AnswersWhatTheRuleSays(string caseKey)
    {
        var (row, actor) = Cases[caseKey];
        var expected = ((Expect.Status)row.Expectations[actor]).Code;

        var actual = await StatusOfAsync(caseKey);

        actual.Should().Be(expected, $"{caseKey}: {row.Rule}");
    }

    [Theory]
    [MemberData(nameof(KnownGapCases))]
    public async Task KnownGap_IsStillARefusal_AndHasNotBeenFixedYet(string caseKey)
    {
        var (row, actor) = Cases[caseKey];
        var gap = (Expect.KnownGap)row.Expectations[actor];

        var actual = await StatusOfAsync(caseKey);

        // The value obtained is never copied into the table; two things are checked so the cell stays honest.
        // Whatever the gap, access is refused (never a 2xx, never a 5xx)...
        actual.Should().BeOneOf([401, 403, 404], $"{caseKey}: a known gap must never let the actor through");
        // ...and as soon as the API follows the rule, the cell must become a plain expectation.
        actual.Should().NotBe(gap.Code,
            $"{caseKey}: gap #{gap.Issue} seems fixed: replace Expect.Gap by Expect.Is({gap.Code}) in RestAuthorizationMatrix");
    }

    [Theory]
    [MemberData(nameof(UnknownIdCases))]
    public async Task UnknownIdentifier_Is404(string rowKey)
    {
        var row = RestAuthorizationMatrix.Rows.Single(r => r.Key == rowKey);
        var world = await MatrixWorld.GetAsync(_fixture);

        using var response = await world.SendAsync(await row.PrepareUnknownId!(world));

        // The same answer as for the resource of another house, for every family of identifiers.
        ((int)response.StatusCode).Should().Be(404, $"{rowKey} on an identifier that exists nowhere");
    }
}

/// <summary>
/// The rows of #529 that need more than one case of the table: the tenant with fine-grained rights, the RW
/// collaborator who may only handle tenant invitations, and the API key of a platform administrator.
/// </summary>
[Collection("Integration")]
public class RestAuthorizationTargetedTests
{
    private readonly IntegrationTestFixture _fixture;

    public RestAuthorizationTargetedTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    private static string Url(string path) => MatrixWorld.Api + path;

    private static async Task<int> SendAsync(MatrixWorld world, HttpMethod method, string path, Account? as_, object? body = null)
    {
        using var response = await world.SendAsync(new Prepared(method, Url(path), new Credentials(Jwt: as_?.Jwt), body));
        return (int)response.StatusCode;
    }

    private static async Task<JsonElement> ReadJsonAsync(MatrixWorld world, string path, Account as_)
    {
        using var response = await world.SendAsync(new Prepared(HttpMethod.Get, Url(path), new Credentials(Jwt: as_.Jwt)));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }

    private static bool CostIsVisible(JsonElement interventions) =>
        interventions.GetProperty("interventions").EnumerateArray().Any(i =>
            i.TryGetProperty("cost", out var cost) && cost.ValueKind == JsonValueKind.Number);

    [Fact]
    public async Task Tenant_WhoseLoggingRightIsOff_CannotLogNorEdit_ButStillReads()
    {
        var world = await MatrixWorld.GetAsync(_fixture);
        var ids = await world.FreshHouseAsync(Actor.Tenant, Needs.Intervention);
        await world.SetTenantPermissionsAsync(ids.House, world.Tenant, canLogInterventions: false, canViewCosts: null);

        (await SendAsync(world, HttpMethod.Post, $"/maintenances/{ids.Maintenance}/interventions", world.Tenant,
            new { date = TestHelpers.Today, notes = "Matrix" })).Should().Be(403);
        (await SendAsync(world, HttpMethod.Put, $"/interventions/{ids.Intervention}", world.Tenant,
            new { notes = "Matrix" })).Should().Be(403);
        (await SendAsync(world, HttpMethod.Get, $"/devices/{ids.Device}/interventions", world.Tenant)).Should().Be(200);
    }

    [Fact]
    public async Task Tenant_SeesCosts_OnlyWhenTheOwnerAllowsIt()
    {
        var world = await MatrixWorld.GetAsync(_fixture);
        var ids = await world.FreshHouseAsync(Actor.Tenant, Needs.Intervention);
        var path = $"/devices/{ids.Device}/interventions";

        CostIsVisible(await ReadJsonAsync(world, path, world.Owner)).Should().BeTrue("the owner sees the costs");
        CostIsVisible(await ReadJsonAsync(world, path, world.Tenant)).Should().BeFalse("a new tenant does not see the costs");

        await world.SetTenantPermissionsAsync(ids.House, world.Tenant, canLogInterventions: null, canViewCosts: true);

        CostIsVisible(await ReadJsonAsync(world, path, world.Tenant)).Should().BeTrue("the owner turned the right on");
    }

    [Theory]
    [InlineData("CollaboratorRW")]
    [InlineData("CollaboratorRO")]
    public async Task CollaboratorRW_CannotInvite_AnythingButATenant(string invitedRole)
    {
        var world = await MatrixWorld.GetAsync(_fixture);
        var ids = await world.FreshHouseAsync(Actor.CollaboratorRW, Needs.None);

        (await SendAsync(world, HttpMethod.Post, $"/houses/{ids.House}/invitations", world.CollaboratorRW,
            new { email = TestHelpers.NewInviteeEmail(), role = invitedRole })).Should().Be(403);
    }

    [Theory]
    [InlineData("CollaboratorRW")]
    [InlineData("CollaboratorRO")]
    public async Task CollaboratorRW_CannotSee_CancelNorResend_AnInvitationThatIsNotForATenant(string invitedRole)
    {
        var world = await MatrixWorld.GetAsync(_fixture);
        var ids = await world.FreshHouseAsync(Actor.CollaboratorRW, Needs.None);
        using var created = await world.SendAsync(HttpMethod.Post, $"/houses/{ids.House}/invitations", world.Owner.Jwt,
            new { email = TestHelpers.NewInviteeEmail(), role = invitedRole });
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        using var invitation = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var id = invitation.RootElement.GetProperty("id").GetString();

        (await SendAsync(world, HttpMethod.Delete, $"/invitations/{id}", world.CollaboratorRW)).Should().Be(403);
        (await SendAsync(world, HttpMethod.Post, $"/invitations/{id}/resend", world.CollaboratorRW)).Should().Be(403);

        var listed = await ReadJsonAsync(world, $"/houses/{ids.House}/invitations", world.CollaboratorRW);
        listed.EnumerateArray().Select(i => i.GetProperty("id").GetString()).Should().NotContain(id,
            "the RW collaborator only sees tenant invitations");
    }

    [Fact]
    public async Task ApiKey_OfAPlatformAdministrator_IsNotAnAdministrator()
    {
        var world = await MatrixWorld.GetAsync(_fixture);
        var (_, readWriteKey) = await world.CreateApiKeyWithIdAsync(world.PlatformAdmin.Jwt, "ReadWrite");

        using var response = await world.SendAsync(new Prepared(HttpMethod.Get, Url("/admin/stats"), new Credentials(ApiKey: readWriteKey)));

        // A key authenticates the user but never carries the administrator role: 403, even for an administrator's key.
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}

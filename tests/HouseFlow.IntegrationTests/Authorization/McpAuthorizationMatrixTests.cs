using System.Net;
using System.Text.Json;
using FluentAssertions;

namespace HouseFlow.IntegrationTests.Authorization;

/// <summary>
/// Runs every cell of <see cref="McpAuthorizationMatrix"/> through the real MCP transport (#530): real OAuth access tokens,
/// real API keys, the real JWT of the REST API, <c>/mcp</c> or <c>/mcp-docs</c> according to the tool, no simulated handler.
/// Reads use the data set shared by the class; every writing case runs on a house of its own and the state it changes is
/// compared before and after (changed when the rule lets it through, untouched when it refuses).
/// </summary>
[Collection("Integration")]
public class McpAuthorizationMatrixTests
{
    private readonly IntegrationTestFixture _fixture;

    public McpAuthorizationMatrixTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    private static readonly IReadOnlyDictionary<string, (McpRow Row, McpActor Actor)> Cases =
        McpAuthorizationMatrix.Rows
            .SelectMany(row => Enum.GetValues<McpActor>().Select(actor => (Row: row, Actor: actor)))
            .ToDictionary(c => c.Row.CaseKey(c.Actor));

    private static IEnumerable<object[]> CasesWhere(Func<McpExpect?, bool> filter) =>
        Cases.Where(c => filter(c.Value.Row.Expectations.GetValueOrDefault(c.Value.Actor))).Select(c => new object[] { c.Key });

    /// <summary>The cells where the rule gives an exact answer and the server follows it.</summary>
    public static IEnumerable<object[]> ExpectedCases() =>
        CasesWhere(e => e is not null and not McpExpect.KnownGap and not McpExpect.NotApplicable);

    /// <summary>The tools that name a resource by an identifier.</summary>
    public static IEnumerable<object[]> ToolsWithAnId() =>
        McpAuthorizationMatrix.Rows.Where(r => r.Target is not null).Select(r => new object[] { r.Tool });

    private sealed record Run(McpReply Reply, string? Before, string? After);

    private static string Describe(McpReply reply) => $"HTTP {reply.Status}: {(reply.Text.Length > 300 ? reply.Text[..300] : reply.Text)}";

    private async Task<Run> RunAsync(McpRow row, McpActor actor, string form)
    {
        var world = await McpWorld.GetAsync(_fixture);
        var ids = await world.IdsForAsync(row, actor);
        var path = row.SnapshotPath?.Invoke(ids);
        var before = path is null ? null : await world.SnapshotAsync(path, world.World.Owner.Jwt);

        var reply = await world.CallAsync(row.Endpoint, row.Tool, row.Arguments(ids), actor, form);

        var after = path is null ? null : await world.SnapshotAsync(path, world.World.Owner.Jwt);
        return new Run(reply, before, after);
    }

    [Theory]
    [MemberData(nameof(ExpectedCases))]
    public async Task Case_AnswersWhatTheRuleSays(string caseKey)
    {
        var (row, actor) = Cases[caseKey];
        var expected = row.Expectations[actor];

        foreach (var form in McpWorld.FormsOf(actor))
        {
            var because = $"{caseKey} [{form}]: {row.Rule}";
            var run = await RunAsync(row, actor, form);
            var world = await McpWorld.GetAsync(_fixture);

            row.Observe(run.Reply).Should().Be(expected, $"{because} (got {Describe(run.Reply)})");

            if (row.Write)
            {
                if (expected is McpExpect.Success) run.After.Should().NotBe(run.Before, $"{because}: the write must have happened");
                else run.After.Should().Be(run.Before, $"{because}: a refused write must change nothing");
            }

            if (expected is McpExpect.Transport { Code: 401 } && row.Endpoint == McpEndpoint.Data)
            {
                var origin = _fixture.CreateApiClient().BaseAddress!.GetLeftPart(UriPartial.Authority);
                run.Reply.WwwAuthenticate.Should().Contain($"resource_metadata=\"{origin}/.well-known/oauth-protected-resource\"",
                    $"{because}: a 401 tells the client where the protected resource metadata is");
            }

            if (expected is McpExpect.Success && row.Verify is { } verify)
                verify(actor, run.Reply.Json(), world.World.Shared).Should().BeNull($"{because}: the answer must be the right one");
        }
    }

    /// <summary>
    /// A cell where the server does not follow the rule yet (tracked by an issue). The cell keeps the value the RULE expects:
    /// the test fails as soon as the server gives it, so that the cell is turned into a plain expectation.
    /// </summary>
    [Fact]
    public async Task KnownGaps_StayRefusals_AndAreNotFixedYet()
    {
        foreach (var (key, (row, actor)) in Cases)
        {
            if (row.Expectations.GetValueOrDefault(actor) is not McpExpect.KnownGap gap) continue;

            var run = await RunAsync(row, actor, McpWorld.FormsOf(actor)[0]);
            var observed = row.Observe(run.Reply);

            observed.Should().NotBe(gap.Expected,
                $"{key}: gap #{gap.Issue} seems fixed: replace McpExpect.Gap by the expectation in McpAuthorizationMatrix");
            if (gap.Expected is not McpExpect.Success)
                observed.Should().NotBeOfType<McpExpect.Success>($"{key}: a known gap must never let the actor through");
        }
    }

    /// <summary>
    /// An id that exists nowhere and a resource of another house (here, another owner's) are told apart by nothing:
    /// the same tool error, with the same text, and the other house's data is left as it was.
    /// </summary>
    [Theory]
    [MemberData(nameof(ToolsWithAnId))]
    public async Task UnknownId_AndAnotherHousesResource_GiveTheSameError(string tool)
    {
        var row = McpAuthorizationMatrix.RowOf(tool);
        var world = await McpWorld.GetAsync(_fixture);
        var foreign = await world.ForeignIdsAsync();
        var path = row.SnapshotPath?.Invoke(foreign);
        var before = path is null ? null : await world.SnapshotAsync(path, world.ForeignJwt);

        var unknown = await world.CallAsync(McpEndpoint.Data, tool, row.Arguments(Ids.Unknown()), McpActor.Owner);
        var other = await world.CallAsync(McpEndpoint.Data, tool, row.Arguments(foreign), McpActor.Owner);

        var after = path is null ? null : await world.SnapshotAsync(path, world.ForeignJwt);
        row.Observe(unknown).Should().Be(McpExpect.Missing, $"{tool} on an id that exists nowhere (got {Describe(unknown)})");
        row.Observe(other).Should().Be(McpExpect.Missing, $"{tool} on a resource of another house (got {Describe(other)})");
        other.Text.Should().Be(unknown.Text, $"{tool}: nothing may tell an unknown id from a house that is not yours");
        after.Should().Be(before, $"{tool}: the other house's data must not change");
    }

    /// <summary>The data tools never answer on the documentation server, nor the other way round.</summary>
    [Fact]
    public async Task ATool_NeverAnswers_OnTheOtherServer()
    {
        var world = await McpWorld.GetAsync(_fixture);

        foreach (var row in McpAuthorizationMatrix.Rows)
        {
            var other = row.Endpoint == McpEndpoint.Data ? McpEndpoint.Docs : McpEndpoint.Data;
            var reply = await world.CallAsync(other, row.Tool, row.Arguments(world.World.Shared), McpActor.Owner);

            var answered = reply.Status == 200 && reply.Result is not null && !reply.IsError;
            answered.Should().BeFalse($"{row.Tool} belongs to {row.Endpoint.PathOf()} and must not answer on {other.PathOf()} (got {Describe(reply)})");
        }
    }
}

/// <summary>
/// The rows of #530 that need more than one case of the table: the tenant with fine-grained rights (logging, costs) and the
/// documentation tools, which ignore every credential.
/// </summary>
[Collection("Integration")]
public class McpAuthorizationTargetedTests
{
    private readonly IntegrationTestFixture _fixture;

    public McpAuthorizationTargetedTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    public static IEnumerable<object[]> DocsTools() =>
        McpAuthorizationMatrix.Rows.Where(r => r.Endpoint == McpEndpoint.Docs).Select(r => new object[] { r.Tool });

    private static Task<McpReply> CallAsync(McpWorld world, string tool, Ids ids, McpActor actor) =>
        world.CallAsync(McpAuthorizationMatrix.RowOf(tool).Endpoint, tool, McpAuthorizationMatrix.RowOf(tool).Arguments(ids), actor);

    private static McpExpect Observed(string tool, McpReply reply) => McpAuthorizationMatrix.RowOf(tool).Observe(reply);

    private static bool HasNumericCost(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().Any(p => (p.Name == "cost" && p.Value.ValueKind == JsonValueKind.Number) || HasNumericCost(p.Value)),
        JsonValueKind.Array => element.EnumerateArray().Any(HasNumericCost),
        _ => false
    };

    private static decimal TotalSpent(McpReply device) => device.Json().GetProperty("totalSpent").GetDecimal();

    [Fact]
    public async Task Tenant_WhoseLoggingRightIsOff_CannotLogNorCorrect_ButStillReads()
    {
        var world = await McpWorld.GetAsync(_fixture);
        var ids = await world.World.FreshHouseAsync(Actor.Tenant, Needs.Intervention);
        await world.World.SetTenantPermissionsAsync(ids.House, world.World.Tenant, canLogInterventions: false, canViewCosts: null);
        var path = $"/devices/{ids.Device}/interventions";
        var before = await world.SnapshotAsync(path, world.World.Owner.Jwt);

        Observed("log_intervention", await CallAsync(world, "log_intervention", ids, McpActor.Tenant)).Should().Be(McpExpect.Missing);
        Observed("update_intervention", await CallAsync(world, "update_intervention", ids, McpActor.Tenant)).Should().Be(McpExpect.Missing);
        Observed("list_interventions", await CallAsync(world, "list_interventions", ids, McpActor.Tenant)).Should().Be(McpExpect.Ok);

        (await world.SnapshotAsync(path, world.World.Owner.Jwt)).Should().Be(before, "a refused write must change nothing");
    }

    [Fact]
    public async Task Tenant_WithTheExtendedRights_CanLog_AndSeesTheCosts()
    {
        var world = await McpWorld.GetAsync(_fixture);
        var ids = await world.World.FreshHouseAsync(Actor.Tenant, Needs.Intervention);
        await world.World.SetTenantPermissionsAsync(ids.House, world.World.Tenant, canLogInterventions: true, canViewCosts: true);
        var path = $"/devices/{ids.Device}/interventions";
        var before = await world.SnapshotAsync(path, world.World.Owner.Jwt);

        Observed("log_intervention", await CallAsync(world, "log_intervention", ids, McpActor.Tenant)).Should().Be(McpExpect.Ok);

        (await world.SnapshotAsync(path, world.World.Owner.Jwt)).Should().NotBe(before, "the intervention must have been recorded");
        HasNumericCost((await CallAsync(world, "list_interventions", ids, McpActor.Tenant)).Json()).Should().BeTrue();
        TotalSpent(await CallAsync(world, "get_device", ids, McpActor.Tenant)).Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Costs_AreSeenByTheOwner_NotByANewTenant_UntilTheOwnerAllowsIt()
    {
        var world = await McpWorld.GetAsync(_fixture);
        var ids = await world.World.FreshHouseAsync(Actor.Tenant, Needs.Intervention);

        HasNumericCost((await CallAsync(world, "list_interventions", ids, McpActor.Owner)).Json()).Should().BeTrue("the owner sees the costs");
        TotalSpent(await CallAsync(world, "get_device", ids, McpActor.Owner)).Should().BeGreaterThan(0);

        var hidden = await CallAsync(world, "list_interventions", ids, McpActor.Tenant);
        hidden.IsError.Should().BeFalse(hidden.Text);
        HasNumericCost(hidden.Json()).Should().BeFalse("a new tenant does not see the costs");
        TotalSpent(await CallAsync(world, "get_device", ids, McpActor.Tenant)).Should().Be(0);

        await world.World.SetTenantPermissionsAsync(ids.House, world.World.Tenant, canLogInterventions: null, canViewCosts: true);

        HasNumericCost((await CallAsync(world, "list_interventions", ids, McpActor.Tenant)).Json()).Should().BeTrue("the owner turned the right on");
        TotalSpent(await CallAsync(world, "get_device", ids, McpActor.Tenant)).Should().BeGreaterThan(0);
    }

    /// <summary>
    /// A documentation tool gives every caller the very answer an anonymous one gets, whatever it presents (a valid token or
    /// key, a token without the minimum scope, a REST JWT, a credential that is no credential at all): the credential is
    /// ignored, not rejected, and the answer holds nothing of the data set of the users.
    /// </summary>
    [Theory]
    [MemberData(nameof(DocsTools))]
    public async Task DocsTool_IgnoresEveryCredential_AndReturnsNoUserData(string tool)
    {
        var world = await McpWorld.GetAsync(_fixture);
        var row = McpAuthorizationMatrix.RowOf(tool);
        var arguments = row.Arguments(Ids.Unknown());
        var anonymous = await world.CallAsync(McpEndpoint.Docs, tool, arguments, McpActor.Anonymous);
        anonymous.Status.Should().Be((int)HttpStatusCode.OK, Describe(anonymous));
        anonymous.IsError.Should().BeFalse(Describe(anonymous));

        foreach (var actor in Enum.GetValues<McpActor>())
            foreach (var form in McpWorld.FormsOf(actor))
            {
                var reply = await world.CallAsync(McpEndpoint.Docs, tool, arguments, actor, form);
                reply.Status.Should().Be(200, $"{tool} × {actor} [{form}]: {Describe(reply)}");
                reply.Text.Should().Be(anonymous.Text, $"{tool} × {actor} [{form}]: a credential changes nothing on the documentation server");
            }

        var invalid = new (string Name, Action<HttpRequestMessage> Present)[]
        {
            ("garbage bearer", r => r.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "not-a-token")),
            ("garbage api key", r => r.Headers.Add("X-API-Key", "hf_not-a-key")),
            ("garbage api key as bearer", r => r.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "hf_not-a-key")),
            ("garbage cookie", r => r.Headers.Add("Cookie", "refreshToken=garbage; oauthSession=garbage")),
        };
        foreach (var (name, present) in invalid)
        {
            var reply = await world.CallWithAsync(McpEndpoint.Docs, tool, arguments, present);
            reply.Status.Should().Be(200, $"{tool} with a {name}: {Describe(reply)}");
            reply.Text.Should().Be(anonymous.Text, $"{tool} with a {name}: it is ignored, not rejected");
        }

        var data = world.World;
        string[] userData =
        [
            data.Owner.Email, data.CollaboratorRO.Email, data.CollaboratorRW.Email, data.Tenant.Email, data.NonMember.Email,
            data.Owner.Id.ToString(), data.Shared.House.ToString(), data.Shared.Device.ToString(), "Matrix house", "Matrix device"
        ];
        foreach (var item in userData)
            anonymous.Text.Should().NotContain(item, $"{tool}: the documentation holds no user data");
    }

    private static string Describe(McpReply reply) => $"HTTP {reply.Status}: {(reply.Text.Length > 300 ? reply.Text[..300] : reply.Text)}";
}

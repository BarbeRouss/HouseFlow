using System.Reflection;
using System.Text.Json;
using FluentAssertions;
using HouseFlow.API.Mcp;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace HouseFlow.UnitTests.Mcp;

/// <summary>Arguments the SDK cannot bind are reported by name, with the tool that gives a valid value (#400).</summary>
public class McpArgumentValidationTests
{
    private static IDictionary<string, JsonElement> Args(string json) =>
        JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!;

    private static readonly string ValidId = Guid.NewGuid().ToString();

    [Fact]
    public void EveryGuidParameter_HasAHintToolThatExists()
    {
        var tools = typeof(HouseFlowTools).GetMethods()
            .Select(m => m.GetCustomAttribute<McpServerToolAttribute>()).Where(a => a is not null)
            .Select(a => a!.Name).ToList();

        var ids = McpArgumentValidation.IdParameters().ToList();

        ids.Should().NotBeEmpty();
        ids.Select(i => i.Parameter).Distinct().Should().OnlyContain(p => McpArgumentValidation.IdHints.ContainsKey(p));
        McpArgumentValidation.IdHints.Values.Should().OnlyContain(tool => tools.Contains(tool));
    }

    [Fact]
    public void EveryTool_HasATitle_AndThereAreTen()
    {
        var attributes = typeof(HouseFlowTools).GetMethods()
            .Select(m => m.GetCustomAttribute<McpServerToolAttribute>()).Where(a => a is not null).ToList();

        attributes.Should().HaveCount(10);
        attributes.Should().OnlyContain(a => !string.IsNullOrWhiteSpace(a!.Title));
    }

    [Theory]
    [InlineData("get_house", "{\"houseId\":\"not-a-guid\"}", "'houseId' must be a valid id. Call list_houses to get valid ids.")]
    [InlineData("get_house", "{\"houseId\":42}", "'houseId' must be a valid id. Call list_houses to get valid ids.")]
    [InlineData("get_house", "{}", "'houseId' is required. Call list_houses to get valid ids.")]
    [InlineData("get_house", "{\"houseId\":null}", "'houseId' is required. Call list_houses to get valid ids.")]
    [InlineData("list_devices", "{\"houseId\":\"\"}", "'houseId' must be a valid id. Call list_houses to get valid ids.")]
    [InlineData("get_device", "{\"deviceId\":\"x\"}", "'deviceId' must be a valid id. Call list_devices to get valid ids.")]
    [InlineData("list_interventions", "{}", "'deviceId' is required. Call list_devices to get valid ids.")]
    [InlineData("log_intervention", "{\"maintenanceTypeId\":\"x\",\"date\":\"2024-01-01\"}", "'maintenanceTypeId' must be a valid id. Call get_device to get valid ids.")]
    [InlineData("create_device", "{\"houseId\":\"x\",\"name\":\"a\",\"type\":\"b\"}", "'houseId' must be a valid id. Call list_houses to get valid ids.")]
    [InlineData("update_device", "{}", "'deviceId' is required. Call list_devices to get valid ids.")]
    public void BadIdParameter_NamesTheParameter_AndTheToolToCall(string tool, string json, string expected) =>
        McpArgumentValidation.Validate(tool, Args(json)).Should().Be(expected);

    [Fact]
    public void UpdateIntervention_NamesTheInterventionParameter()
    {
        McpArgumentValidation.Validate("update_intervention", Args($"{{\"deviceId\":\"{ValidId}\"}}"))
            .Should().Be("'interventionId' is required. Call list_interventions to get valid ids.");
        McpArgumentValidation.Validate("update_intervention", Args($"{{\"deviceId\":\"{ValidId}\",\"interventionId\":\"y\"}}"))
            .Should().Be("'interventionId' must be a valid id. Call list_interventions to get valid ids.");
    }

    [Theory]
    [InlineData("log_intervention", "date", "'date' is required.")]
    [InlineData("create_device", "name", "'name' is required.")]
    [InlineData("create_device", "type", "'type' is required.")]
    public void MissingRequiredNonIdParameter_IsNamed(string tool, string missing, string expected)
    {
        var args = new Dictionary<string, object?>
        {
            ["houseId"] = ValidId, ["maintenanceTypeId"] = ValidId, ["date"] = "2024-01-01", ["name"] = "a", ["type"] = "b"
        };
        args.Remove(missing);

        McpArgumentValidation.Validate(tool, Args(JsonSerializer.Serialize(args))).Should().Be(expected);
    }

    [Theory]
    [InlineData("log_intervention", "\"cost\":\"abc\"", "'cost' must be a number.")]
    [InlineData("log_intervention", "\"date\":20240101", "'date' must be a string.")]
    [InlineData("log_intervention", "\"provider\":3", "'provider' must be a string.")]
    public void WrongJsonType_IsNamed(string tool, string extra, string expected) =>
        McpArgumentValidation.Validate(tool, Args($"{{\"maintenanceTypeId\":\"{ValidId}\",\"date\":\"2024-01-01\",{extra}}}"))
            .Should().Be(expected);

    [Theory]
    [InlineData("list_houses", "{\"limit\":\"many\"}", "'limit' must be an integer.")]
    [InlineData("list_houses", "{\"limit\":2.5}", "'limit' must be an integer.")]
    public void WrongTypeOnPaging_IsNamed(string tool, string json, string expected) =>
        McpArgumentValidation.Validate(tool, Args(json)).Should().Be(expected);

    [Theory]
    [InlineData("list_houses", "{}")]
    [InlineData("list_houses", "{\"limit\":999,\"offset\":-3}")]
    [InlineData("list_houses", "{\"limit\":null}")]
    [InlineData("list_upcoming_tasks", "{}")]
    public void ValidCalls_PassThrough(string tool, string json) =>
        McpArgumentValidation.Validate(tool, Args(json)).Should().BeNull();

    [Fact]
    public void ValidCall_AndUnknownTool_PassThrough()
    {
        McpArgumentValidation.Validate("get_house", Args($"{{\"houseId\":\"{ValidId}\"}}")).Should().BeNull();
        McpArgumentValidation.Validate("get_house", Args($"{{\"houseId\":\"{ValidId}\",\"extra\":1}}")).Should().BeNull();
        McpArgumentValidation.Validate("no_such_tool", null).Should().BeNull();
        McpArgumentValidation.Validate(null, null).Should().BeNull();
    }

    [Fact]
    public void NoArguments_OnATool_WithRequiredParameters_IsReported() =>
        McpArgumentValidation.Validate("get_device", null).Should().Be("'deviceId' is required. Call list_devices to get valid ids.");

    private static readonly IDictionary<string, JsonElement> HouseArgs = Args($"{{\"houseId\":\"{ValidId}\"}}");

    [Fact]
    public async Task Run_ReturnsTheMessageOfAnMcpException_AsIs()
    {
        var result = await McpArgumentValidation.RunAsync("get_house", HouseArgs,
            () => throw new McpException("House not found."));

        result.IsError.Should().BeTrue();
        result.Content.OfType<TextContentBlock>().Single().Text.Should().Be("House not found.");
    }

    [Fact]
    public async Task Run_LeavesOtherExceptions_ToTheSdk()
    {
        var protocol = () => McpArgumentValidation.RunAsync("get_house", HouseArgs,
            () => throw new McpProtocolException("bad", McpErrorCode.InvalidParams)).AsTask();
        var unexpected = () => McpArgumentValidation.RunAsync("get_house", HouseArgs,
            () => throw new InvalidOperationException("secret detail")).AsTask();

        await protocol.Should().ThrowAsync<McpProtocolException>();
        await unexpected.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Run_ReportsAnInvalidArgument_WithoutCallingTheTool()
    {
        var called = false;
        var result = await McpArgumentValidation.RunAsync("get_house", Args("{\"houseId\":\"nope\"}"),
            () => { called = true; return ValueTask.FromResult(new CallToolResult()); });

        called.Should().BeFalse();
        result.IsError.Should().BeTrue();
    }

    [Fact]
    public async Task Run_PassesASuccessfulResult_Through()
    {
        var expected = new CallToolResult();
        (await McpArgumentValidation.RunAsync("get_house", HouseArgs, () => ValueTask.FromResult(expected))).Should().BeSameAs(expected);
    }
}

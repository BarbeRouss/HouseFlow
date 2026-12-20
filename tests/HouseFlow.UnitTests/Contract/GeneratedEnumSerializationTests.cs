using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using HouseFlow.Contracts;

namespace HouseFlow.UnitTests.Contract;

/// <summary>
/// NSwag writes [EnumMember(Value = "up_to_date")], which System.Text.Json ignores. The generation post-processing (#550,
/// scripts/generate-api.sh and the MSBuild targets) swaps it for [JsonStringEnumMemberName]: the generated enums must
/// serialise the values of the contract, not the C# member names (« Up_to_date »).
/// </summary>
public class GeneratedEnumSerializationTests
{
    // The options of the API (Program.cs: AddJsonOptions adds JsonStringEnumConverter on top of the web defaults).
    private static readonly JsonSerializerOptions ApiOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    [Fact]
    public void MultiWordEnum_SerialisesTheContractValue()
    {
        var result = new MaintenancePreviewResult(0, new DateOnly(2027, 1, 15), MaintenancePreviewResultStatus.Up_to_date);

        var json = JsonSerializer.Serialize(result, ApiOptions);

        json.Should().Contain("\"status\":\"up_to_date\"");
        json.Should().NotContain("Up_to_date");
    }

    [Fact]
    public void MultiWordEnum_DeserialisesTheContractValue()
    {
        var result = JsonSerializer.Deserialize<MaintenancePreviewResult>(
            """{"nextDueDate":"2027-01-15","daysUntilDue":3,"status":"up_to_date"}""", ApiOptions);

        result.Should().NotBeNull();
        result!.Status.Should().Be(MaintenancePreviewResultStatus.Up_to_date);
        result.DaysUntilDue.Should().Be(3);
    }

    [Fact]
    public void SimpleEnum_RoundTrips()
    {
        var settings = new UserSettings(UserSettingsLanguage.Fr, UserSettingsTheme.Dark);

        var json = JsonSerializer.Serialize(settings, ApiOptions);
        var back = JsonSerializer.Deserialize<UserSettings>(json, ApiOptions);

        json.Should().Contain("\"theme\":\"dark\"").And.Contain("\"language\":\"fr\"");
        back!.Theme.Should().Be(UserSettingsTheme.Dark);
        back.Language.Should().Be(UserSettingsLanguage.Fr);
    }
}

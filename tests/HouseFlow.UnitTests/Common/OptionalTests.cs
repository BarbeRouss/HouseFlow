using System.Text.Json;
using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;

namespace HouseFlow.UnitTests.Common;

/// <summary>
/// <see cref="Optional{T}"/> tells an absent field (keep the stored value) from an explicit null (clear it): the
/// <c>intervalMonths</c> of a partial update, where null means « Sans période ».
/// </summary>
public class OptionalTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static UpdateMaintenanceRequestDto Read(string json) =>
        JsonSerializer.Deserialize<UpdateMaintenanceRequestDto>(json, Web)!;

    [Fact]
    public void Absent_IsNotSet()
    {
        var request = Read("""{"name":"Ramonage"}""");

        request.IntervalMonths.IsSet.Should().BeFalse();
        request.IntervalMonths.Should().Be(default(Optional<int?>));
    }

    [Fact]
    public void ExplicitNull_IsSetToNull()
    {
        var request = Read("""{"intervalMonths":null}""");

        request.IntervalMonths.IsSet.Should().BeTrue();
        request.IntervalMonths.Value.Should().BeNull();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(120)]
    public void Number_IsSetToThatNumber(int months)
    {
        var request = Read($$"""{"intervalMonths":{{months}}}""");

        request.IntervalMonths.IsSet.Should().BeTrue();
        request.IntervalMonths.Value.Should().Be(months);
    }

    [Fact]
    public void Unset_IsLeftOutWhenSerialized()
    {
        var json = JsonSerializer.Serialize(new UpdateMaintenanceRequestDto(Name: "Ramonage"), Web);

        json.Should().NotContain("intervalMonths");
    }

    [Fact]
    public void SetToNull_IsSerializedAsAnExplicitNull()
    {
        var json = JsonSerializer.Serialize(new UpdateMaintenanceRequestDto(Name: null, IntervalMonths: Optional<int?>.Of(null)), Web);

        json.Should().Contain("\"intervalMonths\":null");
    }

    [Fact]
    public void SetToANumber_RoundTrips()
    {
        var json = JsonSerializer.Serialize(new UpdateMaintenanceRequestDto(Name: null, IntervalMonths: 24), Web);

        json.Should().Contain("\"intervalMonths\":24");
        Read(json).IntervalMonths.Should().Be(Optional<int?>.Of(24));
    }
}

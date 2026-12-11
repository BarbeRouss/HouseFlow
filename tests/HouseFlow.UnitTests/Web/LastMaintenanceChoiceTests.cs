using FluentAssertions;
using HouseFlow.Web.Api;
using HouseFlow.Web.Components;

namespace HouseFlow.UnitTests.Web;

/// <summary>
/// #429: model behind the « Dernier entretien » two-step picker, linked from
/// src/HouseFlow.Web/Components/LastMaintenanceChoice.cs.
/// </summary>
public class LastMaintenanceChoiceTests
{
    [Fact]
    public void Unknown_and_older_are_complete()
    {
        LastMaintenanceChoice.Unknown.IsComplete.Should().BeTrue();
        LastMaintenanceChoice.Older.IsComplete.Should().BeTrue();
        LastMaintenanceChoice.Unknown.ToRequest().Kind.Should().Be(LastMaintenance.KindUnknown);
        LastMaintenanceChoice.Older.ToRequest().Kind.Should().Be(LastMaintenance.KindOlder);
    }

    [Fact]
    public void Precise_month_just_chosen_has_no_year_and_no_month_and_is_incomplete()
    {
        var choice = LastMaintenanceChoice.InMonth();

        choice.IsMonth.Should().BeTrue();
        choice.Year.Should().BeNull();
        choice.Month.Should().BeNull();
        choice.IsComplete.Should().BeFalse();
        choice.ApproximateDate.Should().BeNull();
    }

    [Fact]
    public void Precise_month_with_only_a_year_or_only_a_month_is_incomplete()
    {
        LastMaintenanceChoice.InMonth(2025, null).IsComplete.Should().BeFalse();
        LastMaintenanceChoice.InMonth(null, 3).IsComplete.Should().BeFalse();
    }

    [Fact]
    public void Precise_month_with_year_and_month_is_complete_and_maps_to_the_request()
    {
        var choice = LastMaintenanceChoice.InMonth(2025, 3);

        choice.IsComplete.Should().BeTrue();
        choice.ApproximateDate.Should().Be(new DateOnly(2025, 3, 1));
        var request = choice.ToRequest();
        request.Kind.Should().Be(LastMaintenance.KindMonth);
        request.Year.Should().Be(2025);
        request.Month.Should().Be(3);
    }
}

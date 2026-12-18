using FluentAssertions;
using HouseFlow.Web.Api;
using HouseFlow.Web.Components;

namespace HouseFlow.UnitTests.Web;

/// <summary>
/// #429 / #459: model behind the « Dernière intervention » picker (« Je ne sais pas » / « Date précise »), linked from
/// src/HouseFlow.Web/Components/LastMaintenanceChoice.cs.
/// </summary>
public class LastMaintenanceChoiceTests
{
    private static readonly DateOnly Today = new(2026, 12, 15);

    [Fact]
    public void Unknown_is_complete_and_maps_to_the_unknown_request()
    {
        LastMaintenanceChoice.Unknown.IsComplete(Today).Should().BeTrue();
        LastMaintenanceChoice.Unknown.ErrorKey(Today).Should().BeNull();
        var request = LastMaintenanceChoice.Unknown.ToRequest();
        request.Kind.Should().Be(LastMaintenance.KindUnknown);
        request.Date.Should().BeNull();
    }

    [Fact]
    public void Precise_date_just_chosen_is_empty_and_incomplete()
    {
        var choice = LastMaintenanceChoice.OnDate();

        choice.IsDate.Should().BeTrue();
        choice.Date.Should().BeNull();
        choice.IsComplete(Today).Should().BeFalse();
        choice.ErrorKey(Today).Should().Be("lastMaintenance.chooseDate");
    }

    [Fact]
    public void Precise_date_in_the_future_is_refused()
    {
        var choice = LastMaintenanceChoice.OnDate(Today.AddDays(1));

        choice.IsComplete(Today).Should().BeFalse();
        choice.ErrorKey(Today).Should().Be("lastMaintenance.dateFuture");
    }

    [Fact]
    public void Precise_date_before_1900_is_refused()
    {
        var choice = LastMaintenanceChoice.OnDate(new DateOnly(1899, 12, 31));

        choice.IsComplete(Today).Should().BeFalse();
        choice.ErrorKey(Today).Should().Be("lastMaintenance.dateTooOld");
    }

    [Theory]
    [InlineData(2026, 12, 15)] // today is accepted
    [InlineData(2026, 3, 14)]
    [InlineData(1900, 1, 1)]   // lower bound is accepted
    public void Precise_date_in_range_is_complete_and_maps_to_the_exact_day(int y, int m, int d)
    {
        var choice = LastMaintenanceChoice.OnDate(new DateOnly(y, m, d));

        choice.IsComplete(Today).Should().BeTrue();
        var request = choice.ToRequest();
        request.Kind.Should().Be(LastMaintenance.KindDate);
        request.Date.Should().Be($"{y:0000}-{m:00}-{d:00}");
        request.Year.Should().BeNull();
        request.Month.Should().BeNull();
    }
}

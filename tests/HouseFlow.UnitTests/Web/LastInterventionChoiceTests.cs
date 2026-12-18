using FluentAssertions;
using HouseFlow.Web.Api;
using HouseFlow.Web.Components;

namespace HouseFlow.UnitTests.Web;

/// <summary>
/// #429 / #459: model behind the « Dernière intervention » picker (« Je ne sais pas » / « Date précise »), linked from
/// src/HouseFlow.Web/Components/LastInterventionChoice.cs.
/// </summary>
public class LastInterventionChoiceTests
{
    private static readonly DateOnly Today = new(2026, 12, 15);

    [Fact]
    public void Unknown_is_complete_and_maps_to_the_unknown_request()
    {
        LastInterventionChoice.Unknown.IsComplete(Today).Should().BeTrue();
        LastInterventionChoice.Unknown.ErrorKey(Today).Should().BeNull();
        var request = LastInterventionChoice.Unknown.ToRequest();
        request.Kind.Should().Be(LastIntervention.KindUnknown);
        request.Date.Should().BeNull();
    }

    [Fact]
    public void Precise_date_just_chosen_is_empty_and_incomplete()
    {
        var choice = LastInterventionChoice.OnDate();

        choice.IsDate.Should().BeTrue();
        choice.Date.Should().BeNull();
        choice.IsComplete(Today).Should().BeFalse();
        choice.ErrorKey(Today).Should().Be("lastIntervention.chooseDate");
    }

    [Fact]
    public void Precise_date_in_the_future_is_refused()
    {
        var choice = LastInterventionChoice.OnDate(Today.AddDays(1));

        choice.IsComplete(Today).Should().BeFalse();
        choice.ErrorKey(Today).Should().Be("lastIntervention.dateFuture");
    }

    [Fact]
    public void Precise_date_before_1900_is_refused()
    {
        var choice = LastInterventionChoice.OnDate(new DateOnly(1899, 12, 31));

        choice.IsComplete(Today).Should().BeFalse();
        choice.ErrorKey(Today).Should().Be("lastIntervention.dateTooOld");
    }

    [Theory]
    [InlineData(2026, 12, 15)] // today is accepted
    [InlineData(2026, 3, 14)]
    [InlineData(1900, 1, 1)]   // lower bound is accepted
    public void Precise_date_in_range_is_complete_and_maps_to_the_exact_day(int y, int m, int d)
    {
        var choice = LastInterventionChoice.OnDate(new DateOnly(y, m, d));

        choice.IsComplete(Today).Should().BeTrue();
        var request = choice.ToRequest();
        request.Kind.Should().Be(LastIntervention.KindDate);
        request.Date.Should().Be($"{y:0000}-{m:00}-{d:00}");
        request.Year.Should().BeNull();
        request.Month.Should().BeNull();
    }
}

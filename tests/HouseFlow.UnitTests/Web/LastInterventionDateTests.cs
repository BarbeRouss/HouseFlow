using FluentAssertions;
using HouseFlow.Web.Components;

namespace HouseFlow.UnitTests.Web;

/// <summary>
/// #478: the optional « Date de la dernière intervention » of P06 (empty = no intervention, the application never guesses a date),
/// linked from src/HouseFlow.Web/Components/LastInterventionDate.cs.
/// </summary>
public class LastInterventionDateTests
{
    private static readonly DateOnly Today = new(2026, 12, 15);

    [Fact]
    public void No_date_is_valid_and_sends_nothing()
    {
        LastInterventionDate.IsValid(null, Today).Should().BeTrue();
        LastInterventionDate.ErrorKey(null, Today).Should().BeNull();
    }

    [Fact]
    public void A_date_in_the_future_is_refused()
    {
        LastInterventionDate.IsValid(Today.AddDays(1), Today).Should().BeFalse();
        LastInterventionDate.ErrorKey(Today.AddDays(1), Today).Should().Be("lastIntervention.dateFuture");
    }

    [Fact]
    public void A_date_before_1900_is_refused()
    {
        var date = new DateOnly(1899, 12, 31);

        LastInterventionDate.IsValid(date, Today).Should().BeFalse();
        LastInterventionDate.ErrorKey(date, Today).Should().Be("lastIntervention.dateTooOld");
    }

    [Theory]
    [InlineData(2026, 12, 15)] // today is accepted
    [InlineData(2026, 3, 14)]
    [InlineData(1900, 1, 1)]   // lower bound is accepted
    public void A_date_in_range_is_valid(int y, int m, int d)
    {
        var date = new DateOnly(y, m, d);

        LastInterventionDate.IsValid(date, Today).Should().BeTrue();
    }
}

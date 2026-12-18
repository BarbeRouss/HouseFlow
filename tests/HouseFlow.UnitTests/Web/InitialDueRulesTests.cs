using FluentAssertions;
using HouseFlow.Web.Rules;

namespace HouseFlow.UnitTests.Web;

/// <summary>R2 first due date and the P06 preview wording (spec example: today = 26 Sept 2026).</summary>
public class InitialDueRulesTests
{
    private static readonly DateOnly Today = new(2026, 9, 26);

    private static string Fr(string key, object? args)
    {
        var count = args?.GetType().GetProperty("count")?.GetValue(args);
        return key switch
        {
            "dates.today" => "aujourd'hui",
            "dates.overdueBy" => $"en retard de {count} j",
            "dates.inDays" => $"dans {count} j",
            _ => key,
        };
    }

    [Fact]
    public void Date_IsTheExactDayPlusPeriod()
    {
        // Chaudière, dernière intervention le 14 mars 2026, 12 mois → 14 mars 2027.
        InitialDueRules.FirstDue(InitialDueRules.KindDate, new DateOnly(2026, 3, 14), 12, Today).Should().Be(new DateOnly(2027, 3, 14));
    }

    [Fact]
    public void Date_OldEnough_IsAlreadyOverdue()
    {
        InitialDueRules.FirstDue(InitialDueRules.KindDate, new DateOnly(2020, 1, 10), 12, Today).Should().Be(new DateOnly(2021, 1, 10));
    }

    [Fact]
    public void Unknown_IsCreationPlus30Days()
    {
        InitialDueRules.FirstDue(InitialDueRules.KindUnknown, null, 12, Today).Should().Be(new DateOnly(2026, 10, 26));
    }

    [Fact]
    public void DateNotEnteredYet_FallsBackToUnknown()
    {
        InitialDueRules.FirstDue(InitialDueRules.KindDate, null, 12, Today).Should().Be(new DateOnly(2026, 10, 26));
    }

    [Fact]
    public void PreviewLabel_FollowsR4_RelativeWithin60Days_FullMonthAndYearBeyond()
    {
        // « Je ne sais pas » → creation + 30 days: « dans 30 j » (P06 mockup « Dans 30 j »).
        InitialDueRules.PreviewLabel(new DateOnly(2026, 10, 26), Today, "fr", Fr).Should().Be("dans 30 j");
        InitialDueRules.PreviewLabel(new DateOnly(2026, 11, 25), Today, "fr", Fr).Should().Be("dans 60 j");
        InitialDueRules.PreviewLabel(new DateOnly(2026, 11, 26), Today, "fr", Fr).Should().Be("novembre 2026");
        InitialDueRules.PreviewLabel(new DateOnly(2027, 3, 1), Today, "fr", Fr).Should().Be("mars 2027");
        InitialDueRules.PreviewLabel(Today, Today, "fr", Fr).Should().Be("aujourd'hui");
        InitialDueRules.PreviewLabel(new DateOnly(2026, 9, 18), Today, "fr", Fr).Should().Be("en retard de 8 j");
    }
}

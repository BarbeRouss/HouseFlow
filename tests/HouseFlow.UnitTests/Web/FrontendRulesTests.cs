using FluentAssertions;
using HouseFlow.Web.Components;
using HouseFlow.Web.Rules;

namespace HouseFlow.UnitTests.Web;

/// <summary>
/// Front-end wording and input rules (R1 status labels, R4 dates), linked from src/HouseFlow.Web/Rules. The due dates, the statuses and
/// the grid are computed by the backend alone (ADR-004): their cases live in the backend tests.
/// </summary>
public class FrontendRulesTests
{
    private static readonly DateOnly Today = new(2026, 9, 26);

    // Minimal translator mirroring the fr catalog keys used by DateFormatter.Relative.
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

    [Theory]
    [InlineData("Climatisation", "snowflake", "air")]
    [InlineData("Alarme", "siren", "safe")]
    [InlineData("Pompe hydrophore", "droplets", "water")]
    public void DeviceVisuals_GivesTheAirConditionerAlarmAndPressurePumpTheirOwnIcon(string value, string icon, string tint)
    {
        DeviceVisuals.Icon(value).Should().Be(icon);
        DeviceVisuals.Tint(value).Should().Be(tint);
    }

    [Theory]
    [InlineData("overdue", DueStatus.Overdue)]
    [InlineData("pending", DueStatus.Due)]
    [InlineData("up_to_date", DueStatus.Ok)]
    [InlineData("to_fill", DueStatus.ToFill)]
    [InlineData("no_period", DueStatus.NoPeriod)]
    [InlineData("none", DueStatus.None)]
    public void FromApi_MapsApiStatuses(string api, DueStatus expected)
    {
        StatusRules.FromApi(api).Should().Be(expected);
    }

    [Theory]
    [InlineData("whatever")]
    [InlineData("due")] // never interpreted: only the values of the contract
    [InlineData("OVERDUE")]
    [InlineData("")]
    [InlineData(null)]
    public void FromApi_UnknownStatus_ReturnsNull_SoNoBadgeIsShown(string? api)
    {
        StatusRules.FromApi(api).Should().BeNull();
    }

    [Fact]
    public void LabelKey_IsOneLabelPerState()
    {
        var states = Enum.GetValues<DueStatus>();
        states.Select(StatusRules.LabelKey).Should().OnlyHaveUniqueItems().And.HaveCount(6);
        StatusRules.LabelKey(DueStatus.ToFill).Should().Be("status.toFill");
        StatusRules.LabelKey(DueStatus.NoPeriod).Should().Be("status.noPeriod");
        StatusRules.LabelKey(DueStatus.None).Should().Be("status.none");
    }

    [Theory]
    [InlineData(DueStatus.Overdue, true)]
    [InlineData(DueStatus.Due, true)]
    [InlineData(DueStatus.Ok, true)]
    [InlineData(DueStatus.ToFill, false)]
    [InlineData(DueStatus.NoPeriod, false)]
    [InlineData(DueStatus.None, false)]
    public void HasDueDate_OnlyForTheStatesThatCountInTheFraction(DueStatus status, bool expected)
    {
        StatusRules.HasDueDate(status).Should().Be(expected);
    }

    // daysUntilDue comes from the API (negative when late, 0 on the day): the front end subtracts no date.
    [Theory]
    [InlineData(0, "aujourd'hui")]
    [InlineData(-1, "en retard de 1 j")]
    [InlineData(-24, "en retard de 24 j")]
    [InlineData(1, "dans 1 j")]
    [InlineData(12, "dans 12 j")]
    [InlineData(60, "dans 60 j")]
    [InlineData(-60, "en retard de 60 j")]
    public void Relative_WithinSixtyDays_IsRelative(int daysUntilDue, string expected)
    {
        DateFormatter.Relative(daysUntilDue, Today.AddDays(daysUntilDue), "fr", Fr).Should().Be(expected);
    }

    [Fact]
    public void Relative_BeyondSixtyDays_IsMonthAndYear_OfTheDueDate()
    {
        var due = new DateOnly(2027, 3, 10);
        DateFormatter.Relative(61, due, "fr", Fr).Should().Be("mars 2027");
        DateFormatter.Relative(61, due, "en", Fr).Should().Be("March 2027");
        // Full month name, never the abbreviation (« octobre 2026 », not « oct. 2026 »).
        DateFormatter.MonthYear(new DateOnly(2026, 10, 1), "fr").Should().Be("octobre 2026");
    }

    [Fact]
    public void Relative_BeyondSixtyDays_WithoutDueDate_StaysInDays()
    {
        DateFormatter.Relative(90, null, "fr", Fr).Should().Be("dans 90 j");
    }

    [Theory]
    [InlineData("octobre 2026", "fr", "Octobre 2026")]
    [InlineData("en retard de 8 j", "fr", "En retard de 8 j")]
    [InlineData("in 12 days", "en", "In 12 days")]
    [InlineData("", "fr", "")]
    public void Capitalize_UppercasesTheFirstLetterOnly(string text, string locale, string expected)
    {
        DateFormatter.Capitalize(text, locale).Should().Be(expected);
    }

    [Fact]
    public void Relative_OverdueBeyondSixtyDays_StaysRelative()
    {
        DateFormatter.Relative(-90, Today.AddDays(-90), "fr", Fr).Should().Be("en retard de 90 j");
    }

    [Fact]
    public void Absolute_IsLocalized()
    {
        var date = new DateOnly(2026, 10, 8);
        DateFormatter.Absolute(date, "fr").Should().Be("8 oct. 2026");
        DateFormatter.Absolute(date, "en").Should().Be("Oct 8, 2026");
    }

    [Theory]
    [InlineData("2026-10-08", 2026, 10, 8)]
    [InlineData("2026-10-08T00:00:00Z", 2026, 10, 8)]
    [InlineData("2026-10-07T22:30:00Z", 2026, 10, 7)] // a date is read by its date part: no time-zone conversion
    [InlineData("2026-10-08T23:59:59+02:00", 2026, 10, 8)]
    public void ParseDate_ReturnsTheCalendarDay_WithoutAnyTimeZoneConversion(string value, int y, int m, int d)
    {
        DateFormatter.ParseDate(value).Should().Be(new DateOnly(y, m, d));
    }

    [Fact]
    public void ParseDate_InvalidOrEmpty_ReturnsNull()
    {
        DateFormatter.ParseDate(null).Should().BeNull();
        DateFormatter.ParseDate("not a date").Should().BeNull();
    }

    [Fact]
    public void ClientToday_IsTheDateOfTheUsersOwnClock_AndGoesToTheApiAsTheTodayParameter()
    {
        try
        {
            ClientDate.TodayOverride = () => new DateOnly(2026, 10, 1);

            ClientDate.Today.Should().Be(new DateOnly(2026, 10, 1));
            ClientDate.WithToday("/api/v1/dashboard").Should().Be("/api/v1/dashboard?today=2026-10-01");
            ClientDate.WithToday("/api/v1/users/me/export?format=csv").Should().Be("/api/v1/users/me/export?format=csv&today=2026-10-01");
        }
        finally
        {
            ClientDate.TodayOverride = null;
        }
    }

    [Fact]
    public void Euros_AreLocalized()
    {
        MoneyFormatter.Euros(250m, "fr").Should().Be("250 €");
        MoneyFormatter.Euros(250.5m, "en").Should().Be("250.5 €");
    }

    [Theory]
    [InlineData(12, "maintenance.everyYears", 1)]
    [InlineData(24, "maintenance.everyYears", 2)]
    [InlineData(6, "maintenance.everyMonths", 6)]
    [InlineData(3, "maintenance.everyMonths", 3)]
    [InlineData(1, "maintenance.everyMonths", 1)]
    [InlineData(36, "maintenance.everyYears", 3)]
    [InlineData(18, "maintenance.everyMonths", 18)]
    public void IntervalMonths_InWords(int intervalMonths, string key, int count)
    {
        IntervalRules.Words(intervalMonths).Should().Be((key, count));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(6, true)]
    [InlineData(12, true)]
    [InlineData(24, true)]
    [InlineData(2, false)]
    [InlineData(7, false)]
    [InlineData(36, false)]
    [InlineData(null, false)]
    public void IntervalMonths_IsPreset_OnlyForTheFrequenciesOfTheSelect(int? intervalMonths, bool expected)
    {
        IntervalRules.IsPreset(intervalMonths).Should().Be(expected);
    }

    // #498: the anchor field follows the interval (1 month = the day alone), not the entry of the frequency list.
    [Theory]
    [InlineData(1, true)]
    [InlineData(3, false)]
    [InlineData(6, false)]
    [InlineData(12, false)]
    [InlineData(24, false)]
    [InlineData(36, false)]
    [InlineData(null, false)]
    public void IntervalMonths_AsksDayOnly_OnlyForOneMonth(int? intervalMonths, bool expected)
    {
        IntervalRules.AsksDayOnly(intervalMonths).Should().Be(expected);
    }

    // « À date fixe » date picker (#463): date typed ↔ anchor (day, month, year). The year is always sent; the backend keeps it
    // only where it places the grid (MaintenanceSchedule.NormalizeAnchorYear), so the front end holds no rule about it.
    [Theory]
    [InlineData(2026, 10, 1)]
    [InlineData(2027, 3, 31)]
    [InlineData(2028, 2, 29)]
    public void FixedDate_ToAnchor_IsTheDayMonthAndYearOfTheDate(int y, int m, int d)
    {
        IntervalRules.ToAnchor(new DateOnly(y, m, d)).Should().Be((d, m, y));
    }

    [Theory]
    // The stored anchor, in the stored year, or in the current year when the API has none (3 / 6 / 12 months).
    [InlineData(1, 10, null, 2026, 6, 15, 2026, 10, 1)]
    [InlineData(1, 3, null, 2026, 6, 15, 2026, 3, 1)]
    [InlineData(31, 1, null, 2026, 6, 15, 2026, 1, 31)]
    [InlineData(31, 4, null, 2026, 6, 15, 2026, 4, 30)]          // 31st brought back to the month's end
    [InlineData(29, 2, null, 2026, 6, 15, 2026, 2, 28)]
    [InlineData(29, 2, null, 2028, 6, 15, 2028, 2, 29)]
    [InlineData(1, 10, 2027, 2026, 6, 15, 2027, 10, 1)]          // 2 ans / Autre: the stored first occurrence
    [InlineData(15, 1, 2026, 2026, 6, 15, 2026, 1, 15)]
    [InlineData(29, 2, 2027, 2026, 6, 15, 2027, 2, 28)]          // non-leap year
    [InlineData(29, 2, 2028, 2026, 6, 15, 2028, 2, 29)]
    public void FixedDate_ToDate_ReopensTheReferenceDate(
        int day, int month, int? year, int ty, int tm, int td, int ey, int em, int ed)
    {
        IntervalRules.ToDate(day, month, year, new DateOnly(ty, tm, td)).Should().Be(new DateOnly(ey, em, ed));
    }

    [Theory]
    [InlineData(2026, 10, 1)]
    [InlineData(2027, 10, 1)]
    [InlineData(2026, 1, 15)]
    public void FixedDate_ToDate_RoundTripsToAnchor(int y, int m, int d)
    {
        var today = new DateOnly(2026, 6, 15);
        var (day, month, year) = IntervalRules.ToAnchor(new DateOnly(y, m, d));
        var back = IntervalRules.ToDate(day, month, year, today);
        IntervalRules.ToAnchor(back).Should().Be((day, month, year));
    }

    [Theory]
    [InlineData("fr", 1, "1er")]
    [InlineData("fr", 15, "15")]
    [InlineData("en", 1, "1st")]
    [InlineData("en", 2, "2nd")]
    [InlineData("en", 3, "3rd")]
    [InlineData("en", 11, "11th")]
    [InlineData("en", 22, "22nd")]
    [InlineData("en", 31, "31st")]
    public void FixedDate_OrdinalDay(string locale, int day, string expected)
    {
        IntervalRules.OrdinalDay(day, locale).Should().Be(expected);
    }

    [Fact]
    public void FixedDate_Label_IsReadable()
    {
        static string T(string key, object? args) =>
            key + ":" + string.Join(",", args?.GetType().GetProperties().Select(p => $"{p.Name}={p.GetValue(args)}") ?? []);

        IntervalRules.FixedDateLabel(1, 1, null, "fr", T).Should().Be("maintenance.fixedMonthly:day=1er");
        IntervalRules.FixedDateLabel(12, 1, 10, "fr", T).Should().Be("maintenance.fixedYearly:day=1er,month=octobre");
        IntervalRules.FixedDateLabel(12, 1, 10, "en", T).Should().Be("maintenance.fixedYearly:day=1st,month=October");
        IntervalRules.FixedDateLabel(3, 15, 1, "fr", T).Should().Be("maintenance.fixedEvery:count=3,day=15,month=janvier");
        IntervalRules.FixedDateLabel(24, 1, 10, "fr", T, anchorYear: 2027)
            .Should().Be("maintenance.fixedEveryFrom:period=maintenance.everyYears:count=2,day=1er,month=octobre,year=2027");
        IntervalRules.FixedDateLabel(18, 15, 1, "en", T, anchorYear: 2026)
            .Should().Be("maintenance.fixedEveryFrom:period=maintenance.everyMonths:count=18,day=15th,month=January,year=2026");
        // The year is said when the API sends one (it keeps it only where it places the grid); no rule here decides it.
    }
}

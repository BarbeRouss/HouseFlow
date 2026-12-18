using FluentAssertions;
using HouseFlow.Web.Components;
using HouseFlow.Web.Rules;

namespace HouseFlow.UnitTests.Web;

/// <summary>Front-end R1 (status) and R4 (dates) rules, linked from src/HouseFlow.Web/Rules.</summary>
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
    [InlineData(-1, 12, DueStatus.Overdue)]
    [InlineData(0, 12, DueStatus.Due)]
    [InlineData(37, 12, DueStatus.Due)]   // 10 % d'un an = 37 j
    [InlineData(38, 12, DueStatus.Ok)]
    [InlineData(10, 3, DueStatus.Due)]    // 10 % d'un trimestre (92 j) = 10 j
    [InlineData(11, 3, DueStatus.Ok)]
    [InlineData(3, 1, DueStatus.Due)]     // 10 % d'un mois (30 j) = 3 j
    [InlineData(4, 1, DueStatus.Ok)]
    public void Compute_AppliesTenPercentOfPeriodWindow(int offsetDays, int months, DueStatus expected)
    {
        StatusRules.Compute(Today.AddDays(offsetDays), Today, months).Should().Be(expected);
    }

    [Theory]
    [InlineData("overdue", DueStatus.Overdue)]
    [InlineData("pending", DueStatus.Due)]
    [InlineData("up_to_date", DueStatus.Ok)]
    public void FromApi_MapsApiStatuses(string api, DueStatus expected)
    {
        StatusRules.FromApi(api).Should().Be(expected);
    }

    [Fact]
    public void FromApi_UnknownStatus_ReturnsNull()
    {
        StatusRules.FromApi("whatever").Should().BeNull();
    }

    [Fact]
    public void MostUrgent_ReturnsWorstStatus()
    {
        StatusRules.MostUrgent(new[] { DueStatus.Ok, DueStatus.Overdue, DueStatus.Due }).Should().Be(DueStatus.Overdue);
        StatusRules.MostUrgent(Array.Empty<DueStatus>()).Should().BeNull();
    }

    [Theory]
    [InlineData(0, "aujourd'hui")]
    [InlineData(-24, "en retard de 24 j")]
    [InlineData(12, "dans 12 j")]
    [InlineData(60, "dans 60 j")]
    [InlineData(-60, "en retard de 60 j")]
    public void Relative_WithinSixtyDays_IsRelative(int offsetDays, string expected)
    {
        DateFormatter.Relative(Today.AddDays(offsetDays), Today, "fr", Fr).Should().Be(expected);
    }

    [Fact]
    public void Relative_BeyondSixtyDays_IsMonthAndYear()
    {
        DateFormatter.Relative(new DateOnly(2027, 3, 10), Today, "fr", Fr).Should().Be("mars 2027");
        DateFormatter.Relative(new DateOnly(2027, 3, 10), Today, "en", Fr).Should().Be("March 2027");
        // Full month name, never the abbreviation (« octobre 2026 », not « oct. 2026 »).
        DateFormatter.MonthYear(new DateOnly(2026, 10, 1), "fr").Should().Be("octobre 2026");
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
        DateFormatter.Relative(Today.AddDays(-90), Today, "fr", Fr).Should().Be("en retard de 90 j");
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

    [Theory]
    [InlineData(1, false)]
    [InlineData(3, false)]
    [InlineData(6, false)]
    [InlineData(12, false)]
    [InlineData(4, false)]
    [InlineData(24, true)]
    [InlineData(18, true)]
    [InlineData(7, true)]
    [InlineData(120, true)]
    public void UsesAnchorYear_OnlyWhen12IsNotAMultipleOfTheInterval(int intervalMonths, bool expected)
    {
        IntervalRules.UsesAnchorYear(intervalMonths).Should().Be(expected);
    }

    [Fact]
    public void IntervalMonths_NextDue_MirrorsTheApi()
    {
        var done = new DateOnly(2026, 3, 1);
        IntervalRules.NextDue(done, 12).Should().Be(new DateOnly(2027, 3, 1));
        IntervalRules.NextDue(done, 6).Should().Be(new DateOnly(2026, 9, 1));
        IntervalRules.NextDue(done, 18).Should().Be(new DateOnly(2027, 9, 1));
    }

    // « À date fixe » (#294): the same cases as MaintenanceFixedDateScheduleTests on the backend.
    private static DateOnly Fixed(DateOnly done, int intervalMonths, int day, int? month = null) =>
        IntervalRules.NextDue(done, intervalMonths, "FixedDate", day, month);

    [Theory]
    [InlineData(1, 1, null, 2026, 9, 29, 2026, 11, 1)]
    [InlineData(1, 1, null, 2026, 10, 5, 2026, 11, 1)]
    [InlineData(1, 1, null, 2026, 10, 3, 2026, 11, 1)]
    [InlineData(1, 1, null, 2026, 12, 31, 2027, 2, 1)]
    [InlineData(1, 15, null, 2026, 6, 30, 2026, 8, 15)]   // tie: the upcoming occurrence is covered
    [InlineData(1, 15, null, 2026, 6, 29, 2026, 7, 15)]
    [InlineData(12, 1, 10, 2026, 6, 15, 2027, 10, 1)]
    [InlineData(12, 1, 10, 2026, 3, 15, 2026, 10, 1)]       // more than half a year early: covers last October
    [InlineData(12, 1, 10, 2026, 11, 20, 2027, 10, 1)]
    [InlineData(1, 31, null, 2027, 2, 20, 2027, 3, 31)]
    [InlineData(1, 31, null, 2027, 3, 25, 2027, 4, 30)]
    [InlineData(1, 31, null, 2028, 2, 20, 2028, 3, 31)]
    [InlineData(12, 29, 2, 2027, 3, 10, 2028, 2, 29)]
    [InlineData(12, 29, 2, 2028, 3, 10, 2029, 2, 28)]
    [InlineData(3, 1, 11, 2026, 11, 20, 2027, 2, 1)]
    [InlineData(3, 1, 11, 2026, 12, 20, 2027, 5, 1)]
    [InlineData(3, 1, 11, 2026, 6, 15, 2026, 8, 1)]
    [InlineData(6, 10, 3, 2026, 3, 12, 2026, 9, 10)]
    [InlineData(6, 10, 3, 2026, 8, 1, 2027, 3, 10)]
    public void FixedDate_NextDue_MirrorsTheApi(
        int intervalMonths, int day, int? month, int y, int m, int d, int ey, int em, int ed)
    {
        Fixed(new DateOnly(y, m, d), intervalMonths, day, month).Should().Be(new DateOnly(ey, em, ed));
    }

    // 2 ans / Autre: same cases as YearGrid_NextDue_IsTheOccurrenceAfterTheOneCovered on the backend.
    [Theory]
    [InlineData(24, 1, 10, 2027, 2026, 3, 1, 2027, 10, 1)]
    [InlineData(24, 1, 10, 2027, 2027, 9, 20, 2029, 10, 1)]
    [InlineData(24, 1, 10, 2027, 2026, 12, 1, 2029, 10, 1)]
    [InlineData(24, 1, 10, 2028, 2027, 9, 20, 2028, 10, 1)]
    [InlineData(24, 1, 1, 2026, 2027, 1, 1, 2030, 1, 1)]
    [InlineData(24, 10, 3, 2020, 2026, 6, 15, 2028, 3, 10)]
    [InlineData(18, 15, 1, 2026, 2026, 2, 1, 2027, 7, 15)]
    [InlineData(18, 15, 1, 2026, 2027, 7, 10, 2029, 1, 15)]
    [InlineData(18, 15, 1, 2026, 2029, 1, 20, 2030, 7, 15)]
    [InlineData(4, 31, 10, 2026, 2026, 11, 10, 2027, 2, 28)]
    [InlineData(4, 31, 10, 2026, 2027, 3, 1, 2027, 6, 30)]
    [InlineData(4, 31, 10, 2026, 2027, 12, 15, 2028, 2, 29)]
    [InlineData(12, 1, 10, 2026, 2026, 6, 15, 2027, 10, 1)]
    [InlineData(3, 1, 11, 2026, 2026, 12, 20, 2027, 5, 1)]
    public void FixedDate_YearGrid_MirrorsTheApi(
        int intervalMonths, int day, int month, int year, int y, int m, int d, int ey, int em, int ed)
    {
        IntervalRules.NextDue(new DateOnly(y, m, d), intervalMonths, "FixedDate", day, month, year)
            .Should().Be(new DateOnly(ey, em, ed));
    }

    [Fact]
    public void FixedDate_YearGrid_FirstDue_MirrorsTheApiWithoutHistory()
    {
        var today = new DateOnly(2026, 6, 1); // + 30 days = July 1
        InitialDueRules.FirstDueFixedDate("Unknown", null, 24, 1, 10, today, anchorYear: 2027).Should().Be(new DateOnly(2027, 10, 1));
        InitialDueRules.FirstDueFixedDate("Unknown", null, 18, 15, 1, today, anchorYear: 2026).Should().Be(new DateOnly(2027, 7, 15));
        InitialDueRules.FirstDueFixedDate("Date", new DateOnly(2026, 3, 14), 24, 1, 10, today, anchorYear: 2027).Should().Be(new DateOnly(2027, 10, 1));
    }

    // « À date fixe » date picker (#463): date typed ↔ anchor (day, month, year).
    [Theory]
    [InlineData(3, 2026, 10, 1, 1, 10, null)]
    [InlineData(6, 2027, 3, 31, 31, 3, null)]
    [InlineData(12, 2026, 10, 1, 1, 10, null)]
    [InlineData(12, 2027, 10, 1, 1, 10, null)]   // the year does not change the grid
    [InlineData(12, 2028, 2, 29, 29, 2, null)]
    [InlineData(24, 2027, 10, 1, 1, 10, 2027)]  // the year sets the phase
    [InlineData(18, 2026, 1, 15, 15, 1, 2026)]
    public void FixedDate_ToAnchor_KeepsTheYearOnlyForTheYearGrids(
        int intervalMonths, int y, int m, int d, int day, int month, int? year)
    {
        IntervalRules.ToAnchor(new DateOnly(y, m, d), intervalMonths).Should().Be((day, month, year));
    }

    [Fact]
    public void FixedDate_ToAnchor_GivesTheSameDueDateForEquivalentAnchors()
    {
        var done = new DateOnly(2026, 6, 15);
        DateOnly Due(DateOnly picked, int intervalMonths)
        {
            var (day, month, year) = IntervalRules.ToAnchor(picked, intervalMonths);
            return IntervalRules.NextDue(done, intervalMonths, "FixedDate", day, month, year);
        }
        Due(new DateOnly(2026, 10, 1), 12).Should().Be(Due(new DateOnly(2027, 10, 1), 12)).And.Be(new DateOnly(2027, 10, 1));
        Due(new DateOnly(2026, 11, 1), 3).Should().Be(Due(new DateOnly(2031, 11, 1), 3));
        Due(new DateOnly(2027, 10, 1), 24).Should().NotBe(Due(new DateOnly(2028, 10, 1), 24));
    }

    [Theory]
    // 3 / 6 / 12 months: the next grid occurrence from today (the stored anchor has no year).
    [InlineData(12, 1, 10, null, 2026, 6, 15, 2026, 10, 1)]
    [InlineData(12, 1, 3, null, 2026, 6, 15, 2027, 3, 1)]
    [InlineData(12, 15, 6, null, 2026, 6, 15, 2026, 6, 15)]                  // today counts
    [InlineData(3, 1, 11, null, 2026, 6, 15, 2026, 8, 1)]
    [InlineData(6, 10, 3, null, 2026, 6, 15, 2026, 9, 10)]
    [InlineData(3, 31, 1, null, 2026, 2, 10, 2026, 4, 30)]               // 31st brought back to the month's end
    [InlineData(12, 29, 2, null, 2026, 1, 10, 2026, 2, 28)]
    // 2 ans / Autre: the stored first occurrence.
    [InlineData(24, 1, 10, 2027, 2026, 6, 15, 2027, 10, 1)]
    [InlineData(18, 15, 1, 2026, 2026, 6, 15, 2026, 1, 15)]
    [InlineData(24, 29, 2, 2027, 2026, 6, 15, 2027, 2, 28)]                // non-leap year
    [InlineData(24, 29, 2, 2028, 2026, 6, 15, 2028, 2, 29)]
    public void FixedDate_ToDate_ReopensTheReferenceDate(
        int intervalMonths, int day, int month, int? year, int ty, int tm, int td, int ey, int em, int ed)
    {
        IntervalRules.ToDate(day, month, year, intervalMonths, new DateOnly(ty, tm, td))
            .Should().Be(new DateOnly(ey, em, ed));
    }

    [Fact]
    public void FixedDate_ToDate_OfA3MonthGridIsTheSameGrid()
    {
        // Anchored in November, shown on its next occurrence (1 August): re-saving that date keeps the same occurrences.
        var today = new DateOnly(2026, 6, 15);
        var shown = IntervalRules.ToDate(1, 11, null, 3, today);
        shown.Should().Be(new DateOnly(2026, 8, 1));
        var (day, month, year) = IntervalRules.ToAnchor(shown, 3);
        var done = new DateOnly(2026, 12, 20);
        IntervalRules.NextDue(done, 3, "FixedDate", day, month, year)
            .Should().Be(IntervalRules.NextDue(done, 3, "FixedDate", 1, 11));
    }

    [Theory]
    [InlineData(12, 2026, 10, 1)]
    [InlineData(24, 2027, 10, 1)]
    [InlineData(18, 2026, 1, 15)]
    public void FixedDate_ToDate_RoundTripsToAnchor(int intervalMonths, int y, int m, int d)
    {
        var today = new DateOnly(2026, 6, 15);
        var (day, month, year) = IntervalRules.ToAnchor(new DateOnly(y, m, d), intervalMonths);
        var back = IntervalRules.ToDate(day, month, year, intervalMonths, today);
        IntervalRules.ToAnchor(back, intervalMonths).Should().Be((day, month, year));
    }

    [Fact]
    public void FixedDate_AfterLastTime_KeepsThePeriodArithmetic()
    {
        IntervalRules.NextDue(new DateOnly(2026, 9, 29), 1, "AfterLastTime", null, null)
            .Should().Be(new DateOnly(2026, 10, 29));
    }

    [Fact]
    public void FixedDate_FirstDue_MirrorsTheApiWithoutHistory()
    {
        var today = new DateOnly(2026, 6, 1); // + 30 days = July 1
        // A date old enough leaves the next grid occurrence in the past: the type is overdue straight away.
        InitialDueRules.FirstDueFixedDate("Date", new DateOnly(2020, 1, 10), 12, 1, 10, today).Should().Be(new DateOnly(2020, 10, 1));
        InitialDueRules.FirstDueFixedDate("Unknown", null, 1, 15, null, today).Should().Be(new DateOnly(2026, 7, 15));
        InitialDueRules.FirstDueFixedDate("Unknown", null, 1, 1, null, today).Should().Be(new DateOnly(2026, 7, 1));
        InitialDueRules.FirstDueFixedDate("Unknown", null, 12, 1, 10, today).Should().Be(new DateOnly(2026, 10, 1));
        InitialDueRules.FirstDueFixedDate("Date", new DateOnly(2026, 5, 10), 1, 1, null, today).Should().Be(new DateOnly(2026, 6, 1)); // May 10 is nearest to May 1 (covered) → next grid day Jun 1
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
        // A 12-month interval stored with a year is a plain « 1 an »: the year is not needed, so it is not said.
        IntervalRules.FixedDateLabel(12, 1, 10, "fr", T, anchorYear: 2026).Should().Be("maintenance.fixedYearly:day=1er,month=octobre");
    }
}

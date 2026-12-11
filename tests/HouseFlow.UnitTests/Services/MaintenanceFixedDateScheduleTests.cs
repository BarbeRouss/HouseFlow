using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.Services;
using HouseFlow.Core.Entities;
using HouseFlow.UnitTests.Validation;

namespace HouseFlow.UnitTests.Services;

/// <summary>
/// « À date fixe » (issue #294): due dates on a calendar grid, whatever the real date of the last record.
/// The same cases are replayed client-side in <c>FrontendRulesTests</c> (PeriodicityRules) — keep both in step.
/// </summary>
public class MaintenanceFixedDateScheduleTests
{
    // 2026-06-15 10:00 UTC = 12:00 in Paris.
    private readonly MaintenanceCalculatorService _sut =
        new(new FixedTimeProvider(new DateTimeOffset(2026, 6, 15, 10, 0, 0, TimeSpan.Zero)));

    private static DateTime Date(int y, int m, int d) => new(y, m, d, 0, 0, 0, DateTimeKind.Utc);

    private static MaintenanceSchedule Fixed(Periodicity periodicity, int day, int? month = null) =>
        new(periodicity, null, null, ScheduleMode.FixedDate, day, month);

    // 2 ans / Autre: the grid starts at the first occurrence (day, month, year).
    private static MaintenanceSchedule FixedFrom(Periodicity periodicity, int day, int month, int year, int? customMonths = null) =>
        new(periodicity, null, customMonths, ScheduleMode.FixedDate, day, month, year);

    private static MaintenanceTypeSnapshot Snapshot(
        MaintenanceSchedule schedule, DateTime createdAt, DateTime? baseline = null, DateTime? last = null) =>
        new(Guid.NewGuid(), "Type", schedule.Periodicity, schedule.CustomDays, schedule.CustomMonths,
            schedule.Mode, schedule.AnchorDay, schedule.AnchorMonth, schedule.AnchorYear, Guid.NewGuid(), createdAt, baseline, last);

    #region Next due date after a record

    [Theory]
    [InlineData(2026, 9, 29, 2026, 11, 1)] // done early: covers Oct 1, next is Nov 1
    [InlineData(2026, 10, 5, 2026, 11, 1)] // done late: still covers Oct 1
    [InlineData(2026, 10, 3, 2026, 11, 1)] // several occurrences missed (Jul-Sep): one record catches up, nothing is claimed back
    [InlineData(2026, 10, 1, 2026, 11, 1)] // done on the occurrence itself
    [InlineData(2026, 12, 31, 2027, 2, 1)] // one day before Jan 1: covers it
    public void Monthly_OnTheFirst_IsDueTheOccurrenceAfterTheOneCovered(int y, int m, int d, int ey, int em, int ed)
    {
        _sut.CalculateNextDueDate(Snapshot(Fixed(Periodicity.Monthly, 1), Date(2025, 1, 1), last: Date(y, m, d)))
            .Should().Be(Date(ey, em, ed));
    }

    [Fact]
    public void Monthly_TieBetweenTwoOccurrences_CoversTheUpcomingOne()
    {
        // Occurrences Jun 15 and Jul 15: Jun 30 is 15 days from each → the upcoming (Jul 15) is covered → due Aug 15.
        Fixed(Periodicity.Monthly, 15).NextDue(Date(2026, 6, 30)).Should().Be(Date(2026, 8, 15));
        // One day earlier it is closer to Jun 15 → due Jul 15.
        Fixed(Periodicity.Monthly, 15).NextDue(Date(2026, 6, 29)).Should().Be(Date(2026, 7, 15));
    }

    [Theory]
    [InlineData(2026, 6, 15, 2027, 10, 1)] // less than half a year early: covers the coming Oct 1
    [InlineData(2026, 3, 15, 2026, 10, 1)] // more than half a year early: covers last Oct 1 (overdue) → due this Oct 1
    [InlineData(2026, 10, 1, 2027, 10, 1)]
    [InlineData(2026, 11, 20, 2027, 10, 1)]
    public void Annual_AnchoredOnOctober1(int y, int m, int d, int ey, int em, int ed)
    {
        Fixed(Periodicity.Annual, 1, 10).NextDue(Date(y, m, d)).Should().Be(Date(ey, em, ed));
    }

    [Theory]
    [InlineData(2027, 2, 20, 2027, 3, 31)] // Feb has 28 days: the 31st becomes the 28th, without drift afterwards
    [InlineData(2027, 3, 1, 2027, 3, 31)]
    [InlineData(2027, 3, 25, 2027, 4, 30)] // closer to Mar 31 → covers it → due Apr 30 (30-day month)
    [InlineData(2028, 2, 20, 2028, 3, 31)] // leap year: Feb 29
    public void Monthly_AnchoredOn31_FallsOnTheLastDayOfShortMonths(int y, int m, int d, int ey, int em, int ed)
    {
        Fixed(Periodicity.Monthly, 31).NextDue(Date(y, m, d)).Should().Be(Date(ey, em, ed));
    }

    [Fact]
    public void Annual_AnchoredOnFeb29_UsesFeb28InCommonYearsAndFeb29InLeapYears()
    {
        var schedule = Fixed(Periodicity.Annual, 29, 2);
        schedule.NextDue(Date(2027, 3, 10)).Should().Be(Date(2028, 2, 29)); // covers 2027-02-28
        schedule.NextDue(Date(2028, 3, 10)).Should().Be(Date(2029, 2, 28)); // covers 2028-02-29
    }

    [Theory]
    [InlineData(2026, 11, 20, 2027, 2, 1)]  // grid Nov 1, Feb 1, May 1, Aug 1: crosses into the next year
    [InlineData(2026, 12, 20, 2027, 5, 1)]  // Feb 1 (43 days) is closer than Nov 1 (49 days) → covers Feb 1
    [InlineData(2026, 6, 15, 2026, 8, 1)]   // May 1 (45 days) is closer than Aug 1 (47 days) → covers May 1
    public void Quarterly_AnchoredInNovember_FollowsTheGridAcrossYears(int y, int m, int d, int ey, int em, int ed)
    {
        Fixed(Periodicity.Quarterly, 1, 11).NextDue(Date(y, m, d)).Should().Be(Date(ey, em, ed));
    }

    [Fact]
    public void Semestrial_AnchoredInMarch_GridIsMarchAndSeptember()
    {
        var schedule = Fixed(Periodicity.Semestrial, 10, 3);
        schedule.NextDue(Date(2026, 3, 12)).Should().Be(Date(2026, 9, 10));
        schedule.NextDue(Date(2026, 8, 1)).Should().Be(Date(2027, 3, 10)); // covers Sep 10
    }

    [Fact]
    public void ARecordIgnoresTimeOfDay()
    {
        Fixed(Periodicity.Monthly, 1).NextDue(new DateTime(2026, 9, 29, 23, 30, 0, DateTimeKind.Utc)).Should().Be(Date(2026, 11, 1));
    }

    #endregion

    #region 2 ans and Autre (anchor year)

    // Mirrored by FixedDate_YearGrid_MirrorsTheApi in FrontendRulesTests: keep both lists identical.
    [Theory]
    // Every 2 years from 1 October 2027: 2025-10-01, 2027-10-01, 2029-10-01…
    [InlineData(Periodicity.Biennial, null, 1, 10, 2027, 2026, 3, 1, 2027, 10, 1)]   // covers 2025-10-01 (151 days) → 2027-10-01
    [InlineData(Periodicity.Biennial, null, 1, 10, 2027, 2027, 9, 20, 2029, 10, 1)]  // covers 2027-10-01 → 2029-10-01
    [InlineData(Periodicity.Biennial, null, 1, 10, 2027, 2026, 12, 1, 2029, 10, 1)]  // 2027-10-01 is nearer (304 days) than 2025-10-01 (426)
    // The year, not only the month, places the grid: from 2028 the occurrences are 2026-10-01, 2028-10-01…
    [InlineData(Periodicity.Biennial, null, 1, 10, 2028, 2027, 9, 20, 2028, 10, 1)]
    // Tie between two occurrences (730 days apart): the upcoming one is covered
    [InlineData(Periodicity.Biennial, null, 1, 1, 2026, 2027, 1, 1, 2030, 1, 1)]
    // Missed occurrences are not claimed back: one record, one step
    [InlineData(Periodicity.Biennial, null, 10, 3, 2020, 2026, 6, 15, 2028, 3, 10)]
    // Autre, 18 months from 15 January 2026: 2026-01-15, 2027-07-15, 2029-01-15, 2030-07-15…
    [InlineData(Periodicity.Custom, 18, 15, 1, 2026, 2026, 2, 1, 2027, 7, 15)]
    [InlineData(Periodicity.Custom, 18, 15, 1, 2026, 2027, 7, 10, 2029, 1, 15)]
    [InlineData(Periodicity.Custom, 18, 15, 1, 2026, 2029, 1, 20, 2030, 7, 15)]
    // Autre, 4 months from 31 October 2026: the 31st falls back on the last day of short months
    [InlineData(Periodicity.Custom, 4, 31, 10, 2026, 2026, 11, 10, 2027, 2, 28)]
    [InlineData(Periodicity.Custom, 4, 31, 10, 2026, 2027, 3, 1, 2027, 6, 30)]
    [InlineData(Periodicity.Custom, 4, 31, 10, 2026, 2027, 12, 15, 2028, 2, 29)]
    // Autre, 12 or 3 months is the same grid as 1 an or 3 mois
    [InlineData(Periodicity.Custom, 12, 1, 10, 2026, 2026, 6, 15, 2027, 10, 1)]
    [InlineData(Periodicity.Custom, 3, 1, 11, 2026, 2026, 12, 20, 2027, 5, 1)]
    public void YearGrid_NextDue_IsTheOccurrenceAfterTheOneCovered(
        Periodicity periodicity, int? customMonths, int day, int month, int year, int y, int m, int d, int ey, int em, int ed)
    {
        FixedFrom(periodicity, day, month, year, customMonths).NextDue(Date(y, m, d)).Should().Be(Date(ey, em, ed));
    }

    [Fact]
    public void YearGrid_NeverDone_FollowsTheGrid()
    {
        var created = new DateTime(2026, 6, 1, 8, 0, 0, DateTimeKind.Utc);
        var unknown = _sut.NoHistoryBaseline(created, olderThanKnown: false); // creation + 30 days = 2026-07-01
        var older = _sut.NoHistoryBaseline(created, olderThanKnown: true);
        var biennial = FixedFrom(Periodicity.Biennial, 1, 10, 2027);
        var custom = FixedFrom(Periodicity.Custom, 15, 1, 2026, customMonths: 18);

        _sut.CalculateNextDueDate(Snapshot(biennial, created, unknown)).Should().Be(Date(2027, 10, 1));
        _sut.CalculateNextDueDate(Snapshot(custom, created, unknown)).Should().Be(Date(2027, 7, 15));
        _sut.CalculateNextDueDate(Snapshot(biennial, created, older)).Should().Be(Date(2026, 6, 1)); // « Plus ancien »: overdue at once
    }

    [Fact]
    public void YearGrid_StatusWindow_IsTenPercentOfTheGapToTheNextOccurrence()
    {
        // Every 2 years from 2026-07-01; done 2024-06-20 covers 2024-07-01 → due 2026-07-01, 16 days after "today" (2026-06-15).
        // The window is 10 % of 731 days (2026-07-01 → 2028-07-01) = 74 days: pending.
        var snapshot = Snapshot(FixedFrom(Periodicity.Biennial, 1, 7, 2026), Date(2020, 1, 1), last: Date(2024, 6, 20));

        var result = _sut.CalculateMaintenanceTypeWithStatus(snapshot);

        result.NextDueDate.Should().Be(Date(2026, 7, 1));
        result.Status.Should().Be("pending");
        result.AnchorYear.Should().Be(2026);
        result.CustomMonths.Should().BeNull();
    }

    #endregion

    #region No history

    [Fact]
    public void NeverDone_Older_IsOverdueRightAway_OnTheCreationDay()
    {
        var created = new DateTime(2026, 6, 10, 8, 0, 0, DateTimeKind.Utc);
        var snapshot = Snapshot(Fixed(Periodicity.Monthly, 1), created, baseline: _sut.NoHistoryBaseline(created, olderThanKnown: true));

        _sut.CalculateNextDueDate(snapshot).Should().Be(Date(2026, 6, 10));
    }

    [Fact]
    public void NeverDone_Unknown_IsDueOnTheFirstOccurrenceFromCreationPlus30Days()
    {
        var created = new DateTime(2026, 6, 1, 8, 0, 0, DateTimeKind.Utc); // + 30 days = Jul 1
        var baseline = _sut.NoHistoryBaseline(created, olderThanKnown: false);

        _sut.CalculateNextDueDate(Snapshot(Fixed(Periodicity.Monthly, 15), created, baseline)).Should().Be(Date(2026, 7, 15));
        _sut.CalculateNextDueDate(Snapshot(Fixed(Periodicity.Monthly, 1), created, baseline)).Should().Be(Date(2026, 7, 1)); // on the grid: kept
        _sut.CalculateNextDueDate(Snapshot(Fixed(Periodicity.Annual, 1, 10), created, baseline)).Should().Be(Date(2026, 10, 1));
    }

    [Fact]
    public void NeverDone_LegacyRowWithoutBaseline_UsesCreationPlus30DaysToo()
    {
        var created = new DateTime(2026, 6, 1, 8, 0, 0, DateTimeKind.Utc);

        _sut.CalculateNextDueDate(Snapshot(Fixed(Periodicity.Monthly, 15), created, baseline: null)).Should().Be(Date(2026, 7, 15));
    }

    [Fact]
    public void AfterLastTime_NeverDone_IsUnchanged()
    {
        var created = new DateTime(2026, 6, 1, 8, 0, 0, DateTimeKind.Utc);
        var schedule = new MaintenanceSchedule(Periodicity.Monthly, null, null);

        _sut.CalculateNextDueDate(Snapshot(schedule, created, baseline: Date(2026, 7, 1))).Should().Be(Date(2026, 7, 1));
    }

    #endregion

    #region Status window

    [Theory]
    [InlineData(4, "pending")]     // Jul 1 → Aug 1 = 31 days, 10 % = 3.1 → 4 days
    [InlineData(5, "up_to_date")]
    [InlineData(0, "pending")]
    [InlineData(-1, "overdue")]
    public void Monthly_WindowIsTenPercentOfTheGapToTheNextOccurrence(int daysBeforeDue, string expected)
    {
        var due = Date(2026, 7, 1);
        _sut.CalculateStatus(due, due.AddDays(-daysBeforeDue), Fixed(Periodicity.Monthly, 1)).Should().Be(expected);
    }

    [Theory]
    [InlineData(37, "pending")]    // Oct 1 2026 → Oct 1 2027 = 365 days, 10 % = 36.5 → 37 days
    [InlineData(38, "up_to_date")]
    public void Annual_WindowIsTenPercentOfTheYear(int daysBeforeDue, string expected)
    {
        var due = Date(2026, 10, 1);
        _sut.CalculateStatus(due, due.AddDays(-daysBeforeDue), Fixed(Periodicity.Annual, 1, 10)).Should().Be(expected);
    }

    [Fact]
    public void Summarize_CountsFixedDateTypesWithTheirOwnDueDate()
    {
        // Done Jun 3 → covers Jun 1 → due Jul 1 (16 days after Jun 15): up to date.
        var fixedType = Snapshot(Fixed(Periodicity.Monthly, 1), Date(2026, 1, 1), last: Date(2026, 6, 3));
        // « Après la dernière fois » monthly done May 3: due Jun 3, already past.
        var rolling = Snapshot(new MaintenanceSchedule(Periodicity.Monthly, null, null), Date(2026, 1, 1), last: Date(2026, 5, 3));

        var summary = _sut.Summarize([fixedType, rolling]);

        summary.Total.Should().Be(2);
        summary.UpToDate.Should().Be(1);
        summary.Overdue.Should().Be(1);
    }

    [Fact]
    public void CalculateMaintenanceTypeWithStatus_CarriesTheScheduleAndTheFixedDueDate()
    {
        var snapshot = Snapshot(Fixed(Periodicity.Annual, 1, 10), Date(2020, 1, 1), last: Date(2026, 3, 15));

        var result = _sut.CalculateMaintenanceTypeWithStatus(snapshot);

        result.ScheduleMode.Should().Be(ScheduleMode.FixedDate);
        result.AnchorDay.Should().Be(1);
        result.AnchorMonth.Should().Be(10);
        result.NextDueDate.Should().Be(Date(2026, 10, 1));
        result.Status.Should().Be("up_to_date");
    }

    #endregion

    #region Validation

    [Theory]
    [InlineData(Periodicity.Monthly, 1, null)]
    [InlineData(Periodicity.Monthly, 31, null)]
    [InlineData(Periodicity.Quarterly, 15, 11)]
    [InlineData(Periodicity.Semestrial, 1, 3)]
    [InlineData(Periodicity.Annual, 1, 10)]
    [InlineData(Periodicity.Annual, 29, 2)] // accepted, brought back to the 28th in common years
    [InlineData(Periodicity.Annual, 31, 12)]
    public void Validate_FixedDate_AcceptsAConsistentAnchor(Periodicity periodicity, int day, int? month)
    {
        var act = () => MaintenanceSchedule.Validate(periodicity, null, null, ScheduleMode.FixedDate, day, month);

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(Periodicity.Custom, 1, null)]    // no interval, no month
    [InlineData(Periodicity.Biennial, 1, 1)]     // year missing
    [InlineData(Periodicity.Annual, null, 10)]   // day missing
    [InlineData(Periodicity.Annual, 1, null)]    // month missing
    [InlineData(Periodicity.Quarterly, 1, null)] // month missing
    [InlineData(Periodicity.Monthly, 1, 3)]      // month forbidden in monthly
    [InlineData(Periodicity.Annual, 30, 2)]      // 30 February
    [InlineData(Periodicity.Annual, 31, 4)]      // 31 April
    [InlineData(Periodicity.Monthly, 0, null)]
    [InlineData(Periodicity.Monthly, 32, null)]
    [InlineData(Periodicity.Annual, 1, 13)]
    public void Validate_FixedDate_RejectsAnInconsistentAnchor(Periodicity periodicity, int? day, int? month)
    {
        var act = () => MaintenanceSchedule.Validate(periodicity, null, null, ScheduleMode.FixedDate, day, month);

        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(Periodicity.Biennial, null, 1, 10, 2027)]
    [InlineData(Periodicity.Biennial, null, 29, 2, 2028)]
    [InlineData(Periodicity.Custom, 18, 15, 1, 2026)]
    [InlineData(Periodicity.Custom, 12, 1, 10, 2026)]  // even at 12 months: one rule, the year is always required
    [InlineData(Periodicity.Custom, 1, 1, 1, 2000)]
    [InlineData(Periodicity.Custom, 120, 31, 12, 2100)]
    public void Validate_FixedDate_AcceptsABiennialOrCustomGridWithItsYear(
        Periodicity periodicity, int? customMonths, int day, int month, int year)
    {
        var act = () => MaintenanceSchedule.Validate(periodicity, null, customMonths, ScheduleMode.FixedDate, day, month, year);

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(Periodicity.Biennial, null, null, 1, 10, null)]  // year missing
    [InlineData(Periodicity.Biennial, null, null, 1, null, 2027)] // month missing
    [InlineData(Periodicity.Biennial, null, null, null, 10, 2027)] // day missing
    [InlineData(Periodicity.Biennial, null, null, 1, 10, 1999)]  // year out of range
    [InlineData(Periodicity.Biennial, null, null, 1, 10, 2101)]
    [InlineData(Periodicity.Biennial, null, null, 30, 2, 2027)]  // 30 February
    [InlineData(Periodicity.Biennial, null, 24, 1, 10, 2027)]    // customMonths only exists for Custom
    [InlineData(Periodicity.Custom, null, null, 1, 10, 2027)]    // interval missing
    [InlineData(Periodicity.Custom, 0, null, 1, 10, 2027)]       // interval below 1
    [InlineData(Periodicity.Custom, 18, null, 1, 10, null)]      // year missing
    [InlineData(Periodicity.Custom, 18, 90, 1, 10, 2027)]        // legacy days refused
    [InlineData(Periodicity.Custom, null, 90, 1, 10, 2027)]      // legacy days: no calendar grid
    [InlineData(Periodicity.Custom, 18, null, 1, null, 2027)]    // month missing
    [InlineData(Periodicity.Annual, null, null, 1, 10, 2027)]    // a year only exists for 2 ans / Autre
    [InlineData(Periodicity.Semestrial, null, null, 1, 3, 2027)]
    [InlineData(Periodicity.Quarterly, null, null, 1, 3, 2027)]
    [InlineData(Periodicity.Monthly, null, null, 1, null, 2027)]
    public void Validate_FixedDate_RejectsAnInconsistentYearOrInterval(
        Periodicity periodicity, int? customMonths, int? customDays, int? day, int? month, int? year)
    {
        var act = () => MaintenanceSchedule.Validate(periodicity, customDays, customMonths, ScheduleMode.FixedDate, day, month, year);

        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(Periodicity.Biennial)]
    [InlineData(Periodicity.Custom)]
    [InlineData(Periodicity.Annual)]
    [InlineData(Periodicity.None)]
    public void Validate_NoFixedDate_RejectsAYear(Periodicity periodicity)
    {
        var act = () => MaintenanceSchedule.Validate(periodicity, null, null, ScheduleMode.AfterLastTime, null, null, 2027);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void GridMonths_CoversEveryGridPeriodicity()
    {
        MaintenanceSchedule.GridMonths(Periodicity.Monthly).Should().Be(1);
        MaintenanceSchedule.GridMonths(Periodicity.Annual).Should().Be(12);
        MaintenanceSchedule.GridMonths(Periodicity.Biennial).Should().Be(24);
        MaintenanceSchedule.GridMonths(Periodicity.Custom, 18).Should().Be(18);
        MaintenanceSchedule.GridMonths(Periodicity.Custom).Should().BeNull();   // legacy interval in days: no grid
        MaintenanceSchedule.GridMonths(Periodicity.None).Should().BeNull();
    }

    [Fact]
    public void Validate_FixedDate_RejectsACustomInterval()
    {
        var act = () => MaintenanceSchedule.Validate(Periodicity.Monthly, null, 2, ScheduleMode.FixedDate, 1, null);

        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(null, 3)]
    public void Validate_AfterLastTime_RejectsAnyAnchor(int? day, int? month)
    {
        var act = () => MaintenanceSchedule.Validate(Periodicity.Annual, null, null, ScheduleMode.AfterLastTime, day, month);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Validate_AfterLastTime_AcceptsNoAnchor_EvenCustom()
    {
        var act = () => MaintenanceSchedule.Validate(Periodicity.Custom, null, 18, ScheduleMode.AfterLastTime, null, null);

        act.Should().NotThrow();
    }

    #endregion
}

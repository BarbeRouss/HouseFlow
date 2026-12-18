using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.Services;
using HouseFlow.Core.Entities;
using HouseFlow.UnitTests.Common;

namespace HouseFlow.UnitTests.Services;

/// <summary>
/// « À date fixe » (issue #294): due dates on a calendar grid, whatever the real date of the last record.
/// The front end holds no copy of these rules (ADR-004): it asks <c>POST /maintenances/preview</c> (see <c>MaintenancePreviewTests</c>).
/// </summary>
public class MaintenanceFixedDateScheduleTests
{
    // « Today » is 2026-06-15, as sent by the caller.
    private readonly MaintenanceCalculatorService _sut = new(new FixedBusinessDate(new DateOnly(2026, 6, 15)));

    private static DateOnly Date(int y, int m, int d) => new(y, m, d);

    private static MaintenanceSchedule Fixed(int intervalMonths, int day, int? month = null) =>
        new(intervalMonths, ScheduleMode.FixedDate, day, month);

    // 2 ans / Autre: the grid starts at the first occurrence (day, month, year).
    private static MaintenanceSchedule FixedFrom(int intervalMonths, int day, int month, int year) =>
        new(intervalMonths, ScheduleMode.FixedDate, day, month, year);

    private static MaintenanceSnapshot Snapshot(
        MaintenanceSchedule schedule, DateOnly createdAt, DateOnly? last = null) =>
        new(Guid.NewGuid(), "Type", schedule.IntervalMonths,
            schedule.Mode, schedule.AnchorDay, schedule.AnchorMonth, schedule.AnchorYear, Guid.NewGuid(),
            createdAt.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), last);

    #region Next due date after a record

    [Theory]
    [InlineData(2026, 9, 29, 2026, 11, 1)] // done early: covers Oct 1, next is Nov 1
    [InlineData(2026, 10, 5, 2026, 11, 1)] // done late: still covers Oct 1
    [InlineData(2026, 10, 3, 2026, 11, 1)] // several occurrences missed (Jul-Sep): one record catches up, nothing is claimed back
    [InlineData(2026, 10, 1, 2026, 11, 1)] // done on the occurrence itself
    [InlineData(2026, 12, 31, 2027, 2, 1)] // one day before Jan 1: covers it
    public void Monthly_OnTheFirst_IsDueTheOccurrenceAfterTheOneCovered(int y, int m, int d, int ey, int em, int ed)
    {
        _sut.CalculateNextDueDate(Snapshot(Fixed(1, 1), Date(2025, 1, 1), last: Date(y, m, d)))
            .Should().Be(Date(ey, em, ed));
    }

    [Fact]
    public void Monthly_TieBetweenTwoOccurrences_CoversTheUpcomingOne()
    {
        // Occurrences Jun 15 and Jul 15: Jun 30 is 15 days from each → the upcoming (Jul 15) is covered → due Aug 15.
        Fixed(1, 15).NextDue(Date(2026, 6, 30)).Should().Be(Date(2026, 8, 15));
        // One day earlier it is closer to Jun 15 → due Jul 15.
        Fixed(1, 15).NextDue(Date(2026, 6, 29)).Should().Be(Date(2026, 7, 15));
    }

    [Theory]
    [InlineData(2026, 6, 15, 2027, 10, 1)] // less than half a year early: covers the coming Oct 1
    [InlineData(2026, 3, 15, 2026, 10, 1)] // more than half a year early: covers last Oct 1 (overdue) → due this Oct 1
    [InlineData(2026, 10, 1, 2027, 10, 1)]
    [InlineData(2026, 11, 20, 2027, 10, 1)]
    public void Annual_AnchoredOnOctober1(int y, int m, int d, int ey, int em, int ed)
    {
        Fixed(12, 1, 10).NextDue(Date(y, m, d)).Should().Be(Date(ey, em, ed));
    }

    [Theory]
    [InlineData(2027, 2, 20, 2027, 3, 31)] // Feb has 28 days: the 31st becomes the 28th, without drift afterwards
    [InlineData(2027, 3, 1, 2027, 3, 31)]
    [InlineData(2027, 3, 25, 2027, 4, 30)] // closer to Mar 31 → covers it → due Apr 30 (30-day month)
    [InlineData(2028, 2, 20, 2028, 3, 31)] // leap year: Feb 29
    public void Monthly_AnchoredOn31_FallsOnTheLastDayOfShortMonths(int y, int m, int d, int ey, int em, int ed)
    {
        Fixed(1, 31).NextDue(Date(y, m, d)).Should().Be(Date(ey, em, ed));
    }

    [Fact]
    public void Annual_AnchoredOnFeb29_UsesFeb28InCommonYearsAndFeb29InLeapYears()
    {
        var schedule = Fixed(12, 29, 2);
        schedule.NextDue(Date(2027, 3, 10)).Should().Be(Date(2028, 2, 29)); // covers 2027-02-28
        schedule.NextDue(Date(2028, 3, 10)).Should().Be(Date(2029, 2, 28)); // covers 2028-02-29
    }

    [Theory]
    [InlineData(2026, 11, 20, 2027, 2, 1)]  // grid Nov 1, Feb 1, May 1, Aug 1: crosses into the next year
    [InlineData(2026, 12, 20, 2027, 5, 1)]  // Feb 1 (43 days) is closer than Nov 1 (49 days) → covers Feb 1
    [InlineData(2026, 6, 15, 2026, 8, 1)]   // May 1 (45 days) is closer than Aug 1 (47 days) → covers May 1
    public void Every3Months_AnchoredInNovember_FollowsTheGridAcrossYears(int y, int m, int d, int ey, int em, int ed)
    {
        Fixed(3, 1, 11).NextDue(Date(y, m, d)).Should().Be(Date(ey, em, ed));
    }

    [Fact]
    public void Every6Months_AnchoredInMarch_GridIsMarchAndSeptember()
    {
        var schedule = Fixed(6, 10, 3);
        schedule.NextDue(Date(2026, 3, 12)).Should().Be(Date(2026, 9, 10));
        schedule.NextDue(Date(2026, 8, 1)).Should().Be(Date(2027, 3, 10)); // covers Sep 10
    }

    #endregion

    #region 2 ans and Autre (anchor year)

    // Mirrored by FixedDate_YearGrid_MirrorsTheApi in FrontendRulesTests: keep both lists identical.
    [Theory]
    // Every 2 years from 1 October 2027: 2025-10-01, 2027-10-01, 2029-10-01…
    [InlineData(24, 1, 10, 2027, 2026, 3, 1, 2027, 10, 1)]   // covers 2025-10-01 (151 days) → 2027-10-01
    [InlineData(24, 1, 10, 2027, 2027, 9, 20, 2029, 10, 1)]  // covers 2027-10-01 → 2029-10-01
    [InlineData(24, 1, 10, 2027, 2026, 12, 1, 2029, 10, 1)]  // 2027-10-01 is nearer (304 days) than 2025-10-01 (426)
    // The year, not only the month, places the grid: from 2028 the occurrences are 2026-10-01, 2028-10-01…
    [InlineData(24, 1, 10, 2028, 2027, 9, 20, 2028, 10, 1)]
    // Tie between two occurrences (730 days apart): the upcoming one is covered
    [InlineData(24, 1, 1, 2026, 2027, 1, 1, 2030, 1, 1)]
    // Missed occurrences are not claimed back: one record, one step
    [InlineData(24, 10, 3, 2020, 2026, 6, 15, 2028, 3, 10)]
    // Autre, 18 months from 15 January 2026: 2026-01-15, 2027-07-15, 2029-01-15, 2030-07-15…
    [InlineData(18, 15, 1, 2026, 2026, 2, 1, 2027, 7, 15)]
    [InlineData(18, 15, 1, 2026, 2027, 7, 10, 2029, 1, 15)]
    [InlineData(18, 15, 1, 2026, 2029, 1, 20, 2030, 7, 15)]
    // Autre, 4 months from 31 October 2026: the 31st falls back on the last day of short months
    [InlineData(4, 31, 10, 2026, 2026, 11, 10, 2027, 2, 28)]
    [InlineData(4, 31, 10, 2026, 2027, 3, 1, 2027, 6, 30)]
    [InlineData(4, 31, 10, 2026, 2027, 12, 15, 2028, 2, 29)]
    // Autre, 12 or 3 months is the same grid as 1 an or 3 mois (a year is then not needed: see the migration and NormalizeAnchorYear)
    [InlineData(12, 1, 10, 2026, 2026, 6, 15, 2027, 10, 1)]
    [InlineData(3, 1, 11, 2026, 2026, 12, 20, 2027, 5, 1)]
    public void YearGrid_NextDue_IsTheOccurrenceAfterTheOneCovered(
        int intervalMonths, int day, int month, int year, int y, int m, int d, int ey, int em, int ed)
    {
        FixedFrom(intervalMonths, day, month, year).NextDue(Date(y, m, d)).Should().Be(Date(ey, em, ed));
    }

    [Fact]
    public void YearGrid_NeverDone_FollowsTheGridFromToday()
    {
        // Today is 2026-06-15; the grid only places the dates, the creation date plays no part.
        var created = Date(2026, 6, 1);
        var everyTwoYears = FixedFrom(24, 1, 10, 2027);
        var every18Months = FixedFrom(18, 15, 1, 2026);

        _sut.CalculateNextDueDate(Snapshot(everyTwoYears, created)).Should().Be(Date(2027, 10, 1));
        _sut.CalculateNextDueDate(Snapshot(every18Months, created)).Should().Be(Date(2027, 7, 15));
    }

    [Fact]
    public void YearGrid_StatusWindow_IsTenPercentOfTheGapToTheNextOccurrence()
    {
        // Every 2 years from 2026-07-01; done 2024-06-20 covers 2024-07-01 → due 2026-07-01, 16 days after "today" (2026-06-15).
        // The window is 10 % of 731 days (2026-07-01 → 2028-07-01) = 74 days: pending.
        var snapshot = Snapshot(FixedFrom(24, 1, 7, 2026), Date(2020, 1, 1), last: Date(2024, 6, 20));

        var result = _sut.CalculateMaintenanceWithStatus(snapshot);

        result.NextDueDate.Should().Be(Date(2026, 7, 1));
        result.Status.Should().Be("pending");
        result.AnchorYear.Should().Be(2026);
        result.IntervalMonths.Should().Be(24);
    }

    #endregion

    #region No intervention (#478: the application never guesses a date)

    // First grid date on or after today (today included).
    [Theory]
    [InlineData(2026, 12, 18, 2027, 1, 9)]   // every month on the 9th, 18 December → 9 January (not « in 53 days »)
    [InlineData(2026, 12, 9, 2026, 12, 9)]   // today is on the grid: today itself
    [InlineData(2026, 12, 8, 2026, 12, 9)]
    [InlineData(2026, 12, 10, 2027, 1, 9)]
    [InlineData(2027, 1, 9, 2027, 1, 9)]
    public void Monthly_OnTheNinth_NoIntervention_IsTheFirstGridDateFromToday(int y, int m, int d, int ey, int em, int ed)
    {
        Fixed(1, 9).FirstOccurrenceOnOrAfter(Date(y, m, d)).Should().Be(Date(ey, em, ed));
    }

    [Theory]
    [InlineData(2027, 2, 1, 2027, 2, 28)]    // 31st falls back on the last day of a short month
    [InlineData(2028, 2, 1, 2028, 2, 29)]    // …a leap year
    [InlineData(2026, 4, 1, 2026, 4, 30)]
    [InlineData(2026, 4, 30, 2026, 4, 30)]
    [InlineData(2026, 5, 1, 2026, 5, 31)]
    public void Monthly_OnThe31st_NoIntervention_FallsBackOnTheLastDayOfShortMonths(int y, int m, int d, int ey, int em, int ed)
    {
        Fixed(1, 31).FirstOccurrenceOnOrAfter(Date(y, m, d)).Should().Be(Date(ey, em, ed));
    }

    [Theory]
    [InlineData(2026, 12, 18, 2027, 2, 28)]  // 29 February is brought back to the 28th in non-leap years
    [InlineData(2027, 2, 28, 2027, 2, 28)]
    [InlineData(2027, 3, 1, 2028, 2, 29)]    // …and kept in a leap year
    public void Yearly_On29February_NoIntervention_IsTheFirstGridDateFromToday(int y, int m, int d, int ey, int em, int ed)
    {
        Fixed(12, 29, 2).FirstOccurrenceOnOrAfter(Date(y, m, d)).Should().Be(Date(ey, em, ed));
    }

    [Theory]
    [InlineData(2026, 6, 15, 2027, 10, 1)]   // every 2 years from 1 October 2027
    [InlineData(2027, 10, 1, 2027, 10, 1)]
    [InlineData(2027, 10, 2, 2029, 10, 1)]
    public void TwoYearGrid_NoIntervention_IsTheFirstGridDateFromToday(int y, int m, int d, int ey, int em, int ed)
    {
        FixedFrom(24, 1, 10, 2027).FirstOccurrenceOnOrAfter(Date(y, m, d)).Should().Be(Date(ey, em, ed));
    }

    [Theory]
    [InlineData(2026, 6, 15, 2027, 7, 15)]   // « Autre »: every 18 months from 15 January 2026 → 15 Jan 2026, 15 Jul 2027, 15 Jan 2029…
    [InlineData(2027, 7, 16, 2029, 1, 15)]
    public void OtherInterval_NoIntervention_IsTheFirstGridDateFromToday(int y, int m, int d, int ey, int em, int ed)
    {
        FixedFrom(18, 15, 1, 2026).FirstOccurrenceOnOrAfter(Date(y, m, d)).Should().Be(Date(ey, em, ed));
    }

    [Fact]
    public void NeverDone_PastReferenceDate_OnlyPlacesTheGrid_ItDoesNotMakeTheTypeLate()
    {
        // Every month on the 9th created on 18 December whatever the reference date typed: first date is 9 January.
        var sut = new MaintenanceCalculatorService(new FixedBusinessDate(Date(2026, 12, 18)));
        var snapshot = Snapshot(Fixed(1, 9), Date(2026, 12, 18));

        sut.CalculateNextDueDate(snapshot).Should().Be(Date(2027, 1, 9));
        sut.CalculateMaintenanceWithStatus(snapshot).Status.Should().Be("up_to_date");
    }

    [Fact]
    public void NeverDone_OnTheGridToday_IsDueToday_NotLate()
    {
        var sut = new MaintenanceCalculatorService(new FixedBusinessDate(Date(2026, 12, 9)));
        var result = sut.CalculateMaintenanceWithStatus(Snapshot(Fixed(1, 9), Date(2026, 12, 1)));

        result.NextDueDate.Should().Be(Date(2026, 12, 9));
        result.Status.Should().Be("pending");
    }

    [Fact]
    public void NeverDone_PeriodEndOfGrid_OneRecordCatchesUpAllMissedDates()
    {
        // Several dates missed (Jul–Sep): a single record covers the nearest one, the next date follows, no backlog.
        var sut = new MaintenanceCalculatorService(new FixedBusinessDate(Date(2026, 10, 3)));
        var snapshot = Snapshot(Fixed(1, 1), Date(2026, 1, 1), last: Date(2026, 10, 3));

        sut.CalculateNextDueDate(snapshot).Should().Be(Date(2026, 11, 1));
        sut.Summarize(new[] { snapshot }).Overdue.Should().Be(0);
    }

    [Fact]
    public void AfterLastTime_NeverDone_HasNoDueDate()
    {
        var snapshot = Snapshot(new MaintenanceSchedule(1), Date(2026, 6, 1));

        _sut.CalculateNextDueDate(snapshot).Should().BeNull();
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
        _sut.CalculateStatus(due, due.AddDays(-daysBeforeDue), Fixed(1, 1)).Should().Be(expected);
    }

    [Theory]
    [InlineData(37, "pending")]    // Oct 1 2026 → Oct 1 2027 = 365 days, 10 % = 36.5 → 37 days
    [InlineData(38, "up_to_date")]
    public void Annual_WindowIsTenPercentOfTheYear(int daysBeforeDue, string expected)
    {
        var due = Date(2026, 10, 1);
        _sut.CalculateStatus(due, due.AddDays(-daysBeforeDue), Fixed(12, 1, 10)).Should().Be(expected);
    }

    [Fact]
    public void Summarize_CountsFixedDateTypesWithTheirOwnDueDate()
    {
        // Done Jun 3 → covers Jun 1 → due Jul 1 (16 days after Jun 15): up to date.
        var fixedType = Snapshot(Fixed(1, 1), Date(2026, 1, 1), last: Date(2026, 6, 3));
        // « Après la dernière fois » monthly done May 3: due Jun 3, already past.
        var rolling = Snapshot(new MaintenanceSchedule(1), Date(2026, 1, 1), last: Date(2026, 5, 3));

        var summary = _sut.Summarize([fixedType, rolling]);

        summary.Total.Should().Be(2);
        summary.UpToDate.Should().Be(1);
        summary.Overdue.Should().Be(1);
    }

    [Fact]
    public void CalculateMaintenanceWithStatus_CarriesTheScheduleAndTheFixedDueDate()
    {
        var snapshot = Snapshot(Fixed(12, 1, 10), Date(2020, 1, 1), last: Date(2026, 3, 15));

        var result = _sut.CalculateMaintenanceWithStatus(snapshot);

        result.ScheduleMode.Should().Be(ScheduleMode.FixedDate);
        result.AnchorDay.Should().Be(1);
        result.AnchorMonth.Should().Be(10);
        result.NextDueDate.Should().Be(Date(2026, 10, 1));
        result.Status.Should().Be("up_to_date");
    }

    #endregion

    #region Validation

    [Theory]
    [InlineData(1, 1, null)]
    [InlineData(1, 31, null)]
    [InlineData(3, 15, 11)]
    [InlineData(6, 1, 3)]
    [InlineData(12, 1, 10)]
    [InlineData(12, 29, 2)] // accepted, brought back to the 28th in common years
    [InlineData(12, 31, 12)]
    [InlineData(4, 1, 5)]   // a divisor of 12 other than the presets: the month is enough
    public void Validate_FixedDate_AcceptsAConsistentAnchor(int intervalMonths, int day, int? month)
    {
        var act = () => MaintenanceSchedule.Validate(intervalMonths, ScheduleMode.FixedDate, day, month);

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(12, null, 10)]   // day missing
    [InlineData(12, 1, null)]    // month missing
    [InlineData(3, 1, null)]     // month missing
    [InlineData(1, 1, 3)]        // month forbidden for one month
    [InlineData(12, 30, 2)]      // 30 February
    [InlineData(12, 31, 4)]      // 31 April
    [InlineData(1, 0, null)]
    [InlineData(1, 32, null)]
    [InlineData(12, 1, 13)]
    public void Validate_FixedDate_RejectsAnInconsistentAnchor(int intervalMonths, int? day, int? month)
    {
        var act = () => MaintenanceSchedule.Validate(intervalMonths, ScheduleMode.FixedDate, day, month);

        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(24, 1, 10, 2027)]
    [InlineData(24, 29, 2, 2028)]
    [InlineData(18, 15, 1, 2026)]
    [InlineData(7, 1, 1, 2026)]
    [InlineData(5, 1, 1, 2000)]
    [InlineData(120, 31, 12, 2100)] // 10 years: 12 is not a multiple of it
    public void Validate_FixedDate_AcceptsAGridThatNeedsItsYear(int intervalMonths, int day, int month, int year)
    {
        var act = () => MaintenanceSchedule.Validate(intervalMonths, ScheduleMode.FixedDate, day, month, year);

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(24, 1, 10, null)]  // year missing
    [InlineData(24, 1, null, 2027)] // month missing
    [InlineData(24, null, 10, 2027)] // day missing
    [InlineData(24, 1, 10, 1999)]  // year out of range
    [InlineData(24, 1, 10, 2101)]
    [InlineData(24, 30, 2, 2027)]  // 30 February
    [InlineData(18, 1, 10, null)]  // year missing
    [InlineData(18, 1, null, 2027)] // month missing
    [InlineData(12, 1, 10, 2027)]  // 12 is a multiple of the interval: no year (it is dropped before, see NormalizeAnchorYear)
    [InlineData(6, 1, 3, 2027)]
    [InlineData(3, 1, 3, 2027)]
    [InlineData(1, 1, null, 2027)]
    public void Validate_FixedDate_RejectsAnInconsistentYear(int intervalMonths, int? day, int? month, int? year)
    {
        var act = () => MaintenanceSchedule.Validate(intervalMonths, ScheduleMode.FixedDate, day, month, year);

        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(121)]
    [InlineData(1000)]
    public void Validate_IntervalOutOfRange_IsRefused_InBothModes(int intervalMonths)
    {
        var rolling = () => MaintenanceSchedule.Validate(intervalMonths, ScheduleMode.AfterLastTime, null, null);
        var fixedDate = () => MaintenanceSchedule.Validate(intervalMonths, ScheduleMode.FixedDate, 1, 1, 2026);

        rolling.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("intervalMonths");
        fixedDate.Should().Throw<InvalidOperationException>().Which.Message.Should().Contain("intervalMonths");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(120)]
    public void Validate_IntervalBounds_AreAccepted(int intervalMonths)
    {
        var act = () => MaintenanceSchedule.Validate(intervalMonths, ScheduleMode.AfterLastTime, null, null);

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(24)]
    [InlineData(12)]
    [InlineData(7)]
    public void Validate_NoFixedDate_RejectsAYear(int intervalMonths)
    {
        var act = () => MaintenanceSchedule.Validate(intervalMonths, ScheduleMode.AfterLastTime, null, null, 2027);

        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(6, false)]
    [InlineData(12, false)]
    [InlineData(5, true)]
    [InlineData(7, true)]
    [InlineData(18, true)]
    [InlineData(24, true)]
    [InlineData(120, true)]
    public void UsesAnchorYear_IsTrueExactlyWhen12IsNotAMultipleOfTheInterval(int intervalMonths, bool expected)
    {
        MaintenanceSchedule.UsesAnchorYear(intervalMonths).Should().Be(expected);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(12, true)]
    [InlineData(24, true)]
    public void UsesAnchorMonth_IsTrueForEveryIntervalLongerThanOneMonth(int intervalMonths, bool expected)
    {
        MaintenanceSchedule.UsesAnchorMonth(intervalMonths).Should().Be(expected);
    }

    [Theory]
    [InlineData(12, ScheduleMode.FixedDate, 2026, null)]    // a 12-month interval stored with a year: the year is dropped
    [InlineData(3, ScheduleMode.FixedDate, 2027, null)]
    [InlineData(1, ScheduleMode.FixedDate, 2027, null)]
    [InlineData(24, ScheduleMode.FixedDate, 2027, 2027)]    // needed: kept
    [InlineData(7, ScheduleMode.FixedDate, 2027, 2027)]
    [InlineData(12, ScheduleMode.AfterLastTime, 2027, 2027)] // not a fixed date: left for Validate to refuse
    [InlineData(null, ScheduleMode.FixedDate, 2027, 2027)]   // no interval: left for Validate to refuse
    [InlineData(12, ScheduleMode.FixedDate, null, null)]
    public void NormalizeAnchorYear_DropsAYearTheIntervalDoesNotNeed(int? intervalMonths, ScheduleMode mode, int? year, int? expected)
    {
        MaintenanceSchedule.NormalizeAnchorYear(intervalMonths, mode, year).Should().Be(expected);
    }

    [Theory]
    [InlineData(12, 1, 10)]
    [InlineData(6, 1, 4)]
    [InlineData(1, 31, null)]
    public void IntervalDividing12_HasTheSameGridWithOrWithoutItsYear(int intervalMonths, int day, int? month)
    {
        // The migration drops the year stored with a 3, 6 or 12-month interval: the due dates must not move.
        var withYear = new MaintenanceSchedule(intervalMonths, ScheduleMode.FixedDate, day, month, 2027);
        var withoutYear = new MaintenanceSchedule(intervalMonths, ScheduleMode.FixedDate, day, month);

        foreach (var done in new[] { Date(2026, 3, 15), Date(2027, 9, 20), Date(2028, 12, 31), Date(2031, 1, 1) })
            withoutYear.NextDue(done).Should().Be(withYear.NextDue(done));
    }

    [Theory]
    [InlineData(1, 1, null)]
    [InlineData(3, 1, 3)]
    [InlineData(7, 1, 1)]
    public void Validate_AfterLastTime_RejectsAnyAnchor(int intervalMonths, int? day, int? month)
    {
        var act = () => MaintenanceSchedule.Validate(intervalMonths, ScheduleMode.AfterLastTime, day, month);

        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(18)]
    [InlineData(24)]
    public void Validate_AfterLastTime_AcceptsNoAnchor_AnyInterval(int intervalMonths)
    {
        var act = () => MaintenanceSchedule.Validate(intervalMonths, ScheduleMode.AfterLastTime, null, null);

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(1, "2026-03-31", "2026-04-30")]
    [InlineData(3, "2026-11-30", "2027-02-28")]
    [InlineData(7, "2026-01-15", "2026-08-15")]
    [InlineData(12, "2024-02-29", "2025-02-28")]
    [InlineData(24, "2024-02-29", "2026-02-28")]
    [InlineData(120, "2026-06-15", "2036-06-15")]
    public void AfterLastTime_NextDue_AddsCalendarMonths(int intervalMonths, string done, string expected)
    {
        new MaintenanceSchedule(intervalMonths).NextDue(DateOnly.Parse(done)).Should().Be(DateOnly.Parse(expected));
    }

    #endregion
}

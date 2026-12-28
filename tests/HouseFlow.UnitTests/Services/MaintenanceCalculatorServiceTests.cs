using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.Services;
using HouseFlow.Core.Entities;
using HouseFlow.UnitTests.Common;

namespace HouseFlow.UnitTests.Services;

public class MaintenanceCalculatorServiceTests
{
    // "Today" is the day the caller sends (#480): 2026-06-15, with no time and no time zone.
    private static readonly DateOnly Today = Date(2026, 6, 15);
    private readonly MaintenanceCalculatorService _sut = new(new FixedBusinessDate(Today));

    private static DateOnly Date(int y, int m, int d) => new(y, m, d);

    private static DateTime Instant(int y, int m, int d, int hour = 0, int minute = 0) => new(y, m, d, hour, minute, 0, DateTimeKind.Utc);

    #region CalculateNextDueDate (R2: last date + interval)

    [Fact]
    public void CalculateNextDueDate_Annual_AddsOneYear()
    {
        new MaintenanceSchedule(12).NextDue(Date(2024, 3, 15)).Should().Be(Date(2025, 3, 15));
    }

    [Fact]
    public void CalculateNextDueDate_24Months_AddsTwoYears()
    {
        new MaintenanceSchedule(24).NextDue(Date(2024, 3, 15)).Should().Be(Date(2026, 3, 15));
    }

    [Fact]
    public void CalculateNextDueDate_6Months_AddsSixMonths()
    {
        new MaintenanceSchedule(6).NextDue(Date(2024, 3, 15)).Should().Be(Date(2024, 9, 15));
    }

    [Fact]
    public void CalculateNextDueDate_3Months_AddsThreeMonths()
    {
        new MaintenanceSchedule(3).NextDue(Date(2024, 3, 15)).Should().Be(Date(2024, 6, 15));
    }

    [Fact]
    public void CalculateNextDueDate_Monthly_AddsOneMonth()
    {
        new MaintenanceSchedule(1).NextDue(Date(2024, 3, 15)).Should().Be(Date(2024, 4, 15));
    }

    [Fact]
    public void CalculateNextDueDate_18Months_AddsCalendarMonths()
    {
        new MaintenanceSchedule(18).NextDue(Date(2024, 3, 15))
            .Should().Be(Date(2025, 9, 15));
    }

    [Fact]
    public void CalculateNextDueDate_LeapYear_Feb29_AnnualGoesToFeb28()
    {
        new MaintenanceSchedule(12).NextDue(Date(2024, 2, 29)).Should().Be(Date(2025, 2, 28));
    }

    #endregion

    #region CalculateNextDueDate (R2: no intervention — the application never guesses a date)

    [Fact]
    public void CalculateNextDueDate_AfterLastTimeWithoutIntervention_IsNull_ToFill()
    {
        // « À renseigner »: whatever the creation date, there is no due date (no creation + 30 days any more).
        var snapshot = Snapshot(12, createdAt: Date(2026, 6, 1), last: null);

        _sut.CalculateNextDueDate(snapshot).Should().BeNull();
        snapshot.NeedsFirstIntervention.Should().BeTrue();
        snapshot.HasDueDate.Should().BeFalse();
    }

    [Fact]
    public void CalculateNextDueDate_NoPeriod_IsNull_NotToFill()
    {
        var snapshot = Snapshot(null, last: null);

        _sut.CalculateNextDueDate(snapshot).Should().BeNull();
        snapshot.NeedsFirstIntervention.Should().BeFalse();
        snapshot.HasDueDate.Should().BeFalse();
    }

    [Fact]
    public void CalculateNextDueDate_FixedDateWithoutIntervention_IsTheGridFromToday()
    {
        // Every month on the 9th, today 15 June: 9 July. Not « to fill »: the grid gives a date.
        var snapshot = Snapshot(1, last: null) with { ScheduleMode = ScheduleMode.FixedDate, AnchorDay = 9 };

        _sut.CalculateNextDueDate(snapshot).Should().Be(Date(2026, 7, 9));
        snapshot.NeedsFirstIntervention.Should().BeFalse();
        snapshot.HasDueDate.Should().BeTrue();
    }

    [Fact]
    public void CalculateNextDueDate_WithIntervention_IsLastPlusPeriod()
    {
        var snapshot = Snapshot(12, createdAt: Date(2026, 1, 1), last: Date(2026, 3, 1));
        _sut.CalculateNextDueDate(snapshot).Should().Be(Date(2027, 3, 1));
    }

    #endregion

    #region CalculateStatus (R1)

    private string StatusOf(DateOnly due, DateOnly today, int intervalMonths = 12)
        => _sut.CalculateStatus(due, today, new MaintenanceSchedule(intervalMonths));

    [Fact]
    public void CalculateStatus_Yesterday_IsOverdue()
    {
        StatusOf(Today.AddDays(-1), Today).Should().Be("overdue");
    }

    [Fact]
    public void CalculateStatus_Today_IsPending()
    {
        StatusOf(Today, Today).Should().Be("pending");
    }

    [Theory]
    [InlineData(12, 36, "pending")]      // 10 % de 365 j = 37 j
    [InlineData(12, 37, "pending")]
    [InlineData(12, 38, "up_to_date")]
    [InlineData(3, 10, "pending")]   // 10 % de 92 j (1er mars → 1er juin) = 10 j
    [InlineData(3, 11, "up_to_date")]
    [InlineData(1, 4, "pending")]      // 10 % de ~31 j = 4 j
    [InlineData(1, 5, "up_to_date")]
    public void CalculateStatus_WindowIsTenPercentOfPeriod(int intervalMonths, int daysAway, string expected)
    {
        // Échéance fixée au 1er mars 2027 : mois de 31 j, trimestre de 92 j, année de 365 j.
        var due = Date(2027, 3, 1);
        StatusOf(due, due.AddDays(-daysAway), intervalMonths).Should().Be(expected);
    }

    [Fact]
    public void Today_IsTheDateTheCallerSent_NotAClockOfTheServer()
    {
        var sut = new MaintenanceCalculatorService(new FixedBusinessDate(Date(2026, 6, 16)));
        sut.Today.Should().Be(Date(2026, 6, 16));
    }

    [Fact]
    public void MidnightOfTheCaller_ChangesTheStatusAndNothingElse()
    {
        // The due date stays the same: only « today » moves, at the caller's midnight.
        var due = Date(2026, 6, 15);
        var snapshot = Snapshot(12, last: Date(2025, 6, 15));
        var business = new FixedBusinessDate(Date(2026, 6, 15));
        var sut = new MaintenanceCalculatorService(business);

        var before = sut.CalculateMaintenanceWithStatus(snapshot);
        business.Today = Date(2026, 6, 16); // the caller's midnight passes
        var after = sut.CalculateMaintenanceWithStatus(snapshot);

        before.Status.Should().Be("pending", "due today is not late yet");
        after.Status.Should().Be("overdue");
        before.NextDueDate.Should().Be(due);
        after.NextDueDate.Should().Be(due);
    }

    [Theory]
    // Spring DST change (29 March 2026) and autumn one (25 October 2026): a calendar day has no length, so nothing moves.
    [InlineData("2026-02-28", "2026-03-28", "pending")]   // due 28 March
    [InlineData("2026-02-28", "2026-03-29", "overdue")]   // the day the clocks go forward
    [InlineData("2026-02-28", "2026-03-30", "overdue")]
    [InlineData("2026-09-25", "2026-10-25", "pending")]   // due 25 October, the day the clocks go back
    [InlineData("2026-09-25", "2026-10-26", "overdue")]
    public void StatusAcrossADaylightSavingChange_IsNeverShiftedByADay(string lastDone, string today, string expected)
    {
        var snapshot = Snapshot(1, last: DateOnly.Parse(lastDone));
        var sut = new MaintenanceCalculatorService(new FixedBusinessDate(DateOnly.Parse(today)));

        sut.CalculateMaintenanceWithStatus(snapshot).Status.Should().Be(expected);
    }

    [Fact]
    public void NextDueDate_AcrossTheDaylightSavingChange_StaysOnTheSameCalendarDay()
    {
        new MaintenanceSchedule(1).NextDue(Date(2026, 2, 28)).Should().Be(Date(2026, 3, 28));
        new MaintenanceSchedule(1).NextDue(Date(2026, 3, 29)).Should().Be(Date(2026, 4, 29));
        new MaintenanceSchedule(12).NextDue(Date(2025, 10, 25)).Should().Be(Date(2026, 10, 25));
    }

    #endregion

    #region Summarize (R1 aggregate, R3 counters)

    [Fact]
    public void Summarize_NoTypes_StatusNone()
    {
        var result = _sut.Summarize(Array.Empty<MaintenanceSnapshot>());

        result.Status.Should().Be("none");
        result.Total.Should().Be(0);
        result.UpToDate.Should().Be(0);
    }

    [Fact]
    public void Summarize_AllUpToDate()
    {
        var result = _sut.Summarize(new[]
        {
            Snapshot(12, last: Today.AddMonths(-1)),
            Snapshot(12, last: Today.AddMonths(-2)),
        });

        result.Status.Should().Be("up_to_date");
        result.UpToDate.Should().Be(2);
        result.Total.Should().Be(2);
    }

    [Fact]
    public void Summarize_MixedStatuses_CountsEachSeparately_WorstWins()
    {
        var result = _sut.Summarize(new[]
        {
            Snapshot(12, last: Today.AddMonths(-1)),       // up to date
            Snapshot(1, last: Today.AddMonths(-1).AddDays(2)), // due in 2 days → pending
            Snapshot(1, last: Today.AddMonths(-3)),      // overdue
            Snapshot(12, last: null), // « À renseigner »: counted nowhere
            Snapshot(null, last: null) // « Sans période »: counted nowhere
        });

        result.Status.Should().Be("overdue");
        result.Overdue.Should().Be(1);
        result.Pending.Should().Be(1);
        result.UpToDate.Should().Be(1);
        result.Total.Should().Be(3); // « À renseigner » and « Sans période » are in no counter
        result.ToFill.Should().Be(1); // …« À renseigner » is only tallied apart (#510)
    }

    [Fact]
    public void Summarize_NoType_HasNothingToFill()
    {
        var result = _sut.Summarize(Array.Empty<MaintenanceSnapshot>());

        result.Status.Should().Be("none");
        result.ToFill.Should().Be(0);
    }

    [Fact]
    public void Summarize_OnlyNoPeriodTypes_HasNoStatus_NothingToFill()
    {
        var result = _sut.Summarize(new[] { Snapshot(null, last: null), Snapshot(null, last: Today.AddMonths(-1)) });

        result.Status.Should().Be("no_period");
        result.NoPeriod.Should().Be(2);
        result.Total.Should().Be(0);
        result.ToFill.Should().Be(0);
    }

    [Fact]
    public void Summarize_NoPeriodAndToFillTypesWithoutStatus_CountsOnlyTheToFillOnes()
    {
        var result = _sut.Summarize(new[] { Snapshot(null, last: null), Snapshot(12, last: null) });

        result.Status.Should().Be("to_fill"); // « À renseigner » ranks above « Sans période »
        result.NoPeriod.Should().Be(1);
        result.Total.Should().Be(0);
        result.ToFill.Should().Be(1);
    }

    [Fact]
    public void Summarize_ToFillWithDatedType_KeepsTheStatusAndTotal()
    {
        var withToFill = _sut.Summarize(new[] { Snapshot(12, last: Today.AddMonths(-1)), Snapshot(12, last: null) });
        var without = _sut.Summarize(new[] { Snapshot(12, last: Today.AddMonths(-1)) });

        withToFill.ToFill.Should().Be(1);
        withToFill.Should().Be(without with { ToFill = 1 }); // status, counters and total unchanged
    }

    [Fact]
    public void Summarize_FixedDateWithoutIntervention_IsNotToFill()
    {
        var fixedType = Snapshot(1, last: null) with { ScheduleMode = ScheduleMode.FixedDate, AnchorDay = 16 };

        _sut.Summarize(new[] { fixedType }).ToFill.Should().Be(0);
    }

    [Fact]
    public void Summarize_OnlyToFillTypes_HasNoStatus_NoCounter()
    {
        var result = _sut.Summarize(new[] { Snapshot(12, last: null), Snapshot(6, last: null) });

        result.Status.Should().Be("to_fill");
        result.ToFill.Should().Be(2);
        result.Total.Should().Be(0);
        result.UpToDate.Should().Be(0);
    }

    [Fact]
    public void Summarize_FixedDateWithoutIntervention_IsCounted_FromTheGrid()
    {
        // Every month on the 16th, today 15 June: due tomorrow → pending (it has a date, unlike « À renseigner »).
        var fixedType = Snapshot(1, last: null) with { ScheduleMode = ScheduleMode.FixedDate, AnchorDay = 16 };

        var result = _sut.Summarize(new[] { fixedType });

        result.Status.Should().Be("pending");
        result.Total.Should().Be(1);
    }

    [Fact]
    public void Summarize_OneInterventionAfterSeveralMissedDates_CatchesUp_WithoutBacklog()
    {
        // Every month on the 9th, last done 12 June, today 15 June: the 9 June is covered, the next date is 9 July.
        var snapshot = Snapshot(1, last: Date(2026, 6, 12)) with { ScheduleMode = ScheduleMode.FixedDate, AnchorDay = 9 };

        _sut.CalculateNextDueDate(snapshot).Should().Be(Date(2026, 7, 9));
        _sut.Summarize(new[] { snapshot }).Overdue.Should().Be(0);
    }

    #endregion

    #region CalculateMaintenanceWithStatus

    [Fact]
    public void CalculateMaintenanceWithStatus_NoInstance_AfterLastTime_HasNoDueDateNorStatus()
    {
        var snapshot = Snapshot(12, createdAt: Today, last: null);

        var result = _sut.CalculateMaintenanceWithStatus(snapshot);

        result.LastInterventionDate.Should().BeNull();
        result.NextDueDate.Should().BeNull();
        result.Status.Should().Be("to_fill");
        result.DaysUntilDue.Should().BeNull();
    }

    [Fact]
    public void CalculateMaintenanceWithStatus_NoInstance_FixedDate_StartsOnTheGridFromToday()
    {
        var snapshot = Snapshot(1, last: null) with { ScheduleMode = ScheduleMode.FixedDate, AnchorDay = 15 };

        var result = _sut.CalculateMaintenanceWithStatus(snapshot);

        result.NextDueDate.Should().Be(Today); // today is on the grid: today itself, not overdue
        result.Status.Should().Be("pending");
    }

    [Fact]
    public void CalculateMaintenanceWithStatus_WithInstance_ReturnsDatesAndStatus()
    {
        var id = Guid.NewGuid();
        var deviceId = Guid.NewGuid();
        var snapshot = new MaintenanceSnapshot(id, "Filter", 24, ScheduleMode.AfterLastTime, null, null, null, deviceId, Instant(2020, 1, 1), Date(2025, 1, 10));

        var result = _sut.CalculateMaintenanceWithStatus(snapshot);

        result.Id.Should().Be(id);
        result.Name.Should().Be("Filter");
        result.DeviceId.Should().Be(deviceId);
        result.IntervalMonths.Should().Be(24);
        result.LastInterventionDate.Should().Be(Date(2025, 1, 10));
        result.NextDueDate.Should().Be(Date(2027, 1, 10));
        result.Status.Should().Be("up_to_date");
    }

    // An archived device keeps its history, but its types have no due date and no status, and count nowhere.
    [Theory]
    [InlineData(3, "overdue")]     // late when it was archived: still no status
    [InlineData(0, "up_to_date")]
    public void Classify_TypeOfArchivedDevice_IsNoneWithoutDueDate(int monthsSinceLast, string statusIfActive)
    {
        var active = Snapshot(1, last: Today.AddMonths(-monthsSinceLast));
        _sut.Classify(active).Status.Should().Be(statusIfActive);

        var archived = active with { DeviceArchived = true };

        _sut.Classify(archived).Should().Be(new MaintenanceClassification("none", null, null));
        _sut.CalculateNextDueDate(archived).Should().BeNull();
        var result = _sut.CalculateMaintenanceWithStatus(archived);
        result.Status.Should().Be("none");
        result.NextDueDate.Should().BeNull();
        result.DaysUntilDue.Should().BeNull();
        result.LastInterventionDate.Should().Be(active.LastInterventionDate, "the history stays readable");
    }

    [Fact]
    public void Classify_ArchivedDevice_ComesBackWithItsDueDatesWhenReactivated()
    {
        var late = Snapshot(1, last: Today.AddMonths(-3));

        _sut.Classify(late with { DeviceArchived = true }).Status.Should().Be("none");
        _sut.Classify(late with { DeviceArchived = false }).Status.Should().Be("overdue");
    }

    [Fact]
    public void Summarize_TypesOfArchivedDevice_AreCountedNowhere()
    {
        var late = Snapshot(1, last: Today.AddMonths(-3));
        var noPeriod = late with { IntervalMonths = null };
        var toFill = Snapshot(1, last: null);

        var summary = _sut.Summarize([late with { DeviceArchived = true }, noPeriod with { DeviceArchived = true }, toFill with { DeviceArchived = true }]);

        summary.Should().Be(new MaintenanceStatusSummary(0, 0, 0, 0, "none"));
        summary.All.Should().Be(0);
    }

    [Fact]
    public void Summarize_ArchivedAndActive_OnlyTheActiveOnesCount()
    {
        var late = Snapshot(1, last: Today.AddMonths(-3));
        var recent = Snapshot(12, last: Today);

        var summary = _sut.Summarize([late with { DeviceArchived = true }, recent]);

        summary.Status.Should().Be("up_to_date");
        summary.Overdue.Should().Be(0);
        summary.Total.Should().Be(1);
    }

    [Fact]
    public void MostUrgent_IgnoresTypesOfArchivedDevice()
    {
        _sut.MostUrgent([Snapshot(1, last: Today.AddMonths(-3)) with { DeviceArchived = true }]).Should().BeNull();
    }

    [Fact]
    public void CalculateMaintenanceWithStatus_OverdueInstance()
    {
        var result = _sut.CalculateMaintenanceWithStatus(Snapshot(1, last: Today.AddMonths(-3)));
        result.Status.Should().Be("overdue");
    }

    [Fact]
    public void Snapshot_FromEntity_TakesLatestInstance()
    {
        var type = new Maintenance
        {
            Id = Guid.NewGuid(),
            Name = "Test",
            IntervalMonths = 12,
            CreatedAt = Instant(2020, 1, 1),
            Interventions =
            {
                new Intervention { Id = Guid.NewGuid(), Date = Date(2025, 1, 1) },
                new Intervention { Id = Guid.NewGuid(), Date = Date(2026, 1, 1) },
                new Intervention { Id = Guid.NewGuid(), Date = Date(2024, 1, 1) },
            }
        };

        MaintenanceSnapshot.From(type).LastInterventionDate.Should().Be(Date(2026, 1, 1));
    }

    #endregion

    #region MostUrgent (P09 C4 row: most urgent maintenance of a device)

    [Fact]
    public void MostUrgent_ReturnsEarliestNextDueDate()
    {
        var upToDate = Snapshot(12, last: Today.AddMonths(-1)) with { Name = "Entretien annuel" };
        var overdue = Snapshot(1, last: Today.AddMonths(-3)) with { Name = "Ramonage" };
        var due = Snapshot(12, last: Today.AddMonths(-12).AddDays(10)) with { Name = "Test" };

        var result = _sut.MostUrgent(new[] { upToDate, due, overdue });

        result.Should().NotBeNull();
        result!.Name.Should().Be("Ramonage");
        result.NextDueDate.Should().Be(Today.AddMonths(-2));
        result.Status.Should().Be(MaintenanceStatuses.Overdue);
    }

    [Fact]
    public void MostUrgent_Empty_ReturnsNull()
    {
        _sut.MostUrgent(Array.Empty<MaintenanceSnapshot>()).Should().BeNull();
    }

    #endregion

    private static MaintenanceSnapshot Snapshot(
        int? intervalMonths, DateOnly? createdAt = null, DateOnly? last = null) =>
        new(Guid.NewGuid(), "Type", intervalMonths, ScheduleMode.AfterLastTime, null, null, null, Guid.NewGuid(),
            (createdAt ?? Date(2020, 1, 1)).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), last);

    #region Cycle de vie d'un entretien mensuel (#292)

    private string MonthlyStatusOn(DateOnly lastDone, DateOnly today)
    {
        var snapshot = Snapshot(1, createdAt: Date(2026, 1, 1), last: lastDone);
        return _sut.CalculateStatus(_sut.CalculateNextDueDate(snapshot)!.Value, today, new MaintenanceSchedule(1));
    }

    [Fact]
    public void Monthly_DoneOnSept29_IsDueOct29()
    {
        new MaintenanceSchedule(1).NextDue(Date(2026, 9, 29)).Should().Be(Date(2026, 10, 29));
    }

    [Theory]
    [InlineData("2026-09-29", "up_to_date")] // le jour même : fait
    [InlineData("2026-10-24", "up_to_date")] // 5 jours avant l'échéance
    [InlineData("2026-10-25", "pending")]    // fenêtre « à venir » : 10 % de 31 j = 4 jours avant
    [InlineData("2026-10-29", "pending")]    // jour de l'échéance : pas encore en retard
    [InlineData("2026-10-30", "overdue")]    // lendemain de l'échéance
    public void Monthly_DoneOnSept29_StatusOverTime(string today, string expected)
    {
        MonthlyStatusOn(Date(2026, 9, 29), DateOnly.Parse(today)).Should().Be(expected);
    }

    #endregion
}

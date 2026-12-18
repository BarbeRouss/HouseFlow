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

    #region CalculateNextDueDate (R2: no history)

    [Fact]
    public void CalculateNextDueDate_NoHistory_UsesStoredBaseline()
    {
        var snapshot = Snapshot(12, createdAt: Date(2026, 1, 10), baseline: Date(2026, 1, 10), last: null);
        _sut.CalculateNextDueDate(snapshot).Should().Be(Date(2026, 1, 10));
    }

    [Fact]
    public void CalculateNextDueDate_NoHistoryNoBaseline_IsCreationPlus30Days()
    {
        // Rows created before BaselineDueDate existed: « Je ne sais pas » rule.
        var snapshot = Snapshot(12, createdAt: Date(2026, 6, 1), baseline: null, last: null);
        _sut.CalculateNextDueDate(snapshot).Should().Be(Date(2026, 7, 1));
    }

    [Fact]
    public void CalculateNextDueDate_NoHistoryNoBaseline_CountsFromTheUtcDayOfCreation()
    {
        // The creation is an instant in UTC: its day is the UTC one, whatever the time of day (no zone conversion).
        var snapshot = Snapshot(12, baseline: null, last: null) with { CreatedAt = Instant(2026, 3, 10, 23, 30) };
        _sut.CalculateNextDueDate(snapshot).Should().Be(Date(2026, 4, 9));
    }

    [Fact]
    public void CalculateNextDueDate_WithHistory_IgnoresBaseline()
    {
        var snapshot = Snapshot(12, createdAt: Date(2026, 1, 1), baseline: Date(2026, 1, 1), last: Date(2026, 3, 1));
        _sut.CalculateNextDueDate(snapshot).Should().Be(Date(2027, 3, 1));
    }

    [Fact]
    public void NoHistoryBaseline_Unknown_IsCreationDatePlus30Days()
    {
        _sut.NoHistoryBaseline(Date(2026, 3, 10), olderThanKnown: false).Should().Be(Date(2026, 4, 9));
    }

    [Fact]
    public void NoHistoryBaseline_Older_IsCreationDate()
    {
        _sut.NoHistoryBaseline(Date(2026, 3, 10), olderThanKnown: true).Should().Be(Date(2026, 3, 10));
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
        result.Score.Should().Be(100);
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
        result.Score.Should().Be(100);
    }

    [Fact]
    public void Summarize_MixedStatuses_CountsEachSeparately_WorstWins()
    {
        var result = _sut.Summarize(new[]
        {
            Snapshot(12, last: Today.AddMonths(-1)),       // up to date
            Snapshot(1, last: Today.AddMonths(-1).AddDays(2)), // due in 2 days → pending
            Snapshot(1, last: Today.AddMonths(-3)),      // overdue
            Snapshot(12, createdAt: Today, baseline: Today.AddDays(30), last: null) // unknown → pending
        });

        result.Status.Should().Be("overdue");
        result.Overdue.Should().Be(1);
        result.Pending.Should().Be(2);
        result.UpToDate.Should().Be(1);
        result.Total.Should().Be(4);
        result.Score.Should().Be(25);
    }

    [Fact]
    public void Summarize_PendingOnly_StatusPending()
    {
        var result = _sut.Summarize(new[] { Snapshot(12, createdAt: Today, baseline: Today.AddDays(30), last: null) });
        result.Status.Should().Be("pending");
    }

    [Fact]
    public void Summarize_OlderThanKnown_IsPendingOnCreationDayThenOverdue()
    {
        var created = Snapshot(12, createdAt: Today, baseline: Today, last: null);
        _sut.Summarize(new[] { created }).Status.Should().Be("pending");

        var createdYesterday = Snapshot(12, createdAt: Today.AddDays(-1), baseline: Today.AddDays(-1), last: null);
        _sut.Summarize(new[] { createdYesterday }).Status.Should().Be("overdue");
    }

    #endregion

    #region CalculateMaintenanceWithStatus

    [Fact]
    public void CalculateMaintenanceWithStatus_NoInstance_NextDueDateNeverNull()
    {
        var snapshot = Snapshot(12, createdAt: Today, baseline: null, last: null);

        var result = _sut.CalculateMaintenanceWithStatus(snapshot);

        result.LastInterventionDate.Should().BeNull();
        result.NextDueDate.Should().Be(Today.AddDays(30));
        result.Status.Should().Be("pending");
    }

    [Fact]
    public void CalculateMaintenanceWithStatus_WithInstance_ReturnsDatesAndStatus()
    {
        var id = Guid.NewGuid();
        var deviceId = Guid.NewGuid();
        var snapshot = new MaintenanceSnapshot(id, "Filter", 24, ScheduleMode.AfterLastTime, null, null, null, deviceId, Instant(2020, 1, 1), null, Date(2025, 1, 10));

        var result = _sut.CalculateMaintenanceWithStatus(snapshot);

        result.Id.Should().Be(id);
        result.Name.Should().Be("Filter");
        result.DeviceId.Should().Be(deviceId);
        result.IntervalMonths.Should().Be(24);
        result.LastInterventionDate.Should().Be(Date(2025, 1, 10));
        result.NextDueDate.Should().Be(Date(2027, 1, 10));
        result.Status.Should().Be("up_to_date");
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
        int? intervalMonths, DateOnly? createdAt = null, DateOnly? baseline = null, DateOnly? last = null) =>
        new(Guid.NewGuid(), "Type", intervalMonths, ScheduleMode.AfterLastTime, null, null, null, Guid.NewGuid(),
            (createdAt ?? Date(2020, 1, 1)).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), baseline, last);

    #region Cycle de vie d'un entretien mensuel (#292)

    private string MonthlyStatusOn(DateOnly lastDone, DateOnly today)
    {
        var snapshot = Snapshot(1, createdAt: Date(2026, 1, 1), last: lastDone);
        return _sut.CalculateStatus(_sut.CalculateNextDueDate(snapshot), today, new MaintenanceSchedule(1));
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

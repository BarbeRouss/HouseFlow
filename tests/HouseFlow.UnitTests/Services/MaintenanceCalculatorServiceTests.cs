using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.Services;
using HouseFlow.Core.Entities;
using HouseFlow.UnitTests.Validation;

namespace HouseFlow.UnitTests.Services;

public class MaintenanceCalculatorServiceTests
{
    // 2026-06-15 10:00 UTC = 12:00 in Paris: "today" is 2026-06-15.
    private static readonly DateTime Today = Date(2026, 6, 15);
    private readonly MaintenanceCalculatorService _sut =
        new(new FixedTimeProvider(new DateTimeOffset(2026, 6, 15, 10, 0, 0, TimeSpan.Zero)));

    private static DateTime Date(int y, int m, int d) => new(y, m, d, 0, 0, 0, DateTimeKind.Utc);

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

    [Fact]
    public void CalculateNextDueDate_IgnoresTimeOfDay()
    {
        var lastDate = new DateTime(2024, 3, 15, 22, 30, 0, DateTimeKind.Utc);
        new MaintenanceSchedule(12).NextDue(lastDate).Should().Be(Date(2025, 3, 15));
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
        var snapshot = Snapshot(12, createdAt: new DateTime(2026, 6, 1, 9, 0, 0, DateTimeKind.Utc), baseline: null, last: null);
        _sut.CalculateNextDueDate(snapshot).Should().Be(Date(2026, 7, 1));
    }

    [Fact]
    public void CalculateNextDueDate_WithHistory_IgnoresBaseline()
    {
        var snapshot = Snapshot(12, createdAt: Date(2026, 1, 1), baseline: Date(2026, 1, 1), last: Date(2026, 3, 1));
        _sut.CalculateNextDueDate(snapshot).Should().Be(Date(2027, 3, 1));
    }

    [Fact]
    public void NoHistoryBaseline_Unknown_IsParisCreationDatePlus30Days()
    {
        // 2026-03-10 23:30 UTC is already 2026-03-11 in Paris.
        _sut.NoHistoryBaseline(new DateTime(2026, 3, 10, 23, 30, 0, DateTimeKind.Utc), olderThanKnown: false)
            .Should().Be(Date(2026, 4, 10));
    }

    [Fact]
    public void NoHistoryBaseline_Older_IsParisCreationDate()
    {
        _sut.NoHistoryBaseline(new DateTime(2026, 3, 10, 23, 30, 0, DateTimeKind.Utc), olderThanKnown: true)
            .Should().Be(Date(2026, 3, 11));
    }

    #endregion

    #region CalculateStatus (R1)

    private string StatusOf(DateTime due, DateTime today, int intervalMonths = 12)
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
    public void Today_UsesEuropeParisCalendarDay()
    {
        // 2026-06-15 22:30 UTC = 2026-06-16 00:30 in Paris (UTC+2 in summer).
        var sut = new MaintenanceCalculatorService(new FixedTimeProvider(new DateTimeOffset(2026, 6, 15, 22, 30, 0, TimeSpan.Zero)));
        sut.Today.Should().Be(Date(2026, 6, 16));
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
        var snapshot = new MaintenanceSnapshot(id, "Filter", 24, ScheduleMode.AfterLastTime, null, null, null, deviceId, Date(2020, 1, 1), null, Date(2025, 1, 10));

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
            CreatedAt = Date(2020, 1, 1),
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
        int? intervalMonths, DateTime? createdAt = null, DateTime? baseline = null, DateTime? last = null) =>
        new(Guid.NewGuid(), "Type", intervalMonths, ScheduleMode.AfterLastTime, null, null, null, Guid.NewGuid(), createdAt ?? Date(2020, 1, 1), baseline, last);

    #region Cycle de vie d'un entretien mensuel (#292)

    private string MonthlyStatusOn(DateTime lastDone, DateTime today)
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
        MonthlyStatusOn(Date(2026, 9, 29), DateTime.Parse(today)).Should().Be(expected);
    }

    #endregion
}

using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.Services;
using HouseFlow.Core.Entities;
using HouseFlow.UnitTests.Common;

namespace HouseFlow.UnitTests.Services;

/// <summary>#513: classification, aggregate status, counters and days left, all decided by the calculator.</summary>
public class MaintenanceClassificationTests
{
    // « Today » is the caller's day: 2026-06-15.
    private static readonly DateOnly Today = new(2026, 6, 15);
    private readonly MaintenanceCalculatorService _sut = new(new FixedBusinessDate(Today));

    private static MaintenanceSnapshot Snapshot(
        int? intervalMonths, DateOnly? last = null, ScheduleMode mode = ScheduleMode.AfterLastTime, int? anchorDay = null) =>
        new(Guid.NewGuid(), "Type", intervalMonths, mode, anchorDay, null, null, Guid.NewGuid(),
            new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), last);

    // ------------------------------------------------------------------ Classify

    [Fact]
    public void Classify_WithoutPeriod_IsNoPeriod_WhateverTheHistory()
    {
        foreach (var snapshot in new[] { Snapshot(null), Snapshot(null, Today.AddYears(-5)) })
            _sut.Classify(snapshot).Should().Be(new MaintenanceClassification(MaintenanceStatuses.NoPeriod, null, null));
    }

    [Fact]
    public void Classify_PeriodWithoutIntervention_AfterLastTime_IsToFill()
    {
        _sut.Classify(Snapshot(12)).Should().Be(new MaintenanceClassification(MaintenanceStatuses.ToFill, null, null));
    }

    [Fact]
    public void Classify_FixedDateWithoutIntervention_KeepsItsGrid_NeverToFill()
    {
        // Every month on the 16th, today 15 June: due tomorrow.
        var result = _sut.Classify(Snapshot(1, mode: ScheduleMode.FixedDate, anchorDay: 16));

        result.Should().Be(new MaintenanceClassification(MaintenanceStatuses.Pending, new DateOnly(2026, 6, 16), 1));
    }

    [Fact]
    public void Classify_NeverReturnsNoneForAMaintenance()
    {
        var snapshots = new[]
        {
            Snapshot(null), Snapshot(12), Snapshot(12, Today.AddYears(-3)), Snapshot(12, Today.AddMonths(-1)),
            Snapshot(1, mode: ScheduleMode.FixedDate, anchorDay: 15),
        };

        snapshots.Select(s => _sut.Classify(s).Status).Should().NotContain(MaintenanceStatuses.None)
            .And.OnlyContain(s => s == "overdue" || s == "pending" || s == "up_to_date" || s == "to_fill" || s == "no_period");
    }

    // ------------------------------------------------------------------ daysUntilDue

    [Theory]
    [InlineData(2026, 6, 15, 0)] // the day itself
    [InlineData(2026, 6, 14, -1)] // yesterday
    [InlineData(2026, 6, 16, 1)] // tomorrow
    [InlineData(2026, 7, 2, 17)] // across the month end (June has 30 days)
    [InlineData(2026, 6, 30, 15)] // last day of the month
    [InlineData(2026, 7, 1, 16)] // first day of the next month
    [InlineData(2026, 5, 30, -16)] // previous month
    [InlineData(2027, 1, 1, 200)] // across the year end
    public void DaysUntilDue_IsTheCalendarDistanceToTheDueDate(int year, int month, int day, int expected)
    {
        // A one-month period whose last record makes the due date land on the wanted day.
        var due = new DateOnly(year, month, day);
        var snapshot = Snapshot(1, last: due.AddMonths(-1));
        _sut.CalculateNextDueDate(snapshot).Should().Be(due, "the fixture must land exactly on the wanted day");

        _sut.Classify(snapshot).DaysUntilDue.Should().Be(expected);
        _sut.CalculateMaintenanceWithStatus(snapshot).DaysUntilDue.Should().Be(expected);
    }

    [Fact]
    public void DaysUntilDue_UsesTheCallersToday_NotTheServerClock()
    {
        var otherDay = new MaintenanceCalculatorService(new FixedBusinessDate(new DateOnly(2026, 6, 20)));
        var snapshot = Snapshot(1, last: new DateOnly(2026, 5, 25)); // due 25 June

        _sut.Classify(snapshot).DaysUntilDue.Should().Be(10);
        otherDay.Classify(snapshot).DaysUntilDue.Should().Be(5);
    }

    [Fact]
    public void DaysUntilDue_IsNullWithoutDueDate()
    {
        _sut.CalculateMaintenanceWithStatus(Snapshot(12)).DaysUntilDue.Should().BeNull();
        _sut.CalculateMaintenanceWithStatus(Snapshot(null)).DaysUntilDue.Should().BeNull();
    }

    // ------------------------------------------------------------------ aggregate status and counters

    private MaintenanceStatusSummary Summarize(params MaintenanceSnapshot[] snapshots) => _sut.Summarize(snapshots);

    [Fact]
    public void Summarize_NoMaintenance_IsNone()
    {
        var summary = Summarize();

        summary.Status.Should().Be(MaintenanceStatuses.None);
        summary.All.Should().Be(0);
    }

    [Fact]
    public void Summarize_OnlyNoPeriod_IsNoPeriod()
    {
        var summary = Summarize(Snapshot(null), Snapshot(null, Today.AddDays(-3)));

        summary.Status.Should().Be(MaintenanceStatuses.NoPeriod);
        (summary.NoPeriod, summary.ToFill, summary.Total, summary.All).Should().Be((2, 0, 0, 2));
    }

    [Fact]
    public void Summarize_OnlyToFill_IsToFill()
    {
        var summary = Summarize(Snapshot(12), Snapshot(6));

        summary.Status.Should().Be(MaintenanceStatuses.ToFill);
        (summary.ToFill, summary.NoPeriod, summary.Total, summary.All).Should().Be((2, 0, 0, 2));
    }

    [Fact]
    public void Summarize_ToFillAndNoPeriod_IsToFill()
    {
        Summarize(Snapshot(null), Snapshot(12)).Status.Should().Be(MaintenanceStatuses.ToFill);
    }

    [Theory]
    [InlineData(true, true, true, "overdue")]
    [InlineData(false, true, true, "pending")]
    [InlineData(false, false, true, "up_to_date")]
    public void Summarize_StatusMaintenancesWinOverToFillAndNoPeriod(bool overdue, bool pending, bool upToDate, string expected)
    {
        var snapshots = new List<MaintenanceSnapshot> { Snapshot(12), Snapshot(null) };
        if (overdue) snapshots.Add(Snapshot(12, Today.AddYears(-3)));
        if (pending) snapshots.Add(Snapshot(12, Today.AddMonths(-12).AddDays(5))); // due in 5 days, inside the window
        if (upToDate) snapshots.Add(Snapshot(12, Today.AddMonths(-1)));

        var summary = _sut.Summarize(snapshots);

        summary.Status.Should().Be(expected);
        summary.ToFill.Should().Be(1);
        summary.NoPeriod.Should().Be(1);
        summary.All.Should().Be(snapshots.Count);
    }

    [Fact]
    public void Summarize_FractionAndScoreCountOnlyTheThreeStatuses()
    {
        var summary = Summarize(
            Snapshot(12, Today.AddMonths(-1)), // up to date
            Snapshot(12, Today.AddYears(-3)), // overdue
            Snapshot(12), Snapshot(null)); // to fill, no period

        (summary.UpToDate, summary.Total).Should().Be((1, 2)); // « 1/2 à jour »
        summary.Score.Should().Be(50);
        summary.All.Should().Be(4);
    }

    [Fact]
    public void Summarize_FixedDateWithoutIntervention_CountsInTheStatuses()
    {
        var summary = Summarize(Snapshot(1, mode: ScheduleMode.FixedDate, anchorDay: 16));

        (summary.Pending, summary.ToFill, summary.Total).Should().Be((1, 0, 1));
    }
}

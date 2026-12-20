using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Core.Entities;

namespace HouseFlow.UnitTests.Common;

/// <summary>#513: the display orders of the API.</summary>
public class MaintenanceOrderingTests
{
    private static readonly DateOnly Today = new(2026, 6, 15);

    private static MaintenanceWithStatusDto Dto(string name, string status, DateOnly? due = null, DateOnly? last = null, Guid? id = null) =>
        new(id ?? Guid.NewGuid(), name, status is MaintenanceStatuses.NoPeriod ? null : 12, ScheduleMode.AfterLastTime,
            null, null, null, Guid.Empty, DateTime.UnixEpoch, status, last, due, null, due?.DayNumber - Today.DayNumber);

    private static IEnumerable<string> Names(IEnumerable<MaintenanceWithStatusDto> items) => items.Select(i => i.Name);

    // ------------------------------------------------------------------ the maintenances of a device

    [Fact]
    public void ForDevice_DueDatesFirst_ThenToFill_ThenNoPeriod()
    {
        var items = new[]
        {
            Dto("np", MaintenanceStatuses.NoPeriod, last: Today.AddDays(-1)),
            Dto("tf", MaintenanceStatuses.ToFill),
            Dto("later", MaintenanceStatuses.UpToDate, due: Today.AddMonths(6)),
            Dto("late", MaintenanceStatuses.Overdue, due: Today.AddDays(-9)),
            Dto("soon", MaintenanceStatuses.Pending, due: Today.AddDays(3)),
        };

        Names(MaintenanceOrdering.ForDevice(items)).Should().Equal("late", "soon", "later", "tf", "np");
    }

    [Fact]
    public void ForDevice_SameDueDate_ByNameIgnoringCase_ThenById()
    {
        var low = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var high = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var due = Today.AddDays(10);
        var items = new[]
        {
            Dto("b", MaintenanceStatuses.Pending, due, id: high),
            Dto("B", MaintenanceStatuses.Pending, due, id: low),
            Dto("a", MaintenanceStatuses.Pending, due),
            Dto("Z", MaintenanceStatuses.Pending, due),
        };

        var ordered = MaintenanceOrdering.ForDevice(items);

        Names(ordered).Should().Equal("a", "B", "b", "Z");
        ordered[1].Id.Should().Be(low);
    }

    [Fact]
    public void ForDevice_ToFill_ByNameIgnoringCase()
    {
        var items = new[] { Dto("zinc", MaintenanceStatuses.ToFill), Dto("Alpha", MaintenanceStatuses.ToFill), Dto("beta", MaintenanceStatuses.ToFill) };

        Names(MaintenanceOrdering.ForDevice(items)).Should().Equal("Alpha", "beta", "zinc");
    }

    [Fact]
    public void ForDevice_NoPeriod_LatestInterventionFirst_NeverRecordedLast_ThenName()
    {
        var items = new[]
        {
            Dto("never-b", MaintenanceStatuses.NoPeriod),
            Dto("old", MaintenanceStatuses.NoPeriod, last: Today.AddYears(-2)),
            Dto("never-a", MaintenanceStatuses.NoPeriod),
            Dto("recent-z", MaintenanceStatuses.NoPeriod, last: Today.AddDays(-2)),
            Dto("recent-a", MaintenanceStatuses.NoPeriod, last: Today.AddDays(-2)),
        };

        Names(MaintenanceOrdering.ForDevice(items)).Should().Equal("recent-a", "recent-z", "old", "never-a", "never-b");
    }

    [Fact]
    public void ForDevice_LastInterventionDoesNotInfluenceTheTypesWithADueDate()
    {
        var due = Today.AddDays(10);
        var items = new[]
        {
            Dto("b", MaintenanceStatuses.Pending, due, last: Today.AddMonths(-11)),
            Dto("a", MaintenanceStatuses.Pending, due, last: null),
        };

        Names(MaintenanceOrdering.ForDevice(items)).Should().Equal("a", "b");
    }

    // ------------------------------------------------------------------ the devices of a house, the houses

    private record Row(string Name, string Status, Guid Id);

    private static Row R(string name, string status, Guid? id = null) => new(name, status, id ?? Guid.NewGuid());

    private static List<Row> Sort(IEnumerable<Row> rows) =>
        MaintenanceOrdering.ByAggregateStatus(rows, r => r.Status, r => r.Name, r => r.Id);

    [Fact]
    public void ByAggregateStatus_FollowsTheStatusRanking()
    {
        var rows = new[]
        {
            R("none", MaintenanceStatuses.None),
            R("np", MaintenanceStatuses.NoPeriod),
            R("ok", MaintenanceStatuses.UpToDate),
            R("tf", MaintenanceStatuses.ToFill),
            R("pending", MaintenanceStatuses.Pending),
            R("late", MaintenanceStatuses.Overdue),
        };

        Sort(rows).Select(r => r.Name).Should().Equal("late", "pending", "tf", "ok", "np", "none");
    }

    [Fact]
    public void ByAggregateStatus_SameStatus_ByNameIgnoringCase_ThenById()
    {
        var low = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var high = Guid.Parse("00000000-0000-0000-0000-000000000002");
        var rows = new[]
        {
            R("chalet", MaintenanceStatuses.Pending, high),
            R("Chalet", MaintenanceStatuses.Pending, low),
            R("Ardennes", MaintenanceStatuses.Pending),
            R("été", MaintenanceStatuses.Pending),
            R("Zoo", MaintenanceStatuses.Pending),
        };

        var sorted = Sort(rows);

        // Ordinal comparison: independent of the server culture (« é » sorts after « Z »).
        sorted.Select(r => r.Name).Should().Equal("Ardennes", "Chalet", "chalet", "Zoo", "été");
        sorted[1].Id.Should().Be(low);
    }

    [Fact]
    public void ByAggregateStatus_DoesNotDependOnTheInputOrder()
    {
        var rows = new[] { R("b", MaintenanceStatuses.Overdue), R("a", MaintenanceStatuses.Overdue), R("c", MaintenanceStatuses.None) };

        Sort(rows).Should().Equal(Sort(rows.Reverse()));
    }
}

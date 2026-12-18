using FluentAssertions;
using HouseFlow.Web.Rules;

namespace HouseFlow.UnitTests.Web;

/// <summary>#420 — « Sans période » on the client: no due date, no status, listed after the maintenances that have one.</summary>
public class NoPeriodRulesTests
{
    private sealed record Row(string Name, int? IntervalMonths = 12, string? Next = null, string? Last = null);

    [Fact]
    public void IntervalRules_NullInterval_HasNoPeriod()
    {
        IntervalRules.HasPeriod(null).Should().BeFalse();
        foreach (var months in new[] { 1, 3, 6, 12, 24, 7, 120 })
            IntervalRules.HasPeriod(months).Should().BeTrue();
    }

    [Fact]
    public void IntervalRules_NextDue_WithoutInterval_Throws_NeverFallingBackToAYear()
    {
        var next = () => IntervalRules.NextDue(new DateOnly(2026, 3, 1), null);

        next.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData("none", null)]
    [InlineData("overdue", "2020-01-01T00:00:00Z")] // a stale status or date never gives a « Sans période » maintenance one
    [InlineData(null, "2020-01-01T00:00:00Z")]
    [InlineData(null, null)]
    public void ForMaintenance_None_HasNoStatus(string? apiStatus, string? next)
    {
        StatusRules.ForMaintenance(null, apiStatus, next).Should().BeNull();
    }

    [Fact]
    public void ForMaintenance_WithAPeriod_KeepsTheApiStatus_OrComputesIt()
    {
        StatusRules.ForMaintenance(12, "overdue", "2020-01-01T00:00:00Z").Should().Be(DueStatus.Overdue);
        StatusRules.ForMaintenance(12, "up_to_date", "2099-01-01T00:00:00Z").Should().Be(DueStatus.Ok);
        StatusRules.ForMaintenance(12, null, "2099-01-01T00:00:00Z").Should().Be(DueStatus.Ok);
        StatusRules.ForMaintenance(12, null, "2020-01-01T00:00:00Z").Should().Be(DueStatus.Overdue);
    }

    [Fact]
    public void Sort_PutsNoPeriodAfterEveryDueDate_ThenMostRecentlyDone_NeverRecordedLast_ThenByName()
    {
        var items = new[]
        {
            new Row("Z piles", null, Last: "2026-01-10T00:00:00Z"),
            new Row("B jamais", null),
            new Row("Chaudière", Next: "2027-03-01T00:00:00Z"),
            new Row("A jamais", null),
            new Row("Ampoule", null, Last: "2026-05-02T00:00:00Z"),
            new Row("Ramonage", Next: "2026-10-01T00:00:00Z"),
            new Row("Joints", Next: "2026-10-01T00:00:00Z"),
            new Row("Filtre", null, Last: "2026-05-02T00:00:00Z"),
        };

        var sorted = MaintenanceOrder.Sort(items, i => i.IntervalMonths, i => i.Next, i => i.Last, i => i.Name).Select(i => i.Name);

        sorted.Should().Equal("Joints", "Ramonage", "Chaudière", "Ampoule", "Filtre", "Z piles", "A jamais", "B jamais");
    }
}

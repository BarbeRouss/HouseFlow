using FluentAssertions;
using HouseFlow.Web.Rules;

namespace HouseFlow.UnitTests.Web;

/// <summary>#420 — « Sans période » on the client: no due date, no status, listed after the maintenances that have one.</summary>
public class NoPeriodRulesTests
{
    private sealed record Row(string Name, string Periodicity = "Annual", string? Next = null, string? Last = null);

    [Fact]
    public void PeriodicityRules_None_HasNoPeriod()
    {
        PeriodicityRules.HasPeriod(PeriodicityRules.None).Should().BeFalse();
        PeriodicityRules.Months(PeriodicityRules.None, null).Should().BeNull();
        foreach (var periodicity in new[] { "Annual", "Semestrial", "Quarterly", "Monthly", "Biennial", "Custom" })
            PeriodicityRules.HasPeriod(periodicity).Should().BeTrue();
    }

    [Fact]
    public void PeriodicityRules_NextDue_None_Throws_NeverFallingBackToAYear()
    {
        var next = () => PeriodicityRules.NextDue(new DateOnly(2026, 3, 1), PeriodicityRules.None, null, null);

        next.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData("none", null)]
    [InlineData("overdue", "2020-01-01T00:00:00Z")] // a stale status or date never gives a « Sans période » maintenance one
    [InlineData(null, "2020-01-01T00:00:00Z")]
    [InlineData(null, null)]
    public void ForMaintenance_None_HasNoStatus(string? apiStatus, string? next)
    {
        StatusRules.ForMaintenance("None", apiStatus, next, 12).Should().BeNull();
    }

    [Fact]
    public void ForMaintenance_WithAPeriod_KeepsTheApiStatus_OrComputesIt()
    {
        StatusRules.ForMaintenance("Annual", "overdue", "2020-01-01T00:00:00Z", 12).Should().Be(DueStatus.Overdue);
        StatusRules.ForMaintenance("Annual", "up_to_date", "2099-01-01T00:00:00Z", 12).Should().Be(DueStatus.Ok);
        StatusRules.ForMaintenance("Annual", null, "2099-01-01T00:00:00Z", 12).Should().Be(DueStatus.Ok);
        StatusRules.ForMaintenance("Annual", null, "2020-01-01T00:00:00Z", 12).Should().Be(DueStatus.Overdue);
    }

    [Fact]
    public void Sort_PutsNoPeriodAfterEveryDueDate_ThenMostRecentlyDone_NeverRecordedLast_ThenByName()
    {
        var items = new[]
        {
            new Row("Z piles", "None", Last: "2026-01-10T00:00:00Z"),
            new Row("B jamais", "None"),
            new Row("Chaudière", Next: "2027-03-01T00:00:00Z"),
            new Row("A jamais", "None"),
            new Row("Ampoule", "None", Last: "2026-05-02T00:00:00Z"),
            new Row("Ramonage", Next: "2026-10-01T00:00:00Z"),
            new Row("Joints", Next: "2026-10-01T00:00:00Z"),
            new Row("Filtre", "None", Last: "2026-05-02T00:00:00Z"),
        };

        var sorted = MaintenanceOrder.Sort(items, i => i.Periodicity, i => i.Next, i => i.Last, i => i.Name).Select(i => i.Name);

        sorted.Should().Equal("Joints", "Ramonage", "Chaudière", "Ampoule", "Filtre", "Z piles", "A jamais", "B jamais");
    }
}

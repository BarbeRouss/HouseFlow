using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Interfaces;
using HouseFlow.Core.Entities;

namespace HouseFlow.Application.Services;

public class MaintenanceCalculatorService : IMaintenanceCalculatorService
{
    private readonly IBusinessDate _businessDate;

    public MaintenanceCalculatorService(IBusinessDate businessDate)
    {
        _businessDate = businessDate;
    }

    public DateOnly Today => _businessDate.Today;

    public DateOnly? CalculateNextDueDate(MaintenanceSnapshot snapshot)
    {
        // « Sans période » and « À renseigner »: no due date, the application never guesses one.
        if (!snapshot.HasDueDate) return null;

        var schedule = snapshot.Schedule;
        return snapshot.LastInterventionDate is { } last
            ? schedule.NextDue(last)
            : schedule.FirstOccurrenceOnOrAfter(Today); // « À date fixe » without record: the grid from today
    }

    public string CalculateStatus(DateOnly nextDueDate, DateOnly today, MaintenanceSchedule schedule)
    {
        var due = nextDueDate;
        var day = today;
        if (due < day) return MaintenanceStatuses.Overdue;
        var windowDays = Math.Max(1, (int)Math.Ceiling(schedule.PeriodDaysAfter(due) * IMaintenanceCalculatorService.DueSoonWindowRatio));
        if (due <= day.AddDays(windowDays)) return MaintenanceStatuses.Pending;
        return MaintenanceStatuses.UpToDate;
    }

    public MaintenanceStatusSummary Summarize(IEnumerable<MaintenanceSnapshot> maintenances)
    {
        var today = Today;
        int total = 0, upToDate = 0, pending = 0, overdue = 0, toFill = 0;

        foreach (var snapshot in maintenances)
        {
            // « Sans période » and « À renseigner »: no status, counted in neither the total nor the score;
            // « À renseigner » is only tallied apart.
            if (CalculateNextDueDate(snapshot) is not { } due)
            {
                if (snapshot.NeedsFirstIntervention) toFill++;
                continue;
            }
            total++;
            switch (CalculateStatus(due, today, snapshot.Schedule))
            {
                case MaintenanceStatuses.Overdue: overdue++; break;
                case MaintenanceStatuses.Pending: pending++; break;
                default: upToDate++; break;
            }
        }

        var status = total == 0 ? MaintenanceStatuses.None
            : overdue > 0 ? MaintenanceStatuses.Overdue
            : pending > 0 ? MaintenanceStatuses.Pending
            : MaintenanceStatuses.UpToDate;
        var score = total == 0 ? 100 : (int)Math.Round((double)upToDate / total * 100);

        return new MaintenanceStatusSummary(total, upToDate, pending, overdue, status, score, toFill);
    }

    public MaintenanceWithStatusDto CalculateMaintenanceWithStatus(MaintenanceSnapshot snapshot)
    {
        // « Sans période » and « À renseigner »: neutral status, no due date.
        var nextDueDate = CalculateNextDueDate(snapshot);

        return new MaintenanceWithStatusDto(
            snapshot.Id,
            snapshot.Name,
            snapshot.IntervalMonths,
            snapshot.ScheduleMode,
            snapshot.AnchorDay,
            snapshot.AnchorMonth,
            snapshot.AnchorYear,
            snapshot.DeviceId,
            snapshot.CreatedAt,
            nextDueDate is { } due ? CalculateStatus(due, Today, snapshot.Schedule) : MaintenanceStatuses.None,
            snapshot.LastInterventionDate,
            nextDueDate,
            snapshot.Notes
        );
    }

    public MaintenanceWithStatusDto? MostUrgent(IEnumerable<MaintenanceSnapshot> maintenances) =>
        maintenances
            .Where(t => t.HasDueDate)
            .Select(CalculateMaintenanceWithStatus)
            .OrderBy(t => t.NextDueDate)
            .FirstOrDefault();
}

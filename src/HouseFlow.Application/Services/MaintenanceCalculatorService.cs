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

    public MaintenanceClassification Classify(MaintenanceSnapshot snapshot)
    {
        // Archived device: no due date, no status, whatever the history says (it comes back when the device does).
        if (snapshot.DeviceArchived) return new MaintenanceClassification(MaintenanceStatuses.None, null, null);

        if (CalculateNextDueDate(snapshot) is not { } due)
            return new MaintenanceClassification(
                snapshot.HasPeriod ? MaintenanceStatuses.ToFill : MaintenanceStatuses.NoPeriod, null, null);

        var today = Today;
        return new MaintenanceClassification(CalculateStatus(due, today, snapshot.Schedule), due, due.DayNumber - today.DayNumber);
    }

    public MaintenanceStatusSummary Summarize(IEnumerable<MaintenanceSnapshot> maintenances)
    {
        int total = 0, upToDate = 0, pending = 0, overdue = 0, toFill = 0, noPeriod = 0;

        foreach (var snapshot in maintenances)
        {
            // « À renseigner » and « Sans période »: no status, counted in no total. A type of an archived device
            // (none) is not counted at all.
            switch (Classify(snapshot).Status)
            {
                case MaintenanceStatuses.None: continue;
                case MaintenanceStatuses.ToFill: toFill++; continue;
                case MaintenanceStatuses.NoPeriod: noPeriod++; continue;
                case MaintenanceStatuses.Overdue: overdue++; break;
                case MaintenanceStatuses.Pending: pending++; break;
                default: upToDate++; break;
            }
            total++;
        }

        var status = overdue > 0 ? MaintenanceStatuses.Overdue
            : pending > 0 ? MaintenanceStatuses.Pending
            : upToDate > 0 ? MaintenanceStatuses.UpToDate
            : toFill > 0 ? MaintenanceStatuses.ToFill
            : noPeriod > 0 ? MaintenanceStatuses.NoPeriod
            : MaintenanceStatuses.None;

        return new MaintenanceStatusSummary(total, upToDate, pending, overdue, status, toFill, noPeriod);
    }

    public MaintenanceWithStatusDto CalculateMaintenanceWithStatus(MaintenanceSnapshot snapshot)
    {
        var classification = Classify(snapshot);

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
            classification.Status,
            snapshot.LastInterventionDate,
            classification.NextDueDate,
            snapshot.Notes,
            classification.DaysUntilDue
        );
    }

    public MaintenanceWithStatusDto? MostUrgent(IEnumerable<MaintenanceSnapshot> maintenances) =>
        maintenances
            .Where(t => t.HasDueDate)
            .Select(CalculateMaintenanceWithStatus)
            .OrderBy(t => t.NextDueDate)
            .FirstOrDefault();
}

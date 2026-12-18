using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Interfaces;
using HouseFlow.Core.Entities;

namespace HouseFlow.Application.Services;

/// <summary>
/// Builds a new maintenance type and its optional first record (« Date de la dernière intervention »). Shared by
/// POST /devices/{id}/maintenances and POST /houses/{id}/devices (catalogue default type). The application never guesses a
/// date: without <c>lastInterventionDate</c> the type is created with no record at all.
/// </summary>
internal static class MaintenanceFactory
{
    public static (Maintenance Type, Intervention? Record) Create(
        Guid deviceId, CreateMaintenanceRequestDto request, IMaintenanceCalculatorService calculator)
    {
        var mode = request.ScheduleMode ?? ScheduleMode.AfterLastTime;
        // An anchor year the interval does not need (12 is a multiple of it) is tolerated and not stored.
        var anchorYear = MaintenanceSchedule.NormalizeAnchorYear(request.IntervalMonths, mode, request.AnchorYear);
        // « Sans période »: nothing of a period is accepted (400), and there is no last maintenance to give.
        MaintenanceSchedule.Validate(request.IntervalMonths, mode, request.AnchorDay, request.AnchorMonth, anchorYear);
        if (request.IntervalMonths is null && request.LastInterventionDate is not null)
            throw new InvalidOperationException("lastInterventionDate is not allowed when intervalMonths is null.");

        var now = DateTime.UtcNow;
        var type = new Maintenance
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            IntervalMonths = request.IntervalMonths,
            ScheduleMode = mode,
            AnchorDay = request.AnchorDay,
            AnchorMonth = request.AnchorMonth,
            AnchorYear = anchorYear,
            Notes = NormalizeNotes(request.Notes),
            DeviceId = deviceId,
            CreatedAt = now
        };

        // « Today » is the caller's day (#480), not the UTC day of the server: the preview and the creation agree.
        var record = request.LastInterventionDate is { } date
            ? new Intervention
            {
                Id = Guid.NewGuid(),
                Date = ValidLastInterventionDate(date, calculator.Today),
                Notes = null,
                MaintenanceId = type.Id,
                CreatedAt = now
            }
            : null;
        return (type, record);
    }

    /// <summary>
    /// Due date and status a type created with <paramref name="item"/> would have today, without storing anything
    /// (<c>POST /maintenances/preview</c>). It goes through <see cref="Create"/> — same validation, same anchor-year
    /// normalisation, same « Date de la dernière intervention » rule — then through the calculator the read endpoints use,
    /// so the preview and the creation cannot disagree. A null due date (« À renseigner ») comes with the status
    /// <c>none</c>. Throws <see cref="InvalidOperationException"/> (400) when the creation would be refused.
    /// </summary>
    public static MaintenancePreviewResultDto Preview(MaintenancePreviewItemDto item, IMaintenanceCalculatorService calculator)
    {
        var request = new CreateMaintenanceRequestDto(
            "Preview",
            item.IntervalMonths,
            item.LastInterventionDate,
            item.ScheduleMode is { } mode ? Enum.Parse<ScheduleMode>(mode.ToString()) : null,
            item.AnchorDay,
            item.AnchorMonth,
            item.AnchorYear);
        var (type, record) = Create(Guid.Empty, request, calculator);

        var snapshot = new MaintenanceSnapshot(
            type.Id, type.Name, type.IntervalMonths, type.ScheduleMode, type.AnchorDay, type.AnchorMonth, type.AnchorYear,
            type.DeviceId, type.CreatedAt, record?.Date);
        var due = calculator.CalculateNextDueDate(snapshot);
        return new MaintenancePreviewResultDto(
            due,
            due is { } date ? calculator.CalculateStatus(date, calculator.Today, snapshot.Schedule) : MaintenanceStatuses.None);
    }

    /// <summary>Maps the device-creation body (generated contract) onto the maintenance-type request.</summary>
    public static CreateMaintenanceRequestDto FromDeviceRequest(DeviceMaintenanceRequestDto request) => new(
        request.Name,
        request.IntervalMonths,
        request.LastInterventionDate,
        request.ScheduleMode is { } mode ? Enum.Parse<ScheduleMode>(mode.ToString()) : null,
        request.AnchorDay,
        request.AnchorMonth,
        request.AnchorYear,
        request.Notes);

    /// <summary>Memo storage rule: trimmed, and a blank memo is no memo (null).</summary>
    public static string? NormalizeNotes(string? notes) => string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

    private static DateOnly ValidLastInterventionDate(DateOnly date, DateOnly today)
    {
        if (date.Year < 1900)
            throw new InvalidOperationException("Last intervention cannot be before 1900.");
        if (date > today)
            throw new InvalidOperationException("Last intervention cannot be in the future.");
        return date;
    }
}

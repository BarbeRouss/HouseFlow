using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Interfaces;
using HouseFlow.Core.Entities;

namespace HouseFlow.Application.Services;

/// <summary>
/// Builds a new maintenance type and applies the R2 « Dernière intervention » choice. Shared by
/// POST /devices/{id}/maintenances and POST /houses/{id}/devices (catalogue default type).
/// </summary>
internal static class MaintenanceFactory
{
    /// <summary>Note of the record created from a month + year choice (R2, spec wording, stored as is).</summary>
    public const string ApproximateDateNote = "Date approximative (mois)";

    public static (Maintenance Type, Intervention? Record) Create(
        Guid deviceId, CreateMaintenanceRequestDto request, IMaintenanceCalculatorService calculator)
    {
        var mode = request.ScheduleMode ?? ScheduleMode.AfterLastTime;
        // An anchor year the interval does not need (12 is a multiple of it) is tolerated and not stored.
        var anchorYear = MaintenanceSchedule.NormalizeAnchorYear(request.IntervalMonths, mode, request.AnchorYear);
        // « Sans période »: nothing of a period is accepted (400), and there is no last maintenance to choose.
        MaintenanceSchedule.Validate(request.IntervalMonths, mode, request.AnchorDay, request.AnchorMonth, anchorYear);
        if (request.IntervalMonths is null) EnsureNoLastInterventionChoice(request.LastIntervention);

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

        // « Sans période »: no due date, hence no baseline nor first record.
        return (type, request.IntervalMonths is null ? null : ApplyLastIntervention(type, request.LastIntervention, calculator, now));
    }

    /// <summary>
    /// Due date and status a type created with <paramref name="item"/> would have today, without storing anything
    /// (<c>POST /maintenances/preview</c>). It goes through <see cref="Create"/> — same validation, same anchor-year
    /// normalisation, same « Dernière intervention » rule — then through the calculator the read endpoints use, so
    /// the preview and the creation cannot disagree. Throws <see cref="InvalidOperationException"/> (400) when the
    /// creation would be refused.
    /// </summary>
    public static MaintenancePreviewResultDto Preview(MaintenancePreviewItemDto item, IMaintenanceCalculatorService calculator)
    {
        var request = new CreateMaintenanceRequestDto(
            "Preview",
            item.IntervalMonths,
            item.LastIntervention,
            item.ScheduleMode is { } mode ? Enum.Parse<ScheduleMode>(mode.ToString()) : null,
            item.AnchorDay,
            item.AnchorMonth,
            item.AnchorYear);
        var (type, record) = Create(Guid.Empty, request, calculator);

        var snapshot = new MaintenanceSnapshot(
            type.Id, type.Name, type.IntervalMonths, type.ScheduleMode, type.AnchorDay, type.AnchorMonth, type.AnchorYear,
            type.DeviceId, type.CreatedAt, type.BaselineDueDate, record?.Date);
        var due = calculator.CalculateNextDueDate(snapshot);
        return new MaintenancePreviewResultDto(due, calculator.CalculateStatus(due, calculator.Today, snapshot.Schedule));
    }

    /// <summary>
    /// Applies the R2 « Dernière intervention » choice to a type that has no record: « Date précise » (exact day, no
    /// note) and the legacy « Mois précis » (1st of the month, approximate note) return the record to add (the type
    /// keeps no baseline); the legacy « Plus ancien » and « Je ne sais pas » store the baseline due date.
    /// « Plus ancien » is due from the type's creation day, « Je ne sais pas » 30 days after the caller's today.
    /// </summary>
    public static Intervention? ApplyLastIntervention(
        Maintenance type, LastInterventionDto? choice, IMaintenanceCalculatorService calculator, DateTime now)
    {
        switch (choice?.Kind ?? LastInterventionKind.Unknown)
        {
            case LastInterventionKind.Date:
                type.BaselineDueDate = null;
                return new Intervention
                {
                    Id = Guid.NewGuid(),
                    Date = ExactDate(choice!, calculator.Today),
                    Notes = null,
                    MaintenanceId = type.Id,
                    CreatedAt = now
                };

            case LastInterventionKind.Month:
                type.BaselineDueDate = null;
                return new Intervention
                {
                    Id = Guid.NewGuid(),
                    Date = FirstOfMonth(choice!, calculator.Today),
                    Notes = ApproximateDateNote,
                    MaintenanceId = type.Id,
                    CreatedAt = now
                };

            case LastInterventionKind.Older:
                type.BaselineDueDate = calculator.NoHistoryBaseline(DateOnly.FromDateTime(type.CreatedAt), olderThanKnown: true);
                return null;

            default:
                // « Today » is the caller's day (#480), not the UTC day of the server: the preview and the creation agree.
                type.BaselineDueDate = calculator.NoHistoryBaseline(calculator.Today, olderThanKnown: false);
                return null;
        }
    }

    /// <summary>A « Sans période » type has no « Dernière intervention » choice: only the default (Unknown) is tolerated.</summary>
    public static void EnsureNoLastInterventionChoice(LastInterventionDto? choice)
    {
        if (choice is not null && choice.Kind != LastInterventionKind.Unknown)
            throw new InvalidOperationException("lastIntervention is not allowed when intervalMonths is null.");
    }

    /// <summary>Maps the device-creation body (generated contract) onto the maintenance-type request.</summary>
    public static CreateMaintenanceRequestDto FromDeviceRequest(DeviceMaintenanceRequestDto request) => new(
        request.Name,
        request.IntervalMonths,
        request.LastIntervention,
        request.ScheduleMode is { } mode ? Enum.Parse<ScheduleMode>(mode.ToString()) : null,
        request.AnchorDay,
        request.AnchorMonth,
        request.AnchorYear,
        request.Notes);

    /// <summary>Memo storage rule: trimmed, and a blank memo is no memo (null).</summary>
    public static string? NormalizeNotes(string? notes) => string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

    private static DateOnly ExactDate(LastInterventionDto choice, DateOnly today)
    {
        if (choice.Date is not { } date)
            throw new InvalidOperationException("Last intervention: date is required.");

        if (date.Year < 1900)
            throw new InvalidOperationException("Last intervention cannot be before 1900.");
        if (date > today)
            throw new InvalidOperationException("Last intervention cannot be in the future.");
        return date;
    }

    private static DateOnly FirstOfMonth(LastInterventionDto choice, DateOnly today)
    {
        if (choice.Year is not { } year || choice.Month is not { } month || month is < 1 or > 12 || year < 1900)
            throw new InvalidOperationException("Last intervention: year and month (1-12) are required.");

        var date = new DateOnly(year, month, 1);
        if (date > today)
            throw new InvalidOperationException("Last intervention cannot be in the future.");
        return date;
    }
}

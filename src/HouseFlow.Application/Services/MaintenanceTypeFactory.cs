using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Interfaces;
using HouseFlow.Core.Entities;

namespace HouseFlow.Application.Services;

/// <summary>
/// Builds a new maintenance type and applies the R2 « Dernière intervention » choice. Shared by
/// POST /devices/{id}/maintenance-types and POST /houses/{id}/devices (catalogue default type).
/// </summary>
internal static class MaintenanceTypeFactory
{
    /// <summary>Note of the record created from a month + year choice (R2, spec wording, stored as is).</summary>
    public const string ApproximateDateNote = "Date approximative (mois)";

    public static (MaintenanceType Type, MaintenanceInstance? Record) Create(
        Guid deviceId, CreateMaintenanceTypeRequestDto request, IMaintenanceCalculatorService calculator)
    {
        var mode = request.ScheduleMode ?? ScheduleMode.AfterLastTime;
        if (request.Periodicity == Periodicity.None)
        {
            // « Sans période »: nothing of a period is accepted (400), and there is no last maintenance to choose.
            MaintenanceSchedule.Validate(Periodicity.None, request.CustomDays, request.CustomMonths, mode, request.AnchorDay, request.AnchorMonth, request.AnchorYear);
            EnsureNoLastMaintenanceChoice(request.LastMaintenance);
        }

        var (customDays, customMonths) = NormalizeCustomInterval(request.Periodicity, request.CustomDays, request.CustomMonths);
        EnsureNoIntervalInFixedDate(mode, request.Periodicity, request.CustomDays, request.CustomMonths);
        MaintenanceSchedule.Validate(request.Periodicity, customDays, customMonths, mode, request.AnchorDay, request.AnchorMonth, request.AnchorYear);

        var now = DateTime.UtcNow;
        var type = new MaintenanceType
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Periodicity = request.Periodicity,
            CustomDays = customDays,
            CustomMonths = customMonths,
            ScheduleMode = mode,
            AnchorDay = request.AnchorDay,
            AnchorMonth = request.AnchorMonth,
            AnchorYear = request.AnchorYear,
            Notes = NormalizeNotes(request.Notes),
            DeviceId = deviceId,
            CreatedAt = now
        };

        // « Sans période »: no due date, hence no baseline nor first record.
        return (type, request.Periodicity == Periodicity.None ? null : ApplyLastMaintenance(type, request.LastMaintenance, calculator, now));
    }

    /// <summary>
    /// Applies the R2 « Dernière intervention » choice to a type that has no record: « Date précise » (exact day, no
    /// note) and the legacy « Mois précis » (1st of the month, approximate note) return the record to add (the type
    /// keeps no baseline); the legacy « Plus ancien » and « Je ne sais pas » store the baseline due date.
    /// « Plus ancien » is due from the type's creation day, « Je ne sais pas » 30 days after <paramref name="now"/>.
    /// </summary>
    public static MaintenanceInstance? ApplyLastMaintenance(
        MaintenanceType type, LastMaintenanceDto? choice, IMaintenanceCalculatorService calculator, DateTime now)
    {
        switch (choice?.Kind ?? LastMaintenanceKind.Unknown)
        {
            case LastMaintenanceKind.Date:
                type.BaselineDueDate = null;
                return new MaintenanceInstance
                {
                    Id = Guid.NewGuid(),
                    Date = ExactDate(choice!, calculator.Today),
                    Notes = null,
                    MaintenanceTypeId = type.Id,
                    CreatedAt = now
                };

            case LastMaintenanceKind.Month:
                type.BaselineDueDate = null;
                return new MaintenanceInstance
                {
                    Id = Guid.NewGuid(),
                    Date = FirstOfMonth(choice!, calculator.Today),
                    Notes = ApproximateDateNote,
                    MaintenanceTypeId = type.Id,
                    CreatedAt = now
                };

            case LastMaintenanceKind.Older:
                type.BaselineDueDate = calculator.NoHistoryBaseline(type.CreatedAt, olderThanKnown: true);
                return null;

            default:
                type.BaselineDueDate = calculator.NoHistoryBaseline(now, olderThanKnown: false);
                return null;
        }
    }

    /// <summary>A « Sans période » type has no « Dernière intervention » choice: only the default (Unknown) is tolerated.</summary>
    public static void EnsureNoLastMaintenanceChoice(LastMaintenanceDto? choice)
    {
        if (choice is not null && choice.Kind != LastMaintenanceKind.Unknown)
            throw new InvalidOperationException("lastMaintenance is not allowed when periodicity is None.");
    }

    /// <summary>Maps the device-creation body (generated contract) onto the maintenance-type request.</summary>
    public static CreateMaintenanceTypeRequestDto FromDeviceRequest(DeviceMaintenanceTypeRequestDto request) => new(
        request.Name,
        Enum.Parse<Periodicity>(request.Periodicity.ToString()),
        request.CustomDays,
        request.CustomMonths,
        request.LastMaintenance,
        request.ScheduleMode is { } mode ? Enum.Parse<ScheduleMode>(mode.ToString()) : null,
        request.AnchorDay,
        request.AnchorMonth,
        request.AnchorYear,
        request.Notes);

    /// <summary>Memo storage rule: trimmed, and a blank memo is no memo (null).</summary>
    public static string? NormalizeNotes(string? notes) => string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

    /// <summary>
    /// Custom periodicity needs exactly one interval (months preferred); any other periodicity carries none.
    /// </summary>
    public static (int? CustomDays, int? CustomMonths) NormalizeCustomInterval(Periodicity periodicity, int? customDays, int? customMonths)
    {
        if (periodicity != Periodicity.Custom) return (null, null);
        if (customMonths is { } months) return (null, months);
        if (customDays is { } days) return (days, null);
        throw new InvalidOperationException("CustomMonths (or CustomDays) is required when periodicity is Custom.");
    }

    /// <summary>
    /// A fixed-date schedule follows the calendar grid of its periodicity: an interval sent in the request is
    /// refused (400) rather than silently dropped by <see cref="NormalizeCustomInterval"/>. Only the Custom grid
    /// has an interval of its own (<c>customMonths</c>); <c>customDays</c> (legacy) never has one.
    /// </summary>
    public static void EnsureNoIntervalInFixedDate(ScheduleMode mode, Periodicity periodicity, int? customDays, int? customMonths)
    {
        if (mode != ScheduleMode.FixedDate) return;
        if (customDays is not null)
            throw new InvalidOperationException("customDays is not allowed when scheduleMode is FixedDate.");
        if (customMonths is not null && periodicity != Periodicity.Custom)
            throw new InvalidOperationException("customMonths is only allowed for a Custom periodicity when scheduleMode is FixedDate.");
    }

    private static DateTime ExactDate(LastMaintenanceDto choice, DateTime today)
    {
        if (choice.Date is not { } day)
            throw new InvalidOperationException("Last intervention: date is required.");

        var date = new DateTime(day.Year, day.Month, day.Day, 0, 0, 0, DateTimeKind.Utc);
        if (date.Year < 1900)
            throw new InvalidOperationException("Last intervention cannot be before 1900.");
        if (date > today)
            throw new InvalidOperationException("Last intervention cannot be in the future.");
        return date;
    }

    private static DateTime FirstOfMonth(LastMaintenanceDto choice, DateTime today)
    {
        if (choice.Year is not { } year || choice.Month is not { } month || month is < 1 or > 12 || year < 1900)
            throw new InvalidOperationException("Last intervention: year and month (1-12) are required.");

        var date = new DateTime(year, month, 1, 0, 0, 0, DateTimeKind.Utc);
        if (date > today)
            throw new InvalidOperationException("Last intervention cannot be in the future.");
        return date;
    }
}

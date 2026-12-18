using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Interfaces;
using HouseFlow.Core.Entities;
using HouseFlow.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace HouseFlow.Application.Services;

public class MaintenanceService : IMaintenanceService
{
    private readonly IApplicationDbContext _context;
    private readonly IMaintenanceCalculatorService _calculator;
    private readonly IHouseMemberService _memberService;

    public MaintenanceService(IApplicationDbContext context, IMaintenanceCalculatorService calculator, IHouseMemberService memberService)
    {
        _context = context;
        _calculator = calculator;
        _memberService = memberService;
    }

    public async Task<IEnumerable<MaintenanceWithStatusDto>> GetDeviceMaintenancesAsync(Guid deviceId, Guid userId)
    {
        var houseId = await _context.Devices
            .Where(d => d.Id == deviceId)
            .Select(d => (Guid?)d.HouseId)
            .FirstOrDefaultAsync()
            ?? throw new KeyNotFoundException("Device not found");

        await _memberService.EnsureAccessAsync(houseId, userId, HousePermissions.Viewers);

        var snapshots = await _context.Maintenances
            .AsNoTracking()
            .Where(t => t.DeviceId == deviceId)
            .OrderBy(t => t.CreatedAt).ThenBy(t => t.Id)
            .Select(t => new MaintenanceSnapshot(
                t.Id, t.Name, t.Periodicity, t.CustomDays, t.CustomMonths, t.ScheduleMode, t.AnchorDay, t.AnchorMonth, t.AnchorYear,
                t.DeviceId, t.CreatedAt, t.BaselineDueDate,
                t.Interventions.Max(i => (DateTime?)i.Date),
                t.Notes))
            .ToListAsync();

        return snapshots.Select(_calculator.CalculateMaintenanceWithStatus).ToList();
    }

    public async Task<MaintenanceDto> CreateMaintenanceAsync(Guid deviceId, CreateMaintenanceRequestDto request, Guid userId)
    {
        var device = await _context.Devices.FirstOrDefaultAsync(d => d.Id == deviceId);
        if (device == null) throw new KeyNotFoundException("Device not found");

        await _memberService.EnsureAccessAsync(device.HouseId, userId, HousePermissions.Editors);

        var (maintenance, record) = MaintenanceFactory.Create(deviceId, request, _calculator);

        _context.Maintenances.Add(maintenance);
        if (record != null) _context.Interventions.Add(record);
        await _context.SaveChangesAsync();

        return ToDto(maintenance);
    }

    public async Task<MaintenanceDto?> UpdateMaintenanceAsync(Guid maintenanceId, UpdateMaintenanceRequestDto request, Guid userId)
    {
        var maintenance = await _context.Maintenances
            .Include(mt => mt.Device)
            .FirstOrDefaultAsync(mt => mt.Id == maintenanceId);

        if (maintenance?.Device == null) return null;

        await _memberService.EnsureAccessAsync(maintenance.Device.HouseId, userId, HousePermissions.Editors);

        var periodicity = request.Periodicity ?? maintenance.Periodicity;
        var wasWithoutPeriod = maintenance.Periodicity == Periodicity.None;
        var hasRecords = await _context.Interventions.AnyAsync(i => i.MaintenanceId == maintenanceId);
        Intervention? newRecord = null;

        if (periodicity == Periodicity.None)
        {
            // « Sans période »: whatever the request carries that belongs to a period is refused (400); what was
            // stored for the previous period (mode, anchor, interval, baseline due date) is dropped, the history stays.
            MaintenanceSchedule.Validate(Periodicity.None, request.CustomDays, request.CustomMonths,
                request.ScheduleMode ?? ScheduleMode.AfterLastTime, request.AnchorDay, request.AnchorMonth, request.AnchorYear);
            MaintenanceFactory.EnsureNoLastInterventionChoice(request.LastIntervention);
            maintenance.BaselineDueDate = null;
        }
        else if (request.LastIntervention is not null || wasWithoutPeriod && !hasRecords)
        {
            // R2 « Dernière intervention », only for a type with a period and no record yet (400 otherwise). Leaving
            // « Sans période » without a choice behaves like « Je ne sais pas » counted from today, never from the
            // creation date (the type would be overdue at once).
            if (hasRecords)
                throw new InvalidOperationException("lastIntervention is only allowed for a maintenance type without any record.");
            newRecord = MaintenanceFactory.ApplyLastIntervention(maintenance, request.LastIntervention, _calculator, DateTime.UtcNow);
        }

        // A new interval in the request replaces the stored one (months win over days when both are sent).
        var (customDays, customMonths) = request.CustomMonths is not null || request.CustomDays is not null
            ? (request.CustomMonths is null ? request.CustomDays : null, request.CustomMonths)
            : (maintenance.CustomDays, maintenance.CustomMonths);
        (customDays, customMonths) = MaintenanceFactory.NormalizeCustomInterval(periodicity, customDays, customMonths);

        // Schedule: what the request omits keeps its stored value, and the merged state is what gets validated.
        // Going back to « Après la dernière fois » clears the anchor, like a non-Custom periodicity clears the interval.
        var mode = periodicity == Periodicity.None ? ScheduleMode.AfterLastTime : request.ScheduleMode ?? maintenance.ScheduleMode;
        var anchorDay = mode == ScheduleMode.FixedDate ? request.AnchorDay ?? maintenance.AnchorDay : null;
        var anchorMonth = mode == ScheduleMode.FixedDate ? request.AnchorMonth ?? maintenance.AnchorMonth : null;
        if (mode == ScheduleMode.FixedDate && periodicity == Periodicity.Monthly && request.AnchorMonth is null)
            anchorMonth = null; // a monthly grid has no month: a stored one (from a previous quarterly/annual grid) is dropped
        var anchorYear = mode == ScheduleMode.FixedDate ? request.AnchorYear ?? maintenance.AnchorYear : null;
        if (mode == ScheduleMode.FixedDate && !MaintenanceSchedule.UsesAnchorYear(periodicity) && request.AnchorYear is null)
            anchorYear = null; // only a biennial or custom grid has a year: a stored one (from a previous such grid) is dropped
        if (mode == ScheduleMode.AfterLastTime && (request.AnchorDay is not null || request.AnchorMonth is not null || request.AnchorYear is not null))
            throw new InvalidOperationException("anchorDay, anchorMonth and anchorYear are only allowed when scheduleMode is FixedDate.");
        MaintenanceFactory.EnsureNoIntervalInFixedDate(mode, periodicity, request.CustomDays, request.CustomMonths);
        MaintenanceSchedule.Validate(periodicity, customDays, customMonths, mode, anchorDay, anchorMonth, anchorYear);

        if (request.Name != null) maintenance.Name = request.Name;
        maintenance.Periodicity = periodicity;
        maintenance.CustomDays = customDays;
        maintenance.CustomMonths = customMonths;
        maintenance.ScheduleMode = mode;
        maintenance.AnchorDay = anchorDay;
        maintenance.AnchorMonth = anchorMonth;
        maintenance.AnchorYear = anchorYear;
        // Memo: absent (null) keeps the stored one, an empty or blank string clears it.
        if (request.Notes != null) maintenance.Notes = MaintenanceFactory.NormalizeNotes(request.Notes);
        maintenance.UpdatedAt = DateTime.UtcNow;
        if (newRecord != null) _context.Interventions.Add(newRecord);

        await _context.SaveChangesAsync();

        // The next due date is derived on read from the last record: changing the periodicity recalculates it (M4).
        return ToDto(maintenance);
    }

    public async Task<bool> DeleteMaintenanceAsync(Guid maintenanceId, Guid userId)
    {
        var maintenance = await _context.Maintenances
            .Include(mt => mt.Device)
            .FirstOrDefaultAsync(mt => mt.Id == maintenanceId);

        if (maintenance?.Device == null) return false;

        await _memberService.EnsureAccessAsync(maintenance.Device.HouseId, userId, HousePermissions.Editors);

        _context.Maintenances.Remove(maintenance);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<InterventionDto> CreateInterventionAsync(Guid maintenanceId, CreateInterventionRequestDto request, Guid userId)
    {
        var maintenance = await _context.Maintenances
            .Include(mt => mt.Device)
            .FirstOrDefaultAsync(mt => mt.Id == maintenanceId);

        if (maintenance?.Device == null) throw new KeyNotFoundException("Maintenance type not found");

        var access = await EnsureCanLogAsync(maintenance.Device.HouseId, userId);

        if (NotInFutureAttribute.IsInFuture(request.Date))
            throw new InvalidOperationException("Intervention date cannot be in the future");

        // Same rule as the edit: a caller who cannot see costs (tenant without canViewCosts) has
        // no say on them either — what they send is ignored, never stored nor echoed back.
        var canViewCosts = HousePermissions.CanViewCosts(access);

        var instance = new Intervention
        {
            Id = Guid.NewGuid(),
            // A calendar day, carried as its UTC midnight like every read (…T00:00:00Z).
            Date = ParisClock.AsDate(request.Date),
            Cost = canViewCosts ? request.Cost : null,
            Provider = canViewCosts ? NullIfBlank(request.Provider) : null,
            Notes = request.Notes,
            MaintenanceId = maintenanceId,
            CreatedAt = DateTime.UtcNow
        };

        _context.Interventions.Add(instance);
        await _context.SaveChangesAsync();

        return ToDto(instance, maintenance.Name, hideCosts: !canViewCosts);
    }

    public async Task<InterventionsResponseDto> GetDeviceInterventionsAsync(Guid deviceId, Guid userId)
    {
        var device = await _context.Devices
            .AsNoTracking()
            .Include(d => d.Maintenances)
                .ThenInclude(mt => mt.Interventions)
            .FirstOrDefaultAsync(d => d.Id == deviceId);

        if (device == null) throw new KeyNotFoundException("Device not found");

        var access = await _memberService.GetAccessInfoAsync(device.HouseId, userId);
        _memberService.EnsureAccess(access, HousePermissions.Viewers);

        // Hide costs if tenant without canViewCosts permission
        var hideCosts = _memberService.ShouldHideCosts(access);

        var instances = device.Maintenances
            .SelectMany(mt => mt.Interventions.Select(i => new InterventionDto(
                i.Id,
                i.Date,
                hideCosts ? null : i.Cost,
                hideCosts ? null : i.Provider,
                i.Notes,
                i.MaintenanceId,
                mt.Name,
                i.CreatedAt
            )))
            .OrderByDescending(i => i.Date)
            .ToList();

        var totalSpent = hideCosts ? 0 : instances.Sum(i => i.Cost ?? 0);

        return new InterventionsResponseDto(instances, totalSpent, instances.Count);
    }

    public async Task<InterventionDto?> UpdateInterventionAsync(Guid interventionId, UpdateInterventionRequestDto request, Guid userId)
    {
        var instance = await _context.Interventions
            .Include(i => i.Maintenance)
                .ThenInclude(mt => mt!.Device)
            .FirstOrDefaultAsync(i => i.Id == interventionId);

        if (instance?.Maintenance?.Device == null) return null;

        // R5: whoever may log a record may also edit one (tenant included).
        var access = await EnsureCanLogAsync(instance.Maintenance.Device.HouseId, userId);

        // Replacement semantics: the optional fields take the value sent (null clears them); the
        // required date is kept when omitted.
        if (request.Date != null)
        {
            if (NotInFutureAttribute.IsInFuture(request.Date.Value))
                throw new InvalidOperationException("Intervention date cannot be in the future");
            instance.Date = ParisClock.AsDate(request.Date.Value);
        }
        // A caller who cannot see costs (tenant without canViewCosts) never received them: keep them.
        var canViewCosts = HousePermissions.CanViewCosts(access);
        if (canViewCosts)
        {
            instance.Cost = request.Cost;
            instance.Provider = NullIfBlank(request.Provider);
        }
        instance.Notes = NullIfBlank(request.Notes);
        instance.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return ToDto(instance, instance.Maintenance.Name, hideCosts: !canViewCosts);
    }

    public async Task<bool> DeleteInterventionAsync(Guid interventionId, Guid userId)
    {
        var instance = await _context.Interventions
            .Include(i => i.Maintenance)
                .ThenInclude(mt => mt!.Device)
            .FirstOrDefaultAsync(i => i.Id == interventionId);

        if (instance?.Maintenance?.Device == null) return false;

        // R5: deleting a record is for the owner and RW collaborators, not tenants.
        await _memberService.EnsureAccessAsync(instance.Maintenance.Device.HouseId, userId, HousePermissions.Editors);

        // R2: nothing to recompute here — the next due date is derived on read from the latest
        // remaining record, or from the type's no-history baseline once none is left.
        _context.Interventions.Remove(instance);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<DueDatesResponseDto> GetDueDatesAsync(Guid userId, int? limit = null)
    {
        var tasks = await GetAllTasksAsync(userId);
        var toHandle = tasks.Where(IsToHandle).ToList();

        var overdueCount = toHandle.Count(t => t.Status == MaintenanceStatuses.Overdue);
        var pendingCount = toHandle.Count - overdueCount;
        var result = limit.HasValue ? toHandle.Take(limit.Value).ToList() : toHandle;

        return new DueDatesResponseDto(result, overdueCount, pendingCount);
    }

    public async Task<DashboardDto> GetDashboardAsync(Guid userId)
    {
        var tasks = await GetAllTasksAsync(userId);
        var toHandle = tasks.Where(IsToHandle).ToList();
        var overdueCount = toHandle.Count(t => t.Status == MaintenanceStatuses.Overdue);

        return new DashboardDto(
            toHandle,
            toHandle.Count,
            overdueCount,
            toHandle.Count - overdueCount,
            tasks.Count - toHandle.Count,
            tasks.Count,
            tasks.FirstOrDefault(t => t.Status == MaintenanceStatuses.UpToDate));
    }

    private static bool IsToHandle(DueDateDto task) =>
        task.Status is MaintenanceStatuses.Overdue or MaintenanceStatuses.Pending;

    /// <summary>
    /// Every maintenance type of every house the user can see, with its R1 status, sorted by next due
    /// date (overdue ones come first by construction), then by name. One SQL statement.
    /// </summary>
    private async Task<List<DueDateDto>> GetAllTasksAsync(Guid userId)
    {
        var rows = await (
            from t in _context.Maintenances.AsNoTracking()
            let d = t.Device!
            let h = d.House!
            where h.UserId == userId || h.Members.Any(m => m.UserId == userId)
            // « Sans période »: no due date, no status — never a task to handle nor counted.
            where t.Periodicity != Periodicity.None
            select new
            {
                t.Id,
                t.Name,
                t.Periodicity,
                t.CustomDays,
                t.CustomMonths,
                t.ScheduleMode,
                t.AnchorDay,
                t.AnchorMonth,
                t.AnchorYear,
                t.CreatedAt,
                t.BaselineDueDate,
                t.Notes,
                LastInterventionDate = t.Interventions.Max(i => (DateTime?)i.Date),
                DeviceId = d.Id,
                DeviceName = d.Name,
                DeviceType = d.Type,
                HouseId = h.Id,
                HouseName = h.Name,
                IsOwner = h.UserId == userId,
                MemberRole = h.Members.Where(m => m.UserId == userId).Select(m => (HouseRole?)m.Role).FirstOrDefault(),
                MemberCanLog = h.Members.Where(m => m.UserId == userId).Select(m => (bool?)m.CanLogInterventions).FirstOrDefault(),
                MemberCanViewCosts = h.Members.Where(m => m.UserId == userId).Select(m => (bool?)m.CanViewCosts).FirstOrDefault()
            }
        ).ToListAsync();

        var today = _calculator.Today;

        return rows
            .Select(r =>
            {
                var snapshot = new MaintenanceSnapshot(r.Id, r.Name, r.Periodicity, r.CustomDays, r.CustomMonths,
                    r.ScheduleMode, r.AnchorDay, r.AnchorMonth, r.AnchorYear, r.DeviceId, r.CreatedAt, r.BaselineDueDate, r.LastInterventionDate);
                var nextDueDate = _calculator.CalculateNextDueDate(snapshot);
                var access = r.IsOwner
                    ? new HouseAccessInfo(HouseRole.Owner, true, true)
                    : new HouseAccessInfo(r.MemberRole, r.MemberCanViewCosts ?? false, r.MemberCanLog ?? false);

                return new DueDateDto(
                    r.Id,
                    r.Name,
                    r.DeviceId,
                    r.DeviceName,
                    r.DeviceType,
                    r.HouseId,
                    r.HouseName,
                    _calculator.CalculateStatus(nextDueDate, today, snapshot.Schedule),
                    nextDueDate,
                    r.LastInterventionDate,
                    r.Periodicity.ToString(),
                    r.ScheduleMode.ToString(),
                    r.AnchorDay,
                    r.AnchorMonth,
                    r.AnchorYear,
                    r.CustomDays,
                    r.CustomMonths,
                    HousePermissions.CanLogInterventions(access),
                    HousePermissions.Capabilities(access),
                    r.Notes);
            })
            .OrderBy(t => t.NextDueDate)
            .ThenBy(t => t.MaintenanceName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>R5: owner, RW collaborator, or tenant (unless the owner turned its logging right off).</summary>
    private async Task<HouseAccessInfo> EnsureCanLogAsync(Guid houseId, Guid userId)
    {
        var access = await _memberService.GetAccessInfoAsync(houseId, userId);
        if (access.Role == null)
            throw new UnauthorizedAccessException("Access denied to this device");
        if (!HousePermissions.CanLogInterventions(access))
            throw new UnauthorizedAccessException("You don't have permission to log an intervention");
        return access;
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static MaintenanceDto ToDto(Maintenance type) => new(
        type.Id,
        type.Name,
        type.Periodicity,
        type.CustomDays,
        type.CustomMonths,
        type.ScheduleMode,
        type.AnchorDay,
        type.AnchorMonth,
        type.AnchorYear,
        type.DeviceId,
        type.CreatedAt,
        type.Notes
    );

    private static InterventionDto ToDto(Intervention instance, string typeName, bool hideCosts = false) => new(
        instance.Id,
        instance.Date,
        hideCosts ? null : instance.Cost,
        hideCosts ? null : instance.Provider,
        instance.Notes,
        instance.MaintenanceId,
        typeName,
        instance.CreatedAt
    );
}

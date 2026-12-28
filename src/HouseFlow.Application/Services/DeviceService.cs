using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Interfaces;
using HouseFlow.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace HouseFlow.Application.Services;

public class DeviceService : IDeviceService
{
    private readonly IApplicationDbContext _context;
    private readonly IMaintenanceCalculatorService _calculator;
    private readonly IHouseMemberService _memberService;

    public DeviceService(IApplicationDbContext context, IMaintenanceCalculatorService calculator, IHouseMemberService memberService)
    {
        _context = context;
        _calculator = calculator;
        _memberService = memberService;
    }

    public async Task<DeviceDetailDto?> GetDeviceDetailAsync(Guid deviceId, Guid userId)
    {
        // Device-level scalars and aggregates, one row, computed once by PostgreSQL — sum(Cost)/count(*)
        // across all instances instead of loading every instance to sum them in memory. Kept out of the
        // per-type projection below: a correlated subquery in a SELECT list runs once per output row, so
        // folding these into the (fan-out) per-type query would recompute the same device-wide aggregate
        // once per maintenance type instead of once per device.
        var device = await _context.Devices
            .AsNoTracking()
            .Where(d => d.Id == deviceId)
            .Select(d => new
            {
                d.Id,
                d.Name,
                d.Type,
                d.Brand,
                d.Model,
                d.InstallDate,
                d.HouseId,
                HouseName = d.House!.Name,
                d.CreatedAt,
                d.ArchivedAt,
                MaintenancesCount = d.Maintenances.Count,
                TotalSpent = d.Maintenances.SelectMany(mt => mt.Interventions).Sum(i => (decimal?)i.Cost),
                HasAnyCost = d.Maintenances.SelectMany(mt => mt.Interventions).Any(i => i.Cost != null),
                MaintenanceCount = d.Maintenances.SelectMany(mt => mt.Interventions).Count()
            })
            .FirstOrDefaultAsync();

        if (device == null) return null;

        // Any member can view devices. Role, cost visibility and logging right are resolved from the same
        // access row instead of separate calls each re-querying the house membership (H1).
        var access = await _memberService.GetAccessInfoAsync(device.HouseId, userId);
        _memberService.EnsureAccess(access, HousePermissions.Viewers);
        var hideCosts = _memberService.ShouldHideCosts(access);

        // Flat projection: one row per maintenance type, only what the calculator needs.
        var typeRows = await (
            from t in _context.Maintenances
            where t.DeviceId == deviceId
            orderby t.CreatedAt, t.Id
            select new
            {
                t.Id,
                t.Name,
                t.IntervalMonths,
                t.ScheduleMode,
                t.AnchorDay,
                t.AnchorMonth,
                t.AnchorYear,
                t.CreatedAt,
                t.Notes,
                LastInterventionDate = t.Interventions.Max(i => (DateOnly?)i.Date)
            }
        ).ToListAsync();

        // An archived device keeps its history but its types have no due date and no status (the calculator decides:
        // status none, every state counter at 0), so the page shows them as they are, without any state.
        var snapshots = typeRows
            .Select(r => new MaintenanceSnapshot(r.Id, r.Name, r.IntervalMonths,
                r.ScheduleMode, r.AnchorDay, r.AnchorMonth, r.AnchorYear, deviceId,
                r.CreatedAt, r.LastInterventionDate, r.Notes, device.ArchivedAt != null))
            .ToList();

        var summary = _calculator.Summarize(snapshots);
        var maintenances = MaintenanceOrdering.ForDevice(snapshots.Select(s => _calculator.CalculateMaintenanceWithStatus(s)));
        // When no instance has a non-null cost, Postgres's SUM() has nothing to add and the Npgsql provider
        // COALESCEs it to the literal 0.0 (scale 1), whereas the in-memory LINQ Sum() this replaces yields a
        // scale-0 0m for the same case; System.Text.Json serializes those differently ("0.0" vs "0"). Use a
        // real scale-0 zero for that case instead of trusting the SQL-side literal (see #218).
        var totalSpent = hideCosts || !device.HasAnyCost ? 0m : device.TotalSpent!.Value;

        return new DeviceDetailDto(
            device.Id,
            device.Name,
            device.Type,
            device.Brand,
            device.Model,
            device.InstallDate,
            device.HouseId,
            device.CreatedAt,
            summary.Status,
            summary.Pending,
            device.MaintenancesCount,
            maintenances,
            totalSpent,
            device.MaintenanceCount,
            summary.Overdue,
            summary.UpToDate,
            device.HouseName,
            access.Role!.Value.ToString(),
            HousePermissions.Capabilities(access),
            summary.ToFill,
            summary.NoPeriod,
            device.ArchivedAt
        );
    }

    public async Task<DeviceDto> CreateDeviceAsync(Guid houseId, CreateDeviceRequestDto request, Guid userId)
    {
        await _memberService.EnsureAccessAsync(houseId, userId, HousePermissions.Editors);

        var device = new Device
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Type = request.Type,
            Brand = request.Brand,
            Model = request.Model,
            InstallDate = request.InstallDate,
            HouseId = houseId,
            CreatedAt = DateTime.UtcNow
        };

        _context.Devices.Add(device);

        // Catalogue type (M2 / P06): its default maintenance type is created in the same SaveChanges,
        // so a failure on the type leaves no orphan device behind.
        if (request.Maintenance is { } maintenance)
        {
            var (type, record) = MaintenanceFactory.Create(
                device.Id, MaintenanceFactory.FromDeviceRequest(maintenance), _calculator);
            _context.Maintenances.Add(type);
            if (record != null) _context.Interventions.Add(record);
        }

        await _context.SaveChangesAsync();

        return ToDto(device);
    }

    public async Task<DeviceDto?> UpdateDeviceAsync(Guid deviceId, UpdateDeviceRequestDto request, Guid userId)
    {
        var device = await _context.Devices.FirstOrDefaultAsync(d => d.Id == deviceId);
        if (device == null) return null;

        await _memberService.EnsureAccessAsync(device.HouseId, userId, HousePermissions.Editors);
        DeviceArchive.EnsureNotArchived(device);

        // Replacement semantics: the optional fields take the value sent (null clears them); the
        // required name and type are kept when omitted.
        if (request.Name != null) device.Name = request.Name;
        if (request.Type != null) device.Type = request.Type;
        device.Brand = string.IsNullOrWhiteSpace(request.Brand) ? null : request.Brand;
        device.Model = string.IsNullOrWhiteSpace(request.Model) ? null : request.Model;
        device.InstallDate = request.InstallDate;
        device.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return ToDto(device);
    }

    public async Task<bool> DeleteDeviceAsync(Guid deviceId, Guid userId)
    {
        var device = await _context.Devices.FirstOrDefaultAsync(d => d.Id == deviceId);
        if (device == null) return false;

        await _memberService.EnsureAccessAsync(device.HouseId, userId, HousePermissions.Editors);

        // An archived device can still be deleted, with its history.
        _context.Devices.Remove(device);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<DeviceDto?> ArchiveDeviceAsync(Guid deviceId, Guid userId)
    {
        var device = await _context.Devices.FirstOrDefaultAsync(d => d.Id == deviceId);
        if (device == null) return null;

        await _memberService.EnsureAccessAsync(device.HouseId, userId, HousePermissions.Editors);

        // Idempotent: a device that is already archived keeps the date it was archived on.
        if (!device.IsArchived)
        {
            // PostgreSQL keeps microseconds: truncate so the response matches what later reads return.
            var now = DateTime.UtcNow;
            device.ArchivedAt = new DateTime(now.Ticks - now.Ticks % 10, DateTimeKind.Utc);
            await _context.SaveChangesAsync();
        }

        return ToDto(device);
    }

    public async Task<DeviceDto?> UnarchiveDeviceAsync(Guid deviceId, Guid userId)
    {
        var device = await _context.Devices.FirstOrDefaultAsync(d => d.Id == deviceId);
        if (device == null) return null;

        await _memberService.EnsureAccessAsync(device.HouseId, userId, HousePermissions.Editors);

        // Nothing to recompute: the due dates are derived on read from the history, which was kept.
        if (device.IsArchived)
        {
            device.ArchivedAt = null;
            await _context.SaveChangesAsync();
        }

        return ToDto(device);
    }

    private static DeviceDto ToDto(Device device) => new(
        device.Id,
        device.Name,
        device.Type,
        device.Brand,
        device.Model,
        device.InstallDate,
        device.HouseId,
        device.CreatedAt,
        device.ArchivedAt
    );
}

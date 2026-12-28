using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Interfaces;
using HouseFlow.Core;
using HouseFlow.Core.Entities;
using HouseFlow.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace HouseFlow.Application.Services;

public class HouseService : IHouseService
{
    private readonly IApplicationDbContext _context;
    private readonly IMaintenanceCalculatorService _calculator;
    private readonly IHouseMemberService _memberService;

    public HouseService(IApplicationDbContext context, IMaintenanceCalculatorService calculator, IHouseMemberService memberService)
    {
        _context = context;
        _calculator = calculator;
        _memberService = memberService;
    }

    public async Task<HousesListResponseDto> GetUserHousesAsync(Guid userId)
    {
        // Houses the user owns or is a member of.
        var accessibleHouses = _context.Houses
            .AsNoTracking()
            .Where(h => h.UserId == userId || h.Members.Any(m => m.UserId == userId));

        // Flat projection: one row per (house, maintenance type), houses/devices with none kept via
        // DefaultIfEmpty. Only what the calculator needs is read — never the full entity graph — so this
        // is a single SQL statement (see issue #218).
        //
        // Role is resolved inline against `h`: EF Core cannot translate a further subquery (the devices/types
        // flattening below) correlated through a member of an already-`.Select()`-projected shape, even a plain
        // scalar one — it fails to push the correlation past that projection boundary, and would silently fall
        // back to the N+1 this rewrite exists to remove. The rule itself (ownership first, then membership)
        // mirrors HouseMemberService.GetUserRoleAsync exactly.
        var rows = await (
            from h in accessibleHouses
            from mt in (
                from d in _context.Devices
                where d.HouseId == h.Id && d.ArchivedAt == null
                from t in d.Maintenances
                select new
                {
                    t.IntervalMonths, t.ScheduleMode, t.AnchorDay, t.AnchorMonth, t.AnchorYear, t.CreatedAt,
                    LastDate = t.Interventions.Max(i => (DateOnly?)i.Date)
                }
            ).DefaultIfEmpty()
            orderby h.Id
            select new
            {
                h.Id,
                h.Name,
                h.Address,
                h.ZipCode,
                h.City,
                h.CreatedAt,
                h.ColorKey,
                Role = h.UserId == userId
                    ? (HouseRole?)HouseRole.Owner
                    : h.Members.Where(m => m.UserId == userId).Select(m => (HouseRole?)m.Role).FirstOrDefault(),
                DeviceCount = h.Devices.Count(d => d.ArchivedAt == null),
                MembersCount = 1 + h.Members.Count(m => m.UserId != h.UserId),
                mt.IntervalMonths,
                ScheduleMode = (ScheduleMode?)mt.ScheduleMode,
                mt.AnchorDay,
                mt.AnchorMonth,
                mt.AnchorYear,
                TypeCreatedAt = (DateTime?)mt.CreatedAt,
                LastInterventionDate = mt.LastDate
            }
        ).ToListAsync();

        // Device chips of the C4 cards: one light second statement (constant, not per house).
        var devicesByHouse = (await (
            from h in accessibleHouses
            from d in h.Devices
            where d.ArchivedAt == null
            select new { d.HouseId, d.Id, d.CreatedAt, d.Type }
        ).ToListAsync()).ToLookup(d => d.HouseId, d => (d.CreatedAt, d.Id, d.Type));

        var houseSummaries = rows
            .Where(r => r.Role != null)
            .GroupBy(r => r.Id)
            .Select(g =>
            {
                var first = g.First();
                var summary = _calculator.Summarize(g
                    .Where(r => r.TypeCreatedAt != null)
                    .Select(r => Snapshot(null, r.IntervalMonths,
                        r.ScheduleMode!.Value, r.AnchorDay, r.AnchorMonth, r.AnchorYear, r.TypeCreatedAt!.Value, r.LastInterventionDate)));

                return new HouseSummaryDto(
                    first.Id,
                    first.Name,
                    first.Address,
                    first.ZipCode,
                    first.City,
                    first.CreatedAt,
                    first.ColorKey,
                    first.DeviceCount,
                    summary.Pending,
                    summary.Overdue,
                    first.Role!.Value.ToString(),
                    summary.Status,
                    summary.UpToDate,
                    summary.All,
                    DeviceChips.TypesInCreationOrder(devicesByHouse[first.Id]),
                    first.MembersCount,
                    summary.ToFill,
                    summary.NoPeriod
                );
            })
            .ToList();

        // Worst status first, then name: the order is the backend's (the clients show the list as received).
        houseSummaries = MaintenanceOrdering.ByAggregateStatus(houseSummaries, h => h.Status, h => h.Name, h => h.Id);

        // Owned houses are all in the list (the owner always has access), so the rotation needs no extra query.
        var nextColorKey = HouseColors.Next(houseSummaries
            .Where(h => h.UserRole == nameof(HouseRole.Owner))
            .Select(h => h.ColorKey));

        return new HousesListResponseDto(houseSummaries, nextColorKey);
    }

    public async Task<HouseDetailDto?> GetHouseDetailAsync(Guid houseId, Guid userId, bool includeArchived = false)
    {
        var houseInfo = await _context.Houses
            .AsNoTracking()
            .Where(h => h.Id == houseId)
            .Select(h => new
            {
                h.Id, h.Name, h.Address, h.ZipCode, h.City, h.CreatedAt, h.ColorKey,
                DeviceCount = h.Devices.Count(d => d.ArchivedAt == null),
                MembersCount = 1 + h.Members.Count(m => m.UserId != h.UserId)
            })
            .FirstOrDefaultAsync();

        // 404 when the house does not exist, 403 when it exists but the caller is not a member
        // (same convention as devices and maintenance types).
        if (houseInfo == null) return null;

        var access = await _memberService.GetAccessInfoAsync(houseId, userId);
        _memberService.EnsureAccess(access, HousePermissions.Viewers);

        // Active devices only: they are the ones the statuses, the counters and the chips are about.
        var active = await LoadDeviceSummariesAsync(houseId, archived: false);
        var deviceSummaries = MaintenanceOrdering.ByAggregateStatus(
            active.Select(x => x.Summary).ToList(), d => d.Status, d => d.Name, d => d.Id);

        // Archived devices, only when asked for: their types classify as none, so they have no status and no counter.
        // Most recently archived first, then name.
        List<DeviceSummaryDto>? archivedDevices = null;
        if (includeArchived)
        {
            archivedDevices = (await LoadDeviceSummariesAsync(houseId, archived: true))
                .Select(x => x.Summary)
                .OrderByDescending(d => d.ArchivedAt)
                .ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(d => d.Id)
                .ToList();
        }

        var houseSummary = _calculator.Summarize(active.SelectMany(x => x.Snapshots));

        return new HouseDetailDto(
            houseInfo.Id,
            houseInfo.Name,
            houseInfo.Address,
            houseInfo.ZipCode,
            houseInfo.City,
            houseInfo.CreatedAt,
            houseInfo.ColorKey,
            houseInfo.DeviceCount,
            houseSummary.Pending,
            houseSummary.Overdue,
            deviceSummaries,
            access.Role!.Value.ToString(),
            houseSummary.Status,
            houseSummary.UpToDate,
            houseSummary.All,
            HousePermissions.Capabilities(access),
            DeviceChips.TypesInCreationOrder(deviceSummaries.Select(d => (d.CreatedAt, d.Id, d.Type))),
            houseInfo.MembersCount,
            houseSummary.ToFill,
            houseSummary.NoPeriod,
            archivedDevices
        );
    }

    /// <summary>
    /// The devices of a house (the active ones, or the archived ones) with their maintenance snapshots and their summary.
    /// Flat projection: one row per (device, maintenance type), single SQL statement. A type of an archived device is
    /// classified none by the calculator, so an archived device has the status none and no counter.
    /// </summary>
    private async Task<List<(DeviceSummaryDto Summary, List<MaintenanceSnapshot> Snapshots)>> LoadDeviceSummariesAsync(
        Guid houseId, bool archived)
    {
        var deviceRows = await (
            from d in _context.Devices
            where d.HouseId == houseId && (d.ArchivedAt != null) == archived
            from t in d.Maintenances.DefaultIfEmpty()
            orderby d.Id
            select new
            {
                d.Id,
                d.Name,
                d.Type,
                d.Brand,
                d.Model,
                d.InstallDate,
                d.CreatedAt,
                d.ArchivedAt,
                MaintenancesCount = d.Maintenances.Count,
                TypeName = t.Name,
                t.IntervalMonths,
                ScheduleMode = (ScheduleMode?)t.ScheduleMode,
                t.AnchorDay,
                t.AnchorMonth,
                t.AnchorYear,
                TypeCreatedAt = (DateTime?)t.CreatedAt,
                LastInterventionDate = t.Interventions.Max(i => (DateOnly?)i.Date)
            }
        ).ToListAsync();

        return deviceRows
            .GroupBy(r => r.Id)
            .Select(g =>
            {
                var device = g.First();
                var snapshots = g
                    .Where(r => r.TypeCreatedAt != null)
                    .Select(r => Snapshot(r.TypeName, r.IntervalMonths,
                        r.ScheduleMode!.Value, r.AnchorDay, r.AnchorMonth, r.AnchorYear, r.TypeCreatedAt!.Value, r.LastInterventionDate,
                        deviceArchived: archived))
                    .ToList();
                var summary = _calculator.Summarize(snapshots);
                var next = _calculator.MostUrgent(snapshots);
                var dto = new DeviceSummaryDto(
                    device.Id,
                    device.Name,
                    device.Type,
                    device.Brand,
                    device.Model,
                    device.InstallDate,
                    houseId,
                    device.CreatedAt,
                    summary.Status,
                    summary.Pending,
                    device.MaintenancesCount,
                    summary.Overdue,
                    summary.UpToDate,
                    next?.NextDueDate,
                    next?.Name,
                    summary.ToFill,
                    summary.NoPeriod,
                    device.ArchivedAt);
                return (dto, snapshots);
            })
            .ToList();
    }

    /// <summary>
    /// Snapshot of a projected row. Id/DeviceId are irrelevant to status calculation and left at their defaults;
    /// the name feeds the device's most urgent maintenance (C4 subtitle).
    /// </summary>
    private static MaintenanceSnapshot Snapshot(
        string? name, int? intervalMonths, ScheduleMode scheduleMode,
        int? anchorDay, int? anchorMonth, int? anchorYear, DateTime createdAt, DateOnly? lastInterventionDate,
        bool deviceArchived = false) =>
        new(Guid.Empty, name ?? string.Empty, intervalMonths, scheduleMode, anchorDay, anchorMonth, anchorYear,
            Guid.Empty, createdAt,
            lastInterventionDate, null, deviceArchived);

    public async Task<HouseDto> CreateHouseAsync(CreateHouseRequestDto request, Guid userId)
    {
        var colorKey = request.ColorKey is { } requested
            ? HouseColorKeys.ToKey(requested)
            : HouseColors.Next(await _context.Houses
                .Where(h => h.UserId == userId)
                .Select(h => h.ColorKey)
                .ToListAsync());

        var house = new House
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Address = NullIfBlank(request.Address),
            ZipCode = NullIfBlank(request.ZipCode),
            City = NullIfBlank(request.City),
            ColorKey = colorKey,
            UserId = userId,
            CreatedAt = DateTime.UtcNow
        };

        _context.Houses.Add(house);

        // Also create Owner membership
        var member = new HouseMember
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            HouseId = house.Id,
            Role = HouseRole.Owner,
            CanLogInterventions = true,
            CreatedAt = DateTime.UtcNow
        };
        _context.HouseMembers.Add(member);

        await _context.SaveChangesAsync();

        return new HouseDto(
            house.Id,
            house.Name,
            house.Address,
            house.ZipCode,
            house.City,
            house.CreatedAt,
            house.ColorKey
        );
    }

    public async Task<HouseDto?> UpdateHouseAsync(Guid houseId, UpdateHouseRequestDto request, Guid userId)
    {
        var house = await _context.Houses.FirstOrDefaultAsync(h => h.Id == houseId);
        if (house == null) return null;

        // Only owner can update house
        await _memberService.EnsureAccessAsync(houseId, userId, HousePermissions.Owners);

        // Partial update: an omitted (null) field is kept; an emptied one ("" or blanks) clears it —
        // stored as null, the same "no address" as a house created without one.
        if (request.Name != null) house.Name = request.Name;
        if (request.Address != null) house.Address = NullIfBlank(request.Address);
        if (request.ZipCode != null) house.ZipCode = NullIfBlank(request.ZipCode);
        if (request.City != null) house.City = NullIfBlank(request.City);
        if (request.ColorKey is { } colorKey) house.ColorKey = HouseColorKeys.ToKey(colorKey);
        house.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return new HouseDto(
            house.Id,
            house.Name,
            house.Address,
            house.ZipCode,
            house.City,
            house.CreatedAt,
            house.ColorKey
        );
    }

    public async Task<bool> DeleteHouseAsync(Guid houseId, Guid userId)
    {
        var house = await _context.Houses.FirstOrDefaultAsync(h => h.Id == houseId);
        if (house == null) return false;

        // Only owner can delete house
        await _memberService.EnsureAccessAsync(houseId, userId, HousePermissions.Owners);

        _context.Houses.Remove(house);
        await _context.SaveChangesAsync();
        return true;
    }

    /// <summary>Optional free-text field: blanks are "not provided" (null), otherwise trimmed.</summary>
    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

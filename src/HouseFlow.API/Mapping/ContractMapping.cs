using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Core.Entities;
using C = HouseFlow.Contracts;

namespace HouseFlow.API.Mapping;

/// <summary>
/// Application DTO → generated contract type (<c>specs/openapi.yaml</c>) for the operations whose controller inherits a
/// generated base (#552). The services keep their own DTOs (strings for the statuses and roles, mutable counters);
/// the controller answers with the contract type, so the HTTP shape is the one the contract declares and the compiler
/// notices a divergence. Enums are parsed from the strings of the services (« up_to_date » ↔ <c>Up_to_date</c>).
/// </summary>
public static partial class ContractMapping
{
    private static TEnum? Parse<TEnum>(string? value) where TEnum : struct, Enum =>
        string.IsNullOrEmpty(value) ? null : System.Enum.Parse<TEnum>(value, ignoreCase: true);

    private static TEnum ParseRequired<TEnum>(string value) where TEnum : struct, Enum =>
        System.Enum.Parse<TEnum>(value, ignoreCase: true);

    private static List<TOut> Map<TIn, TOut>(IEnumerable<TIn> items, Func<TIn, TOut> map) => items.Select(map).ToList();

    // ---------------------------------------------------------------------------------------- houses

    public static C.HousesListResponse ToContract(this HousesListResponseDto source) => new(
        houses: Map(source.Houses, ToContract),
        nextColorKey: ParseRequired<C.HouseColorKey>(source.NextColorKey));

    public static C.House ToContract(this HouseDto source) => new(
        address: source.Address,
        city: source.City,
        colorKey: ParseRequired<C.HouseColorKey>(source.ColorKey),
        createdAt: source.CreatedAt,
        id: source.Id,
        name: source.Name,
        zipCode: source.ZipCode);

    public static C.HouseSummary ToContract(this HouseSummaryDto source) => new(
        address: source.Address,
        city: source.City,
        colorKey: ParseRequired<C.HouseColorKey>(source.ColorKey),
        createdAt: source.CreatedAt,
        devicesCount: source.DevicesCount,
        deviceTypes: source.DeviceTypes?.ToList(),
        id: source.Id,
        maintenancesCount: source.MaintenancesCount,
        membersCount: source.MembersCount,
        name: source.Name,
        noPeriodCount: source.NoPeriodCount,
        overdueCount: source.OverdueCount,
        pendingCount: source.PendingCount,
        status: Parse<C.MaintenanceStatus>(source.Status),
        toFillCount: source.ToFillCount,
        upToDateCount: source.UpToDateCount,
        userRole: source.UserRole,
        zipCode: source.ZipCode);

    public static C.HouseDetail ToContract(this HouseDetailDto source) => new(
        address: source.Address,
        capabilities: source.Capabilities.ToContract(),
        city: source.City,
        colorKey: ParseRequired<C.HouseColorKey>(source.ColorKey),
        createdAt: source.CreatedAt,
        archivedDevices: source.ArchivedDevices is { } archived ? Map(archived, ToContract) : null,
        devices: Map(source.Devices, ToContract),
        devicesCount: source.DevicesCount,
        deviceTypes: source.DeviceTypes.ToList(),
        id: source.Id,
        maintenancesCount: source.MaintenancesCount,
        membersCount: source.MembersCount,
        name: source.Name,
        noPeriodCount: source.NoPeriodCount,
        overdueCount: source.OverdueCount,
        pendingCount: source.PendingCount,
        status: Parse<C.MaintenanceStatus>(source.Status),
        toFillCount: source.ToFillCount,
        upToDateCount: source.UpToDateCount,
        userRole: source.UserRole,
        zipCode: source.ZipCode);

    public static C.Capabilities ToContract(this CapabilitiesDto source) => new(
        canDelete: source.CanDelete,
        canEditDevices: source.CanEditDevices,
        canInviteTenants: source.CanInviteTenants,
        canLogInterventions: source.CanLogInterventions,
        canManageHouse: source.CanManageHouse,
        canManageMembers: source.CanManageMembers,
        canViewCosts: source.CanViewCosts);

    // ---------------------------------------------------------------------------------------- devices

    public static C.Device ToContract(this DeviceDto source) => new(
        archivedAt: source.ArchivedAt,
        brand: source.Brand,
        createdAt: source.CreatedAt,
        houseId: source.HouseId,
        id: source.Id,
        installDate: source.InstallDate,
        model: source.Model,
        name: source.Name,
        type: source.Type);

    public static C.DeviceSummary ToContract(this DeviceSummaryDto source) => new(
        archivedAt: source.ArchivedAt,
        brand: source.Brand,
        createdAt: source.CreatedAt,
        houseId: source.HouseId,
        id: source.Id,
        installDate: source.InstallDate,
        maintenancesCount: source.MaintenancesCount,
        model: source.Model,
        name: source.Name,
        nextDueDate: source.NextDueDate,
        nextMaintenanceName: source.NextMaintenanceName,
        noPeriodCount: source.NoPeriodCount,
        overdueCount: source.OverdueCount,
        pendingCount: source.PendingCount,
        status: Parse<C.MaintenanceStatus>(source.Status),
        toFillCount: source.ToFillCount,
        type: source.Type,
        upToDateCount: source.UpToDateCount);

    /// <remarks>
    /// The service names its count of recorded interventions <c>MaintenanceCount</c> and the API has always sent it as
    /// <c>maintenanceCount</c> (read by the front end); the contract calls it <c>interventionCount</c>. Both are sent until the front
    /// end reads the contract name (#554): the contract field is filled, the historical one rides in the extension data.
    /// </remarks>
    public static C.DeviceDetail ToContract(this DeviceDetailDto source)
    {
        var detail = new C.DeviceDetail(
            archivedAt: source.ArchivedAt,
            brand: source.Brand,
            capabilities: source.Capabilities.ToContract(),
            createdAt: source.CreatedAt,
            houseId: source.HouseId,
            houseName: source.HouseName,
            id: source.Id,
            installDate: source.InstallDate,
            interventionCount: source.MaintenanceCount,
            maintenances: Map(source.Maintenances, ToContract),
            maintenancesCount: source.MaintenancesCount,
            model: source.Model,
            name: source.Name,
            nextDueDate: null,
            nextMaintenanceName: null,
            noPeriodCount: source.NoPeriodCount,
            overdueCount: source.OverdueCount,
            pendingCount: source.PendingCount,
            status: Parse<C.MaintenanceStatus>(source.Status),
            toFillCount: source.ToFillCount,
            totalSpent: source.TotalSpent,
            type: source.Type,
            upToDateCount: source.UpToDateCount,
            userRole: Parse<C.HouseRole>(source.UserRole));
        detail.AdditionalProperties["maintenanceCount"] = source.MaintenanceCount;
        return detail;
    }

    // ---------------------------------------------------------------------------------------- maintenances

    public static C.Maintenance ToContract(this MaintenanceDto source) => new(
        anchorDay: source.AnchorDay,
        anchorMonth: source.AnchorMonth,
        anchorYear: source.AnchorYear,
        createdAt: source.CreatedAt,
        deviceId: source.DeviceId,
        id: source.Id,
        intervalMonths: source.IntervalMonths,
        name: source.Name,
        notes: source.Notes,
        scheduleMode: ParseRequired<C.MaintenanceScheduleMode>(source.ScheduleMode.ToString()));

    public static C.MaintenanceWithStatus ToContract(this MaintenanceWithStatusDto source) => new(
        anchorDay: source.AnchorDay,
        anchorMonth: source.AnchorMonth,
        anchorYear: source.AnchorYear,
        createdAt: source.CreatedAt,
        daysUntilDue: source.DaysUntilDue,
        deviceId: source.DeviceId,
        id: source.Id,
        intervalMonths: source.IntervalMonths,
        lastInterventionDate: source.LastInterventionDate,
        name: source.Name,
        nextDueDate: source.NextDueDate,
        notes: source.Notes,
        scheduleMode: ParseRequired<C.MaintenanceScheduleMode>(source.ScheduleMode.ToString()),
        status: Parse<C.MaintenanceWithStatusStatus>(source.Status));

    public static C.MaintenancePreviewResponse ToContract(this MaintenancePreviewResponseDto source) => new(
        items: Map(source.Items, ToContract));

    public static C.MaintenancePreviewResult ToContract(this MaintenancePreviewResultDto source) => new(
        daysUntilDue: source.DaysUntilDue,
        nextDueDate: source.NextDueDate,
        status: ParseRequired<C.MaintenancePreviewResultStatus>(source.Status));

    public static C.Dashboard ToContract(this DashboardDto source) => new(
        nextTask: source.NextTask?.ToContract(),
        noPeriodCount: source.NoPeriodCount,
        overdueCount: source.OverdueCount,
        pendingCount: source.PendingCount,
        status: Parse<C.MaintenanceStatus>(source.Status),
        tasks: Map(source.Tasks, ToContract),
        toFill: Map(source.ToFill, ToContract),
        toFillCount: source.ToFillCount,
        toHandleCount: source.ToHandleCount,
        totalCount: source.TotalCount,
        upToDateCount: source.UpToDateCount);

    public static C.DueDate ToContract(this DueDateDto source) => new(
        anchorDay: source.AnchorDay,
        anchorMonth: source.AnchorMonth,
        anchorYear: source.AnchorYear,
        canLogInterventions: source.CanLogInterventions,
        capabilities: source.Capabilities?.ToContract(),
        daysUntilDue: source.DaysUntilDue,
        deviceId: source.DeviceId,
        deviceName: source.DeviceName,
        deviceType: source.DeviceType,
        houseId: source.HouseId,
        houseName: source.HouseName,
        intervalMonths: source.IntervalMonths,
        lastInterventionDate: source.LastInterventionDate,
        maintenanceId: source.MaintenanceId,
        maintenanceName: source.MaintenanceName,
        nextDueDate: source.NextDueDate,
        notes: source.Notes,
        scheduleMode: Parse<C.DueDateScheduleMode>(source.ScheduleMode),
        status: Parse<C.DueDateStatus>(source.Status));

    // ---------------------------------------------------------------------------------------- interventions

    public static C.Intervention ToContract(this InterventionDto source) => new(
        cost: source.Cost,
        createdAt: source.CreatedAt,
        date: source.Date,
        id: source.Id,
        maintenanceId: source.MaintenanceId,
        maintenanceName: source.MaintenanceName,
        notes: source.Notes,
        provider: source.Provider);

    public static C.InterventionCreated ToContract(this InterventionCreatedDto source) => new(
        cost: source.Cost,
        createdAt: source.CreatedAt,
        date: source.Date,
        id: source.Id,
        maintenanceId: source.MaintenanceId,
        maintenanceName: source.MaintenanceName,
        maintenanceNextDueDate: source.MaintenanceNextDueDate,
        notes: source.Notes,
        provider: source.Provider);

    public static C.InterventionsResponse ToContract(this InterventionsResponseDto source) => new(
        count: source.Count,
        interventions: Map(source.Interventions, ToContract),
        totalSpent: source.TotalSpent);

    // ---------------------------------------------------------------------------------------- members and invitations

    public static C.HouseMember ToContract(this HouseMemberDto source) => new(
        canLogInterventions: source.CanLogInterventions,
        canViewCosts: source.CanViewCosts,
        createdAt: source.CreatedAt,
        email: source.Email,
        firstName: source.FirstName,
        id: source.Id,
        lastName: source.LastName,
        role: Parse<C.HouseRole>(source.Role),
        userId: source.UserId);

    public static C.Invitation ToContract(this InvitationDto source) => new(
        createdAt: source.CreatedAt,
        createdByName: source.CreatedByName,
        email: source.Email,
        expiresAt: source.ExpiresAt,
        houseId: source.HouseId,
        houseName: source.HouseName,
        id: source.Id,
        isExpired: source.IsExpired,
        role: Parse<C.HouseRole>(source.Role),
        status: Parse<C.InvitationStatus>(source.Status),
        token: source.Token);

    public static C.InvitationInfo ToContract(this InvitationInfoDto source) => new(
        email: source.Email,
        expiresAt: source.ExpiresAt,
        houseColorKey: Parse<C.HouseColorKey>(source.HouseColorKey),
        houseDeviceTypes: source.HouseDeviceTypes?.ToList(),
        houseId: source.HouseId,
        houseName: source.HouseName,
        id: source.Id,
        invitedByName: source.InvitedByName,
        isAlreadyMember: source.IsAlreadyMember,
        isExpired: source.IsExpired,
        role: Parse<C.HouseRole>(source.Role),
        status: Parse<C.InvitationInfoStatus>(source.Status));

    public static C.AcceptInvitationResponse ToContract(this AcceptInvitationResponseDto source) => new(
        houseId: source.HouseId,
        houseName: source.HouseName,
        role: Parse<C.HouseRole>(source.Role));

    public static C.AllCollaboratorsResponse ToContract(this AllCollaboratorsResponseDto source) => new(
        houses: Map(source.Houses, ToContract));

    public static C.HouseCollaborators ToContract(this HouseCollaboratorsDto source) => new(
        houseId: source.HouseId,
        houseName: source.HouseName,
        members: Map(source.Members, ToContract),
        pendingInvitations: Map(source.PendingInvitations, ToContract));

    // ---------------------------------------------------------------------------------------- request bodies

    public static CreateMaintenanceRequestDto ToApplication(this C.CreateMaintenanceRequest body) => new(
        body.Name,
        body.IntervalMonths,
        body.LastInterventionDate,
        body.ScheduleMode is { } mode ? System.Enum.Parse<ScheduleMode>(mode.ToString()) : null,
        body.AnchorDay,
        body.AnchorMonth,
        body.AnchorYear,
        body.Notes);

    /// <summary>An absent <c>intervalMonths</c> leaves the period unchanged, an explicit <c>null</c> clears it (« Sans période »).</summary>
    public static UpdateMaintenanceRequestDto ToApplication(this C.UpdateMaintenanceRequest body) => new(
        body.Name,
        body.IntervalMonthsSpecified ? Optional<int?>.Of(body.IntervalMonths) : default,
        body.ScheduleMode is { } mode ? System.Enum.Parse<ScheduleMode>(mode.ToString()) : null,
        body.AnchorDay,
        body.AnchorMonth,
        body.AnchorYear,
        body.Notes);

    public static UpdateInterventionRequestDto ToApplication(this C.UpdateInterventionRequest body) =>
        new(body.Date, body.Cost, body.Provider, body.Notes);
}

using HouseFlow.Application.DTOs;

namespace HouseFlow.Application.Interfaces;

public interface IMaintenanceService
{
    Task<IEnumerable<MaintenanceWithStatusDto>> GetDeviceMaintenancesAsync(Guid deviceId, Guid userId);
    Task<MaintenanceDto> CreateMaintenanceAsync(Guid deviceId, CreateMaintenanceRequestDto request, Guid userId);

    /// <summary>
    /// Due date and status that maintenances created with these values would have today, without storing anything
    /// (M4 and P06 previews). Same rules and validation as the creation; 400 (<see cref="InvalidOperationException"/>) when
    /// it would be refused.
    /// </summary>
    MaintenancePreviewResponseDto PreviewMaintenances(MaintenancePreviewRequestDto request);

    Task<MaintenanceDto?> UpdateMaintenanceAsync(Guid maintenanceId, UpdateMaintenanceRequestDto request, Guid userId);
    Task<bool> DeleteMaintenanceAsync(Guid maintenanceId, Guid userId);
    Task<InterventionCreatedDto> CreateInterventionAsync(Guid maintenanceId, CreateInterventionRequestDto request, Guid userId);
    Task<InterventionsResponseDto> GetDeviceInterventionsAsync(Guid deviceId, Guid userId);
    Task<InterventionDto?> UpdateInterventionAsync(Guid interventionId, UpdateInterventionRequestDto request, Guid userId);
    Task<bool> DeleteInterventionAsync(Guid interventionId, Guid userId);
    Task<DueDatesResponseDto> GetDueDatesAsync(Guid userId, int? limit = null);

    /// <summary>Home page (P07): every task to handle across visible houses, R3 counters, next up-to-date task.</summary>
    Task<DashboardDto> GetDashboardAsync(Guid userId);
}

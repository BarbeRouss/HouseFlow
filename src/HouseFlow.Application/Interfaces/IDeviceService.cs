using HouseFlow.Application.DTOs;

namespace HouseFlow.Application.Interfaces;

public interface IDeviceService
{
    Task<DeviceDetailDto?> GetDeviceDetailAsync(Guid deviceId, Guid userId);
    Task<DeviceDto> CreateDeviceAsync(Guid houseId, CreateDeviceRequestDto request, Guid userId);
    Task<DeviceDto?> UpdateDeviceAsync(Guid deviceId, UpdateDeviceRequestDto request, Guid userId);
    Task<bool> DeleteDeviceAsync(Guid deviceId, Guid userId);

    /// <summary>Archives a device (idempotent: an archived one keeps its date). Null when it does not exist.</summary>
    Task<DeviceDto?> ArchiveDeviceAsync(Guid deviceId, Guid userId);

    /// <summary>Unarchives a device (idempotent). Null when it does not exist.</summary>
    Task<DeviceDto?> UnarchiveDeviceAsync(Guid deviceId, Guid userId);
}

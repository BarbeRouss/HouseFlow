using HouseFlow.Application.DTOs;

namespace HouseFlow.Application.Interfaces;

public interface IHouseService
{
    Task<HousesListResponseDto> GetUserHousesAsync(Guid userId);
    /// <summary>
    /// House with its active devices; the archived ones (<see cref="HouseDetailDto.ArchivedDevices"/>) only when
    /// <paramref name="includeArchived"/> is true. Archived devices count in no status, counter or chip.
    /// </summary>
    Task<HouseDetailDto?> GetHouseDetailAsync(Guid houseId, Guid userId, bool includeArchived = false);
    Task<HouseDto> CreateHouseAsync(CreateHouseRequestDto request, Guid userId);
    Task<HouseDto?> UpdateHouseAsync(Guid houseId, UpdateHouseRequestDto request, Guid userId);
    Task<bool> DeleteHouseAsync(Guid houseId, Guid userId);
}

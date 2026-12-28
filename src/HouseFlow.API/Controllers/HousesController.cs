using System.Security.Claims;
using HouseFlow.API.Generated;
using HouseFlow.API.Mapping;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using C = HouseFlow.Contracts;

namespace HouseFlow.API.Controllers;

// Verbs and routes come from the generated base (specs/openapi.yaml): never repeated here.
// The `today` parameter of the contract is read once per request by IBusinessDate (RequestBusinessDate): the
// overrides accept it (the base declares it, so an unreadable value is a 400 at binding) and leave it to that service.
[ApiController]
[Authorize]
public class HousesController : HousesControllerBase
{
    private readonly IHouseService _houseService;

    public HousesController(IHouseService houseService)
    {
        _houseService = houseService;
    }

    private Guid GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.Parse(userIdClaim ?? throw new UnauthorizedAccessException());
    }

    /// <summary>
    /// Liste des maisons de l'utilisateur avec scores
    /// </summary>
    [ProducesResponseType(typeof(C.HousesListResponse), StatusCodes.Status200OK)]
    public override async Task<ActionResult<C.HousesListResponse>> GetHouses(
        [FromQuery] DateOnly? today = null, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var result = await _houseService.GetUserHousesAsync(userId);
        return Ok(result.ToContract());
    }

    /// <summary>
    /// Créer une nouvelle maison
    /// </summary>
    [ProducesResponseType(typeof(C.House), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public override async Task<ActionResult<C.House>> CreateHouse(
        [FromBody] CreateHouseRequestDto body, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var house = await _houseService.CreateHouseAsync(body, userId);
        return CreatedAtAction(nameof(GetHouse), new { houseId = house.Id }, house.ToContract());
    }

    /// <summary>
    /// Détail d'une maison avec ses appareils
    /// </summary>
    [ProducesResponseType(typeof(C.HouseDetail), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<ActionResult<C.HouseDetail>> GetHouse(
        Guid houseId, [FromQuery] DateOnly? today = null, [FromQuery] bool? includeArchived = false,
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var house = await _houseService.GetHouseDetailAsync(houseId, userId, includeArchived ?? false);

        if (house == null)
        {
            return NotFound();
        }

        return Ok(house.ToContract());
    }

    /// <summary>
    /// Modifier une maison
    /// </summary>
    [ProducesResponseType(typeof(C.House), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<ActionResult<C.House>> UpdateHouse(
        [FromBody] UpdateHouseRequestDto body, Guid houseId, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var house = await _houseService.UpdateHouseAsync(houseId, body, userId);

        if (house == null)
        {
            return NotFound();
        }

        return Ok(house.ToContract());
    }

    /// <summary>
    /// Supprimer une maison
    /// </summary>
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<IActionResult> DeleteHouse(Guid houseId, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var deleted = await _houseService.DeleteHouseAsync(houseId, userId);

        if (!deleted)
        {
            return NotFound();
        }

        return NoContent();
    }
}

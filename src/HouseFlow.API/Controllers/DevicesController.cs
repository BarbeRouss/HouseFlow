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
// `today`: see HousesController.
[ApiController]
[Authorize]
public class DevicesController : DevicesControllerBase
{
    private readonly IDeviceService _deviceService;

    public DevicesController(IDeviceService deviceService)
    {
        _deviceService = deviceService;
    }

    private Guid GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.Parse(userIdClaim ?? throw new UnauthorizedAccessException());
    }

    /// <summary>
    /// Créer un appareil
    /// </summary>
    [ProducesResponseType(typeof(C.Device), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public override async Task<ActionResult<C.Device>> CreateDevice(
        [FromBody] CreateDeviceRequestDto body, Guid houseId, [FromQuery] DateOnly? today = null,
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var device = await _deviceService.CreateDeviceAsync(houseId, body, userId);
        return CreatedAtAction(nameof(GetDevice), new { deviceId = device.Id }, device.ToContract());
    }

    /// <summary>
    /// Détail d'un appareil avec ses types d'entretien
    /// </summary>
    [ProducesResponseType(typeof(C.DeviceDetail), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<ActionResult<C.DeviceDetail>> GetDevice(
        Guid deviceId, [FromQuery] DateOnly? today = null, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var device = await _deviceService.GetDeviceDetailAsync(deviceId, userId);

        if (device == null)
        {
            return NotFound();
        }

        return Ok(device.ToContract());
    }

    /// <summary>
    /// Modifier un appareil
    /// </summary>
    [ProducesResponseType(typeof(C.Device), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<ActionResult<C.Device>> UpdateDevice(
        [FromBody] UpdateDeviceRequestDto body, Guid deviceId, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var device = await _deviceService.UpdateDeviceAsync(deviceId, body, userId);

        if (device == null)
        {
            return NotFound();
        }

        return Ok(device.ToContract());
    }

    /// <summary>
    /// Archiver un appareil
    /// </summary>
    [ProducesResponseType(typeof(C.Device), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<ActionResult<C.Device>> ArchiveDevice(Guid deviceId, CancellationToken cancellationToken = default)
    {
        var device = await _deviceService.ArchiveDeviceAsync(deviceId, GetUserId());
        return device == null ? NotFound() : Ok(device.ToContract());
    }

    /// <summary>
    /// Réactiver un appareil archivé
    /// </summary>
    [ProducesResponseType(typeof(C.Device), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<ActionResult<C.Device>> UnarchiveDevice(Guid deviceId, CancellationToken cancellationToken = default)
    {
        var device = await _deviceService.UnarchiveDeviceAsync(deviceId, GetUserId());
        return device == null ? NotFound() : Ok(device.ToContract());
    }

    /// <summary>
    /// Supprimer un appareil
    /// </summary>
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<IActionResult> DeleteDevice(Guid deviceId, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var deleted = await _deviceService.DeleteDeviceAsync(deviceId, userId);

        if (!deleted)
        {
            return NotFound();
        }

        return NoContent();
    }
}

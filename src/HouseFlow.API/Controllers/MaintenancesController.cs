using System.Security.Claims;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HouseFlow.API.Controllers;

[ApiController]
[Authorize]
public class MaintenancesController : ControllerBase
{
    private readonly IMaintenanceService _maintenanceService;

    public MaintenancesController(IMaintenanceService maintenanceService)
    {
        _maintenanceService = maintenanceService;
    }

    private Guid GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.Parse(userIdClaim ?? throw new UnauthorizedAccessException());
    }

    /// <summary>
    /// Créer un type d'entretien
    /// </summary>
    [HttpPost("api/v1/devices/{deviceId}/maintenances")]
    [ProducesResponseType(typeof(MaintenanceDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateMaintenance(Guid deviceId, [FromBody] CreateMaintenanceRequestDto request)
    {
        var userId = GetUserId();
        var type = await _maintenanceService.CreateMaintenanceAsync(deviceId, request, userId);
        return CreatedAtAction(nameof(DevicesController.GetDevice), "Devices", new { deviceId }, type);
    }

    /// <summary>
    /// Aperçu de l'échéance d'entretiens, sans écriture (M4, P06)
    /// </summary>
    [HttpPost("api/v1/maintenances/preview")]
    [ProducesResponseType(typeof(MaintenancePreviewResponseDto), StatusCodes.Status200OK)]
    public IActionResult PreviewMaintenances([FromBody] MaintenancePreviewRequestDto request) =>
        Ok(_maintenanceService.PreviewMaintenances(request));

    /// <summary>
    /// Modifier un type d'entretien
    /// </summary>
    [HttpPut("api/v1/maintenances/{maintenanceId}")]
    [ProducesResponseType(typeof(MaintenanceDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateMaintenance(Guid maintenanceId, [FromBody] UpdateMaintenanceRequestDto request)
    {
        var userId = GetUserId();
        var type = await _maintenanceService.UpdateMaintenanceAsync(maintenanceId, request, userId);

        if (type == null)
        {
            return NotFound();
        }

        return Ok(type);
    }

    /// <summary>
    /// Supprimer un type d'entretien
    /// </summary>
    [HttpDelete("api/v1/maintenances/{maintenanceId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteMaintenance(Guid maintenanceId)
    {
        var userId = GetUserId();
        var deleted = await _maintenanceService.DeleteMaintenanceAsync(maintenanceId, userId);

        if (!deleted)
        {
            return NotFound();
        }

        return NoContent();
    }

    /// <summary>Home page (P07): every task to handle + counters, across all houses the user can see.</summary>
    [HttpGet("api/v1/dashboard")]
    [ProducesResponseType(typeof(DashboardDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboard()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var userId = Guid.Parse(userIdClaim ?? throw new UnauthorizedAccessException());
        return Ok(await _maintenanceService.GetDashboardAsync(userId));
    }
}

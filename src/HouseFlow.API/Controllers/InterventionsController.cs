using System.Security.Claims;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HouseFlow.API.Controllers;

[ApiController]
[Authorize]
public class InterventionsController : ControllerBase
{
    private readonly IMaintenanceService _maintenanceService;

    public InterventionsController(IMaintenanceService maintenanceService)
    {
        _maintenanceService = maintenanceService;
    }

    private Guid GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.Parse(userIdClaim ?? throw new UnauthorizedAccessException());
    }

    [HttpPost("api/v1/maintenances/{maintenanceId}/interventions")]
    [ProducesResponseType(typeof(InterventionCreatedDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateIntervention(Guid maintenanceId, [FromBody] CreateInterventionRequestDto request)
    {
        var userId = GetUserId();
        var instance = await _maintenanceService.CreateInterventionAsync(maintenanceId, request, userId);
        return CreatedAtAction(nameof(CreateIntervention), new { maintenanceId }, instance);
    }

    /// <summary>
    /// Modifier une instance d'entretien
    /// </summary>
    [HttpPut("api/v1/interventions/{interventionId}")]
    [ProducesResponseType(typeof(InterventionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateIntervention(Guid interventionId, [FromBody] UpdateInterventionRequestDto request)
    {
        var userId = GetUserId();
        var instance = await _maintenanceService.UpdateInterventionAsync(interventionId, request, userId);

        if (instance == null)
        {
            return NotFound();
        }

        return Ok(instance);
    }

    /// <summary>
    /// Supprimer une instance d'entretien
    /// </summary>
    [HttpDelete("api/v1/interventions/{interventionId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteIntervention(Guid interventionId)
    {
        var userId = GetUserId();
        var deleted = await _maintenanceService.DeleteInterventionAsync(interventionId, userId);

        if (!deleted)
        {
            return NotFound();
        }

        return NoContent();
    }

    /// <summary>
    /// Historique des entretiens d'un appareil
    /// </summary>
    [HttpGet("api/v1/devices/{deviceId}/interventions")]
    [ProducesResponseType(typeof(InterventionsResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDeviceInterventions(Guid deviceId)
    {
        var userId = GetUserId();
        var history = await _maintenanceService.GetDeviceInterventionsAsync(deviceId, userId);
        return Ok(history);
    }
}

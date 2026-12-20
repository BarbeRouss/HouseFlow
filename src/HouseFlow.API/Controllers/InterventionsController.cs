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
public class InterventionsController : InterventionsControllerBase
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

    [ProducesResponseType(typeof(C.InterventionCreated), StatusCodes.Status201Created)]
    public override async Task<ActionResult<C.InterventionCreated>> CreateIntervention(
        [FromBody] CreateInterventionRequestDto body, Guid maintenanceId, [FromQuery] DateOnly? today = null,
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var instance = await _maintenanceService.CreateInterventionAsync(maintenanceId, body, userId);
        return CreatedAtAction(nameof(CreateIntervention), new { maintenanceId }, instance.ToContract());
    }

    /// <summary>
    /// Modifier une instance d'entretien
    /// </summary>
    [ProducesResponseType(typeof(C.Intervention), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<ActionResult<C.Intervention>> UpdateIntervention(
        [FromBody] C.UpdateInterventionRequest body, Guid interventionId, [FromQuery] DateOnly? today = null,
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var instance = await _maintenanceService.UpdateInterventionAsync(interventionId, body.ToApplication(), userId);

        if (instance == null)
        {
            return NotFound();
        }

        return Ok(instance.ToContract());
    }

    /// <summary>
    /// Supprimer une instance d'entretien
    /// </summary>
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<IActionResult> DeleteIntervention(
        Guid interventionId, CancellationToken cancellationToken = default)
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
    [ProducesResponseType(typeof(C.InterventionsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<ActionResult<C.InterventionsResponse>> GetDeviceInterventions(
        Guid deviceId, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var history = await _maintenanceService.GetDeviceInterventionsAsync(deviceId, userId);
        return Ok(history.ToContract());
    }
}

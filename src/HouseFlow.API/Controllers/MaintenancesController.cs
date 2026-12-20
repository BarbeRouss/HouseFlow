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
public class MaintenancesController : MaintenancesControllerBase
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
    [ProducesResponseType(typeof(C.Maintenance), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public override async Task<ActionResult<C.Maintenance>> CreateMaintenance(
        [FromBody] C.CreateMaintenanceRequest body, Guid deviceId, [FromQuery] DateOnly? today = null,
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var type = await _maintenanceService.CreateMaintenanceAsync(deviceId, body.ToApplication(), userId);
        return CreatedAtAction(nameof(DevicesController.GetDevice), "Devices", new { deviceId }, type.ToContract());
    }

    /// <summary>
    /// Aperçu de l'échéance d'entretiens, sans écriture (M4, P06)
    /// </summary>
    [ProducesResponseType(typeof(C.MaintenancePreviewResponse), StatusCodes.Status200OK)]
    public override Task<ActionResult<C.MaintenancePreviewResponse>> PreviewMaintenances(
        [FromBody] MaintenancePreviewRequestDto body, [FromQuery] DateOnly? today = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<ActionResult<C.MaintenancePreviewResponse>>(
            Ok(_maintenanceService.PreviewMaintenances(body).ToContract()));

    /// <summary>
    /// Modifier un type d'entretien
    /// </summary>
    [ProducesResponseType(typeof(C.Maintenance), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<ActionResult<C.Maintenance>> UpdateMaintenance(
        [FromBody] C.UpdateMaintenanceRequest body, Guid maintenanceId, [FromQuery] DateOnly? today = null,
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var type = await _maintenanceService.UpdateMaintenanceAsync(maintenanceId, body.ToApplication(), userId);

        if (type == null)
        {
            return NotFound();
        }

        return Ok(type.ToContract());
    }

    /// <summary>
    /// Supprimer un type d'entretien
    /// </summary>
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<IActionResult> DeleteMaintenance(
        Guid maintenanceId, CancellationToken cancellationToken = default)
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
    [ProducesResponseType(typeof(C.Dashboard), StatusCodes.Status200OK)]
    public override async Task<ActionResult<C.Dashboard>> GetDashboard(
        [FromQuery] DateOnly? today = null, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        return Ok((await _maintenanceService.GetDashboardAsync(userId)).ToContract());
    }
}

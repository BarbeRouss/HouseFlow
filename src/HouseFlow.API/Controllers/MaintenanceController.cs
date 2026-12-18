using System.Security.Claims;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HouseFlow.API.Controllers;

[ApiController]
[Route("api/v1/maintenances")]
[Authorize]
public class MaintenanceController : ControllerBase
{
    private readonly IMaintenanceService _maintenanceService;

    public MaintenanceController(IMaintenanceService maintenanceService)
    {
        _maintenanceService = maintenanceService;
    }

    private Guid GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.Parse(userIdClaim ?? throw new UnauthorizedAccessException());
    }

    /// <summary>
    /// Aperçu de l'échéance d'entretiens, sans écriture (M4, P06)
    /// </summary>
    [HttpPost("preview")]
    [ProducesResponseType(typeof(MaintenancePreviewResponseDto), StatusCodes.Status200OK)]
    public IActionResult PreviewMaintenances([FromBody] MaintenancePreviewRequestDto request) =>
        Ok(_maintenanceService.PreviewMaintenances(request));

    /// <summary>
    /// Modifier un type d'entretien
    /// </summary>
    [HttpPut("{maintenanceId}")]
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
    [HttpDelete("{maintenanceId}")]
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

    [HttpPost("{maintenanceId}/interventions")]
    [ProducesResponseType(typeof(InterventionCreatedDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateIntervention(Guid maintenanceId, [FromBody] CreateInterventionRequestDto request)
    {
        var userId = GetUserId();
        var instance = await _maintenanceService.CreateInterventionAsync(maintenanceId, request, userId);
        return CreatedAtAction(nameof(CreateIntervention), new { maintenanceId }, instance);
    }
}

[ApiController]
[Route("api/v1/due-dates")]
[Authorize]
public class DueDatesController : ControllerBase
{
    private readonly IMaintenanceService _maintenanceService;

    public DueDatesController(IMaintenanceService maintenanceService)
    {
        _maintenanceService = maintenanceService;
    }

    private Guid GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.Parse(userIdClaim ?? throw new UnauthorizedAccessException());
    }

    /// <summary>
    /// Liste des tâches d'entretien à venir (pending et overdue)
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(DueDatesResponseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDueDates([FromQuery] int? limit = null)
    {
        var userId = GetUserId();
        var result = await _maintenanceService.GetDueDatesAsync(userId, limit);
        return Ok(result);
    }
}

/// <summary>Home page (P07): every task to handle + counters, across all houses the user can see.</summary>
[ApiController]
[Route("api/v1/dashboard")]
[Authorize]
public class DashboardController : ControllerBase
{
    private readonly IMaintenanceService _maintenanceService;

    public DashboardController(IMaintenanceService maintenanceService)
    {
        _maintenanceService = maintenanceService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(DashboardDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDashboard()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var userId = Guid.Parse(userIdClaim ?? throw new UnauthorizedAccessException());
        return Ok(await _maintenanceService.GetDashboardAsync(userId));
    }
}

[ApiController]
[Route("api/v1/interventions")]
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

    /// <summary>
    /// Modifier une instance d'entretien
    /// </summary>
    [HttpPut("{interventionId}")]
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
    [HttpDelete("{interventionId}")]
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
}

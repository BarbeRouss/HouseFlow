using System.Security.Claims;
using HouseFlow.API.Generated;
using HouseFlow.API.Mapping;
using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using C = HouseFlow.Contracts;

namespace HouseFlow.API.Controllers;

/// <summary>
/// Platform administration. Restricted to users carrying the Admin role claim, which is
/// only issued in JWTs of users flagged <c>IsAdmin</c> (never via API keys).
/// Verbs and routes come from the generated base (specs/openapi.yaml): never repeated here.
/// </summary>
[ApiController]
[Authorize(Roles = AdminBootstrap.AdminRole)]
public class AdminController : AdminControllerBase
{
    private readonly IAdminService _adminService;

    public AdminController(IAdminService adminService)
    {
        _adminService = adminService;
    }

    [ProducesResponseType(typeof(C.AdminStats), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public override async Task<ActionResult<C.AdminStats>> GetAdminStats(CancellationToken cancellationToken = default)
    {
        return Ok((await _adminService.GetStatsAsync()).ToContract());
    }

    [ProducesResponseType(typeof(C.AdminUsersPage), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public override async Task<ActionResult<C.AdminUsersPage>> ListAdminUsers(
        [FromQuery] string? search = null, [FromQuery] int? page = 1, [FromQuery] int? pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var users = await _adminService.GetUsersAsync(search, page ?? 1, pageSize ?? 20);
        return Ok(users.ToContract());
    }

    [ProducesResponseType(typeof(C.AdminUser), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<ActionResult<C.AdminUser>> SetUserAdmin(
        Guid id, [FromBody] SetUserAdminRequestDto body, CancellationToken cancellationToken = default)
    {
        var user = await _adminService.SetAdminAsync(GetUserId(), id, body.IsAdmin);
        return Ok(user.ToContract());
    }

    private Guid GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)
            ?? User.FindFirst("sub");
        return Guid.Parse(userIdClaim!.Value);
    }
}

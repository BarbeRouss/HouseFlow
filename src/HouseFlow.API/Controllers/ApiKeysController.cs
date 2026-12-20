using System.Security.Claims;
using HouseFlow.API.Generated;
using HouseFlow.API.Mapping;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Interfaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using C = HouseFlow.Contracts;

namespace HouseFlow.API.Controllers;

// Verbs and routes come from the generated base (specs/openapi.yaml): never repeated here.
[ApiController]
// Key management is an account operation: user session (JWT) only, never an API key (#406).
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public class ApiKeysController : ApiKeysControllerBase
{
    private readonly IApiKeyService _apiKeyService;

    public ApiKeysController(IApiKeyService apiKeyService)
    {
        _apiKeyService = apiKeyService;
    }

    [ProducesResponseType(typeof(C.CreateApiKeyResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public override async Task<ActionResult<C.CreateApiKeyResponse>> CreateApiKey(
        [FromBody] C.CreateApiKeyRequest body, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _apiKeyService.CreateAsync(userId, body.ToApplication(), ipAddress);
        return StatusCode(StatusCodes.Status201Created, result.ToContract());
    }

    [ProducesResponseType(typeof(List<C.ApiKeyDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public override async Task<ActionResult<IEnumerable<C.ApiKeyDto>>> ListApiKeys(CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        var keys = await _apiKeyService.ListAsync(userId);
        return Ok(keys.Select(key => key.ToContract()).ToList());
    }

    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public override async Task<IActionResult> RevokeApiKey(Guid id, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        await _apiKeyService.RevokeAsync(userId, id);
        return NoContent();
    }

    private Guid GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)
            ?? User.FindFirst("sub");
        return Guid.Parse(userIdClaim!.Value);
    }
}

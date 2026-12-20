using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using HouseFlow.API.Authentication;
using HouseFlow.API.Extensions;
using HouseFlow.API.Filters;
using HouseFlow.API.OAuth;
using HouseFlow.Application.Common;
using HouseFlow.Application.DTOs;
using HouseFlow.Application.Interfaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HouseFlow.API.Controllers;

/// <summary>
/// Compte de l'utilisateur connecté : exercice en self-service des droits RGPD (accès Art. 15, rectification Art. 16,
/// effacement Art. 17, portabilité Art. 20), acceptation des CGU et préférences d'affichage.
/// </summary>
/// <remarks>
/// Les opérations RGPD et l'acceptation des CGU ne voyagent que dans un JWT (jamais une clé d'API) : leur
/// <c>[Authorize]</c> est posé sur chaque action, la mise à jour des préférences accepte aussi une clé d'API.
/// Le nommage « consent » est historique (issues #135/#134). La base légale du compte est l'exécution du contrat
/// (Art. 6(1)(b)), pas le consentement de l'Art. 6(1)(a) : cet endpoint enregistre une acceptation contractuelle et
/// une preuve d'information (Art. 5(2), 13).
/// </remarks>
[ApiController]
public class UsersController : ControllerBase
{
    private const string JsonFormat = "json";
    private const string CsvFormat = "csv";

    /// <summary>Le DTO d'export porte déjà ses énumérations en chaînes ; seul le camelCase est requis.</summary>
    private static readonly JsonSerializerOptions ExportJsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly IUserAccountService _userAccountService;
    private readonly IConsentService _consentService;
    private readonly IUserSettingsService _userSettingsService;
    private readonly IBusinessDate _businessDate;
    private readonly SameSiteMode _cookieSameSite;

    public UsersController(
        IUserAccountService userAccountService,
        IConsentService consentService,
        IUserSettingsService userSettingsService,
        IBusinessDate businessDate,
        IConfiguration configuration)
    {
        _userAccountService = userAccountService;
        _consentService = consentService;
        _userSettingsService = userSettingsService;
        _businessDate = businessDate;
        _cookieSameSite = RefreshTokenCookie.ResolveSameSite(configuration);
    }

    // RGPD — l'export complet (adresses des maisons, IP de session, audit), le changement d'adresse e-mail (identifiant
    // de connexion) et l'acceptation des CGU (acte personnel) ne doivent pas être à portée d'une clé d'API confiée à
    // une intégration tierce. Comme le rôle d'administrateur, ces actions ne voyagent que dans un JWT.
    /// <summary>RGPD Art. 15 — profil de l'utilisateur connecté.</summary>
    [HttpGet("api/v1/users/me")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetMyProfile(CancellationToken cancellationToken)
    {
        var profile = await _userAccountService.GetProfileAsync(GetUserId(), cancellationToken);
        return Ok(profile);
    }

    /// <summary>RGPD Art. 16 — rectification du prénom, du nom et de l'email.</summary>
    [HttpPut("api/v1/users/me")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [ProducesResponseType(typeof(UserProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateMyProfile([FromBody] UpdateProfileRequestDto request, CancellationToken cancellationToken)
    {
        // 409 email_taken is mapped by DomainExceptionFilter (ConflictException).
        var profile = await _userAccountService.UpdateProfileAsync(GetUserId(), request, cancellationToken);
        return Ok(profile);
    }

    /// <summary>
    /// RGPD Art. 17 — suppression immédiate et définitive du compte, confirmée par
    /// ressaisie du mot de passe. Les cookies refreshToken et oauthSession sont effacés.
    /// </summary>
    [HttpDelete("api/v1/users/me")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> DeleteMyAccount([FromBody] DeleteAccountRequestDto request, CancellationToken cancellationToken)
    {
        await _userAccountService.DeleteAccountAsync(GetUserId(), request.Password, HttpContext.GetClientIp(), cancellationToken);

        RefreshTokenCookie.Clear(Response, _cookieSameSite);
        // The OAuth session too: it would otherwise still name the deleted account for 10 minutes.
        OAuthSessionCookie.Clear(Response, _cookieSameSite);
        return NoContent();
    }

    /// <summary>
    /// RGPD Art. 15 + 20 — copie complète des données personnelles, en JSON (défaut)
    /// ou en archive ZIP de CSV. Limité à un export par heure (429).
    /// </summary>
    [HttpGet("api/v1/users/me/export")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [ProducesResponseType(typeof(UserDataExportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ExportMyData([FromQuery] string? format, CancellationToken cancellationToken)
    {
        var requestedFormat = string.IsNullOrWhiteSpace(format) ? JsonFormat : format.Trim().ToLowerInvariant();

        // Validé avant l'export : une requête malformée ne doit pas consommer le quota horaire.
        if (requestedFormat is not (JsonFormat or CsvFormat))
        {
            return ApiProblem.Create(HttpContext, StatusCodes.Status400BadRequest,
                "Unsupported export format. Use 'json' or 'csv'.");
        }

        // Read before the export, like the format: a refused `today` must not consume the hourly quota. The file is
        // dated with the caller's day (its `today`, else the UTC day).
        var date = BusinessDates.ToText(_businessDate.Today);

        var export = await _userAccountService.ExportDataAsync(GetUserId(), HttpContext.GetClientIp(), cancellationToken);

        if (requestedFormat == CsvFormat)
        {
            var archive = CsvExportWriter.CreateZipArchive(export);
            return File(archive, "application/zip", $"houseflow-data-export-{date}.zip");
        }

        var json = JsonSerializer.SerializeToUtf8Bytes(export, ExportJsonOptions);
        return File(json, "application/json", $"houseflow-data-export-{date}.json");
    }

    /// <summary>Enregistre l'acceptation des CGU / la prise de connaissance de la politique de confidentialité (ré-acceptation).</summary>
    [HttpPost("api/v1/users/me/consent")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [ProducesResponseType(typeof(ConsentStatusDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RecordConsent([FromBody] ConsentRequestDto request)
    {
        try
        {
            var status = await _consentService.RecordConsentAsync(
                GetUserId(), request.Accepted, request.PolicyVersion, HttpContext.GetClientIp());
            return Ok(status);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>Préférences d'affichage (thème, langue) : accepte aussi une clé d'API.</summary>
    [HttpPut("api/v1/users/settings")]
    [Authorize]
    [ProducesResponseType(typeof(UserSettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateSettings([FromBody] UpdateUserSettingsDto request)
    {
        var userId = GetUserId();
        var settings = await _userSettingsService.UpdateSettingsAsync(userId, request);
        return Ok(settings);
    }

    private Guid GetUserId()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)
            ?? User.FindFirst("sub");
        return Guid.Parse(userIdClaim!.Value);
    }
}

using System.Text.Json.Serialization;

namespace HouseFlow.Web.Api;

// The front's error types: not part of the contract's schemas (the contract describes the ProblemDetails body, the front
// turns every failed call, generated client or not, into one ApiException — see ApiErrorMapper).

/// <summary>
/// Thrown when an API call returns a non-success status. Branch on <see cref="StatusCode"/> and
/// <see cref="Code"/> (see <see cref="ApiErrorCodes"/>) — <see cref="Exception.Message"/> is the
/// server's technical English text, never meant for display. <see cref="StatusCode"/> 0 = network failure.
/// </summary>
public sealed class ApiException : Exception
{
    public int StatusCode { get; }

    /// <summary>Machine error code from the ProblemDetails <c>code</c> extension, when the API sent one.</summary>
    public string? Code { get; }

    /// <summary>
    /// Server-suggested delay before retrying (<c>Retry-After</c> header, sent with 429 and some 503),
    /// when present.
    /// </summary>
    public TimeSpan? RetryAfter { get; }

    public ApiException(int statusCode, string message, string? code = null, TimeSpan? retryAfter = null) : base(message)
    {
        StatusCode = statusCode;
        Code = code;
        RetryAfter = retryAfter;
    }

    public bool IsNotFound => StatusCode == 404;
    public bool IsForbidden => StatusCode == 403;
    /// <summary>404 or 403 — the UI shows P13.</summary>
    public bool IsNotFoundOrForbidden => IsNotFound || IsForbidden;

    /// <summary>
    /// 429: a rate limit (<see cref="ApiErrorCodes.RateLimited"/>) or a quota such as the export's.
    /// Transient — never a reason to drop the session.
    /// </summary>
    public bool IsTooManyRequests => StatusCode == 429;
}

/// <summary>Machine codes of <see cref="ApiException.Code"/> (mirror of the backend's ErrorCodes).</summary>
public static class ApiErrorCodes
{
    /// <summary>Login 401: wrong email or password.</summary>
    public const string InvalidCredentials = "invalid_credentials";
    /// <summary>Login / refresh 401: account restricted (GDPR art. 18).</summary>
    public const string AccountRestricted = "account_restricted";
    /// <summary>Refresh 401: missing, expired or reused refresh token.</summary>
    public const string InvalidRefreshToken = "invalid_refresh_token";
    /// <summary>Register / profile 409: email already used.</summary>
    public const string EmailTaken = "email_taken";
    /// <summary>Export 429: one export per hour.</summary>
    public const string ExportRateLimited = "export_rate_limited";
    /// <summary>Invitation expired, declined, cancelled or already used (register 400, accept / decline 400).</summary>
    public const string InvitationInvalid = "invitation_invalid";
    /// <summary>Register 400: email differs from the invitation's.</summary>
    public const string InvitationEmailMismatch = "invitation_email_mismatch";
    /// <summary>Create invitation 409.</summary>
    public const string InvitationAlreadyPending = "invitation_already_pending";
    /// <summary>Create / resend invitation 400: the house already has 20 pending invitations.</summary>
    public const string InvitationLimitReached = "invitation_limit_reached";
    /// <summary>Create invitation 409 / accept 400: already a member of the house.</summary>
    public const string AlreadyMember = "already_member";
    /// <summary>Accept / decline 400: the caller created this invitation.</summary>
    public const string OwnInvitation = "own_invitation";
    /// <summary>Account deletion 400: the password confirmation is wrong.</summary>
    public const string WrongPassword = "wrong_password";
    public const string Forbidden = "forbidden";
    public const string NotFound = "not_found";
    /// <summary>Generic 400 (model validation, business rule on the input without a dedicated code).</summary>
    public const string ValidationFailed = "validation_failed";
    /// <summary>
    /// Generic 401: access token missing/expired, or the caller's account no longer exists.
    /// A refresh failure carries <see cref="InvalidRefreshToken"/> or <see cref="AccountRestricted"/> instead.
    /// </summary>
    public const string Unauthorized = "unauthorized";
    /// <summary>
    /// 429 from the request rate limiter (login/register 5/min, refresh/logout/revoke 60/min, 200/min
    /// overall, per client), with <see cref="ApiException.RetryAfter"/>. Transient: retry after the delay —
    /// on the boot or mid-session refresh it must NOT clear the session (only a 401 does).
    /// </summary>
    public const string RateLimited = "rate_limited";
    /// <summary>
    /// Login 429: too many consecutive failures on this e-mail (1 to 15 minutes lock-out), with
    /// <see cref="ApiException.RetryAfter"/>. Same answer whether or not the e-mail has an account.
    /// </summary>
    public const string LoginThrottled = "login_throttled";
}

/// <summary>Error body: RFC 9457 ProblemDetails (+ <c>code</c>); legacy <c>{ error }</c> bodies still parse.</summary>
public sealed class ApiErrorBody
{
    [JsonPropertyName("title")] public string? Title { get; set; }
    [JsonPropertyName("detail")] public string? Detail { get; set; }
    [JsonPropertyName("code")] public string? Code { get; set; }
    [JsonPropertyName("error")] public string? Error { get; set; }
    [JsonPropertyName("message")] public string? Message { get; set; }
    /// <summary>429 only: seconds before retrying (copy of the <c>Retry-After</c> header).</summary>
    [JsonPropertyName("retryAfter")] public double? RetryAfter { get; set; }
}

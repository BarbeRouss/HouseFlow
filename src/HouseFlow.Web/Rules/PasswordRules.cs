using System.Text;

namespace HouseFlow.Web.Rules;

/// <summary>
/// Limits of a <b>new</b> password (registration, issue #538), mirrored from the API contract
/// (<c>RegisterRequest.password</c>, <c>maxLength: 72</c>) and from <c>RequestLimits</c> on the backend.
/// BCrypt reads 72 bytes only: the API refuses more rather than truncating. The byte count is not expressible
/// in OpenAPI, so the form checks it before any call. Pure C# (no Blazor), compiled by link in the unit tests.
/// </summary>
public static class PasswordRules
{
    public const int MaxLength = 72;
    public const int MaxBytes = 72;

    /// <summary>True when the password fits in 72 characters <b>and</b> 72 bytes of UTF-8.</summary>
    public static bool FitsLimits(string? password) =>
        password is null || (password.Length <= MaxLength && Encoding.UTF8.GetByteCount(password) <= MaxBytes);
}

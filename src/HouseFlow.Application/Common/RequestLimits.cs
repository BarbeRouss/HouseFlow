using System.Text;

namespace HouseFlow.Application.Common;

/// <summary>
/// Size limits on what a client may send (issue #538). One place for the numbers: the contract
/// (<c>specs/openapi.yaml</c>, <c>maxLength</c>) stays the source of the character limits and a unit
/// test keeps the two in step; the body limit and the byte limit are not expressible in OpenAPI.
/// </summary>
public static class RequestLimits
{
    /// <summary>Global request body limit: every request is JSON, the largest text field is 2000 characters.</summary>
    public const long MaxBodyBytes = 1024 * 1024;

    /// <summary>Column <c>Users.Email</c>.</summary>
    public const int MaxEmailLength = 255;

    /// <summary>
    /// New password (registration): BCrypt only reads the first 72 bytes, so a longer one is refused rather
    /// than silently truncated. The limit is in UTF-8 bytes (an accented letter is 2, an emoji 4) and, in the
    /// contract, in characters (<c>maxLength: 72</c>).
    /// </summary>
    public const int MaxNewPasswordBytes = 72;

    /// <summary>Same limit, in characters (the contract's <c>maxLength</c>).</summary>
    public const int MaxNewPasswordLength = 72;

    /// <summary>
    /// Password to verify (login, account deletion confirmation): only bounds the cost of the request, kept far
    /// above any length ever accepted so that no existing account is locked out.
    /// </summary>
    public const int MaxVerifiedPasswordLength = 1024;

    /// <summary>True when the new password fits in <see cref="MaxNewPasswordBytes"/> UTF-8 bytes.</summary>
    public static bool FitsNewPasswordBytes(string? password) =>
        password is null || Encoding.UTF8.GetByteCount(password) <= MaxNewPasswordBytes;
}

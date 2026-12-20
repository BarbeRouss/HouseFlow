using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text;
using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Contracts;
using HouseFlow.Web.Rules;
using BCryptNet = BCrypt.Net.BCrypt;

namespace HouseFlow.UnitTests.Validation;

/// <summary>Size limits of the requests (issue #538): the byte rule, the constants and the contract in step, BCrypt's behaviour past 72 bytes.</summary>
public class RequestLimitsTests
{
    [Theory]
    [InlineData("", true)]
    [InlineData("Aa1!aaaa", true)]
    [InlineData("ASCII-only-72-bytes", true)]
    public void FitsNewPasswordBytes_Ascii_Accepted(string password, bool expected) =>
        RequestLimits.FitsNewPasswordBytes(password).Should().Be(expected);

    [Fact]
    public void FitsNewPasswordBytes_ExactLimit_IsAccepted_OneMore_IsRefused()
    {
        RequestLimits.FitsNewPasswordBytes(new string('a', 72)).Should().BeTrue();
        RequestLimits.FitsNewPasswordBytes(new string('a', 73)).Should().BeFalse();
    }

    [Fact]
    public void FitsNewPasswordBytes_AccentedLetters_CountTwoBytes()
    {
        // 36 × 2 bytes = 72: accepted; one more is 74.
        RequestLimits.FitsNewPasswordBytes(new string('é', 36)).Should().BeTrue();
        RequestLimits.FitsNewPasswordBytes(new string('é', 37)).Should().BeFalse();
        // 72 characters but 144 bytes: the case a character count alone would miss.
        RequestLimits.FitsNewPasswordBytes(new string('é', 72)).Should().BeFalse();
    }

    [Fact]
    public void FitsNewPasswordBytes_Emoji_CountFourBytes()
    {
        RequestLimits.FitsNewPasswordBytes(string.Concat(Enumerable.Repeat("😀", 18))).Should().BeTrue();  // 72 bytes
        RequestLimits.FitsNewPasswordBytes(string.Concat(Enumerable.Repeat("😀", 19))).Should().BeFalse(); // 76 bytes
    }

    [Fact]
    public void RegisterRequest_Validate_FlagsAPasswordOver72Bytes_OnThePasswordMember()
    {
        var request = new RegisterRequest(consentAccepted: true, email: "a@example.com", firstName: "A", lastName: "B", password: "Aa1!" + new string('é', 68));

        var errors = request.Validate(new ValidationContext(request)).ToList();

        errors.Should().ContainSingle().Which.MemberNames.Should().Contain(nameof(RegisterRequest.Password));
    }

    [Fact]
    public void RegisterRequest_Validate_AcceptsAPasswordOf72Bytes()
    {
        var request = new RegisterRequest(consentAccepted: true, email: "a@example.com", firstName: "A", lastName: "B", password: "Aa1!" + new string('a', 68));

        request.Validate(new ValidationContext(request)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("Aa1!aaaa", true)]
    [InlineData("é", true)]
    public void WebPasswordRules_AgreesWithTheBackend(string password, bool expected)
    {
        PasswordRules.FitsLimits(password).Should().Be(expected);
        PasswordRules.FitsLimits(password).Should().Be(RequestLimits.FitsNewPasswordBytes(password));
    }

    [Fact]
    public void WebPasswordRules_RefusesMoreThan72CharactersAndMoreThan72Bytes()
    {
        PasswordRules.FitsLimits(new string('a', 72)).Should().BeTrue();
        PasswordRules.FitsLimits(new string('a', 73)).Should().BeFalse();
        PasswordRules.FitsLimits(new string('é', 72)).Should().BeFalse();
        PasswordRules.FitsLimits("Aa1!" + new string('é', 34)).Should().BeTrue(); // 38 chars, 72 bytes
    }

    [Fact]
    public void Constants_MatchTheContract()
    {
        // The StringLength attributes are generated from specs/openapi.yaml: the constants must say the same.
        MaxLengthOf<RegisterRequest>(nameof(RegisterRequest.Email)).Should().Be(RequestLimits.MaxEmailLength);
        MaxLengthOf<LoginRequest>(nameof(LoginRequest.Email)).Should().Be(RequestLimits.MaxEmailLength);
        MaxLengthOf<RegisterRequest>(nameof(RegisterRequest.Password)).Should().Be(RequestLimits.MaxNewPasswordLength);
        MaxLengthOf<LoginRequest>(nameof(LoginRequest.Password)).Should().Be(RequestLimits.MaxVerifiedPasswordLength);
        MaxLengthOf<DeleteAccountRequest>(nameof(DeleteAccountRequest.Password)).Should().Be(RequestLimits.MaxVerifiedPasswordLength);
        PasswordRules.MaxLength.Should().Be(RequestLimits.MaxNewPasswordLength);
        PasswordRules.MaxBytes.Should().Be(RequestLimits.MaxNewPasswordBytes);
        RequestLimits.MaxBodyBytes.Should().Be(1024 * 1024);
    }

    private static int MaxLengthOf<T>(string property) =>
        typeof(T).GetProperty(property)!.GetCustomAttribute<StringLengthAttribute>()!.MaximumLength;

    [Fact]
    public void BCrypt_IgnoresBytesPast72_SoALongerPasswordIsNeverHashedIntact()
    {
        // Finding 1.12 of the audit: BCrypt.Net-Next 4.2.0 does not throw past 72 bytes, it only reads the first 72.
        // Two passwords sharing their first 72 bytes verify against the same hash. The registration refuses such
        // passwords (RequestLimits), so a new password can never be truncated silently.
        var first72 = new string('a', 72);
        var hash = BCryptNet.HashPassword(first72);

        BCryptNet.Verify(first72 + "-tail-that-is-ignored", hash).Should().BeTrue();
        Encoding.UTF8.GetByteCount(first72 + "x").Should().BeGreaterThan(RequestLimits.MaxNewPasswordBytes);
    }
}

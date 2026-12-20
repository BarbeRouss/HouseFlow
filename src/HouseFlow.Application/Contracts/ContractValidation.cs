using System.ComponentModel.DataAnnotations;

namespace HouseFlow.Contracts;

/// <summary>
/// Partial class extensions to add validation attributes that NSwag doesn't generate
/// from OpenAPI format hints (e.g., format: email).
/// </summary>
public partial class RegisterRequest : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrEmpty(Email) && !new EmailAddressAttribute().IsValid(Email))
        {
            yield return new ValidationResult("Invalid email format", new[] { nameof(Email) });
        }

        // The contract's maxLength counts characters; BCrypt reads 72 bytes (issue #538), and an accented
        // letter or an emoji takes more than one. Refused here, before the account lookup: never hashed, never truncated.
        if (!HouseFlow.Application.Common.RequestLimits.FitsNewPasswordBytes(Password))
        {
            yield return new ValidationResult(
                $"Password must not exceed {HouseFlow.Application.Common.RequestLimits.MaxNewPasswordBytes} bytes in UTF-8",
                new[] { nameof(Password) });
        }
    }
}

public partial class LoginRequest : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrEmpty(Email) && !new EmailAddressAttribute().IsValid(Email))
        {
            yield return new ValidationResult("Invalid email format", new[] { nameof(Email) });
        }
    }
}

// The global JsonStringEnumConverter also accepts integers: reject values outside the palette (e.g. 42).
public partial class CreateHouseRequest : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!HouseFlow.Application.Common.HouseColorKeys.IsDefined(ColorKey))
            yield return new ValidationResult("Invalid house colour", new[] { nameof(ColorKey) });
    }
}

public partial class UpdateHouseRequest : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!HouseFlow.Application.Common.HouseColorKeys.IsDefined(ColorKey))
            yield return new ValidationResult("Invalid house colour", new[] { nameof(ColorKey) });
    }
}

// The global JsonStringEnumConverter also accepts integers: reject a schedule mode outside the contract (e.g. 7).
public partial class CreateMaintenanceRequest : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (ScheduleMode is { } mode && !Enum.IsDefined(mode))
            yield return new ValidationResult("Invalid schedule mode", new[] { nameof(ScheduleMode) });
    }
}

public partial class CreateInvitationRequest : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrEmpty(Email) && !new EmailAddressAttribute().IsValid(Email))
            yield return new ValidationResult("Invalid email format", new[] { nameof(Email) });
    }
}

// Account perimeter (#551). The global JsonStringEnumConverter also accepts integers: values outside the contract are refused (400).
public partial class UserSettings : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Enum.IsDefined(Theme))
            yield return new ValidationResult("Theme must be 'light', 'dark', or 'system'", new[] { nameof(Theme) });
        if (!Enum.IsDefined(Language))
            yield return new ValidationResult("Language must be 'fr' or 'en'", new[] { nameof(Language) });
    }
}

public partial class CreateApiKeyRequest : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // The contract only caps the length (maxLength); an empty name has always been refused.
        if (string.IsNullOrEmpty(Name))
            yield return new ValidationResult("Name must be between 1 and 100 characters", new[] { nameof(Name) });
        if (Scope is { } scope && !Enum.IsDefined(scope))
            yield return new ValidationResult("Invalid scope. Must be 'ReadOnly' or 'ReadWrite'.", new[] { nameof(Scope) });
    }
}

public partial class GrantOAuthAuthorizationRequest : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Scopes is not null && Scopes.Any(scope => !Enum.IsDefined(scope)))
            yield return new ValidationResult("Unknown scope", new[] { nameof(Scopes) });
    }
}

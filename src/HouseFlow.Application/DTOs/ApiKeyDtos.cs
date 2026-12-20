using System.ComponentModel.DataAnnotations;

namespace HouseFlow.Application.DTOs;

public record CreateApiKeyRequestDto(
    [Required(ErrorMessage = "Name is required")]
    [StringLength(100, MinimumLength = 1, ErrorMessage = "Name must be between 1 and 100 characters")]
    string Name,

    string Scope = "ReadWrite",

    /// <summary>30, 90 or 365; <c>null</c> = never expires (#540).</summary>
    int? ExpiresInDays = null
);

public record CreateApiKeyResponseDto(
    Guid Id,
    string Name,
    string Key,
    string Prefix,
    string Scope,
    DateTime CreatedAt,
    DateTime? ExpiresAt
);

public record ApiKeyDto(
    Guid Id,
    string Name,
    string Prefix,
    string Scope,
    DateTime CreatedAt,
    DateTime? LastUsedAt,
    DateTime? ExpiresAt
);

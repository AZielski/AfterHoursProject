namespace Zaliczenie.Contracts;

public sealed record AdminUserDto(
    Guid Id,
    string ExternalId,
    string DisplayName,
    string? Email,
    string PeselMasked,
    bool IsActive,
    DateTime CreatedAtUtc,
    DateTime? LastLoginAtUtc,
    string[] Roles
);

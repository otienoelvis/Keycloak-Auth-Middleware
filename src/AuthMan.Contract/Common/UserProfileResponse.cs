namespace AuthMan.Contract.Common;

public record UserProfileResponse(
    Guid Id,
    string? Email,
    string? FirstName,
    string? LastName,
    Guid? TenantId,
    string? TenantName,
    string KeycloakSub
);

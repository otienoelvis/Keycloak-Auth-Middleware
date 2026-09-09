namespace AuthMan.Contract.Common;

public record RegisterUserRequest(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    string? TenantId = null
);

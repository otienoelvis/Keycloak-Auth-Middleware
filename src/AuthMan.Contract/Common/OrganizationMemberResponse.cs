namespace AuthMan.Contract.Common;

public record OrganizationMemberResponse(
    string UserId,
    string? Email,
    string? FirstName,
    string? LastName
);

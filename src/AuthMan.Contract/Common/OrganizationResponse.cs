namespace AuthMan.Contract.Common;

public record OrganizationResponse(
    string Id,
    string Name,
    string Slug,
    bool IsEnabled,
    int MemberCount,
    DateTime? DateCreated
);

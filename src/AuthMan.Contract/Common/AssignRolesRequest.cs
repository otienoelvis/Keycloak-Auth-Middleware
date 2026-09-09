namespace AuthMan.Contract.Common;

public record AssignRolesRequest(IReadOnlyList<string> RoleNames);

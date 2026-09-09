namespace AuthMan.Contract.Common;

/// <summary>Accepts a Keycloak user UUID (sub) or the user's email.</summary>
public record AddMemberRequest(string UserId);

namespace AuthMan.Contract.Common;

/// <summary>Represents a member of a Keycloak organization as returned by the admin API.</summary>
public record KeycloakOrgMember(string Id, string Username, string? Email, string? FirstName, string? LastName);

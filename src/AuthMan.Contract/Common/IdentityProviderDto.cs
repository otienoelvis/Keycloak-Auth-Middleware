namespace AuthMan.Contract.Common;

/// <summary>Represents a Keycloak identity provider that is visible on the login page.</summary>
public sealed record IdentityProviderDto(string Alias, string ProviderId, string DisplayName);

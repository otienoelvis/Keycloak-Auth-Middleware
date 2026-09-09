namespace AuthMan.Contract.Common;

/// <summary>Represents a Keycloak organization as returned by the admin API.</summary>
public sealed record KeycloakOrganization(string Id, string Name, bool Enabled, List<string> Domains);

public static class KeycloakOrganizationExtensions
{
    /// <summary>
    /// The slug is mirrored into the Keycloak domain as "{slug}.local" — derive it back.
    /// Falls back to a slugified name when no domain exists.
    /// </summary>
    public static string Slug(this KeycloakOrganization org)
    {
        var domain = org.Domains.FirstOrDefault();
        if (string.IsNullOrEmpty(domain))
            return org.Name.ToLowerInvariant().Replace(' ', '-');

        return domain.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            ? domain[..^".local".Length]
            : domain;
    }
}

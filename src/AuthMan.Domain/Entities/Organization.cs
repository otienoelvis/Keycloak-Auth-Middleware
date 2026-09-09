namespace AuthMan.Domain.Entities;

public class Organization
{
    public Guid Id { get; set; }

    /// <summary>Display name (e.g. "Acme Corp").</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>URL-friendly unique key (e.g. "acme-corp").</summary>
    public string Slug { get; set; } = string.Empty;

    /// <summary>Corresponding Keycloak organization ID (UUID). Null until synced.</summary>
    public string? KeycloakOrgId { get; set; }

    public bool IsEnabled { get; set; } = true;

    public DateTime DateCreated { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    /// <summary>Users that belong to this organization.</summary>
    public List<ApplicationUser> Members { get; set; } = [];
}

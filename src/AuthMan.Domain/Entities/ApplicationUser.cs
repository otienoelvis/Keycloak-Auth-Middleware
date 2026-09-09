using Microsoft.AspNetCore.Identity;

namespace AuthMan.Domain.Entities;

public class ApplicationUser : IdentityUser<Guid>
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }

    /// <summary>The organization this user belongs to.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Navigation property to the user's organization.</summary>
    public Organization? Tenant { get; set; }

    public bool IsDeleted { get; set; }
    public DateTime DateCreated { get; set; } = DateTime.UtcNow;
    public DateTime? DeletedAt { get; set; }
}

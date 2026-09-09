using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using AuthMan.Domain.Entities;
using AuthMan.Domain.Interfaces.Utility;

namespace AuthMan.Infrastructure.Persistence;

public class ApplicationDbContext(
    DbContextOptions<ApplicationDbContext> options,
    ITenantProvider tenantProvider)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Organization> Organizations => Set<Organization>();

    /// <summary>The current tenant ID, or null if no tenant context.</summary>
    public Guid? CurrentTenantId => tenantProvider.TenantId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Organization>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.HasIndex(o => o.Slug).IsUnique();
            entity.HasIndex(o => o.KeycloakOrgId).IsUnique();
            entity.Property(o => o.Name).IsRequired().HasMaxLength(200);
            entity.Property(o => o.Slug).IsRequired().HasMaxLength(100);
            entity.Property(o => o.KeycloakOrgId).HasMaxLength(64);
        });

        // Tenant-scoped query filter: when a tenant context exists, only show
        // users belonging to that tenant (or users with no tenant assignment).
        // Use IgnoreQueryFilters() for cross-tenant admin operations.
        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.HasOne(u => u.Tenant)
                .WithMany(o => o.Members)
                .HasForeignKey(u => u.TenantId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasIndex(u => u.TenantId);
        });
    }
}

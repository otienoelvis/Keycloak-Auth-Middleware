using Keycloak.AuthServices.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using AuthMan.Contract.Common;
using AuthMan.Domain.Entities;
using AuthMan.Domain.Interfaces;
using AuthMan.Domain.Interfaces.Utility;
using AuthMan.Infrastructure.Persistence;
using AuthMan.Infrastructure.Services;
using AuthMan.Infrastructure.Services.Utility;

namespace AuthMan.Infrastructure.DiCollection;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.RegisterServices(configuration);
        services.PostgresDbContextConfig(configuration);
        services.AddKeycloakAuthentication(configuration);
        services.AddIdentityServices();
        services.AddKeycloakAdminServices(configuration);
        services.AddCorsPolicies(configuration);

        return services;
    }

    private static IServiceCollection RegisterServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ITenantProvider, TenantProvider>();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<IOrganizationService, OrganizationService>();

        return services;
    }

    private static IServiceCollection AddKeycloakAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddKeycloakWebApiAuthentication(configuration);
        services.AddTransient<IClaimsTransformation, KeycloakClaimsTransformer>();
        return services;
    }

    private static IServiceCollection AddIdentityServices(this IServiceCollection services)
    {
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();
        services.AddScoped<IUserSyncService, UserSyncService>();
        return services;
    }

    private static IServiceCollection AddKeycloakAdminServices(this IServiceCollection services, IConfiguration configuration)
    {
        var adminSection = configuration.GetSection("KeycloakAdmin");
        services.Configure<KeycloakAdminOptions>(adminSection);
        services.AddHttpClient();
        // Caches the admin token + per-user org lists inside KeycloakAdminService.
        services.AddMemoryCache();
        services.AddScoped<IKeycloakAdminService, KeycloakAdminService>();
        return services;
    }

    private static IServiceCollection AddCorsPolicies(this IServiceCollection services, IConfiguration configuration)
    {
        var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(options =>
        {
            options.AddPolicy("AllowWeb", policy =>
            {
                if (allowedOrigins.Length > 0)
                    policy.WithOrigins(allowedOrigins)
                          .AllowAnyHeader()
                          .AllowAnyMethod()
                          .AllowCredentials();
                else
                    policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
            });
        });
        return services;
    }

    private static IServiceCollection PostgresDbContextConfig(this IServiceCollection services, IConfiguration configuration)
    {
        var postgresDbSettings = configuration.GetSection("ConnectionStrings").Get<PostgresDbSettings>();

        ArgumentNullException.ThrowIfNull(postgresDbSettings);

        services.Configure<PostgresDbSettings>(configuration.GetSection("ConnectionStrings"));

        void ConfigureOptions(DbContextOptionsBuilder options)
        {
            options.UseNpgsql(postgresDbSettings.DefaultConnection)
                .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
                .LogTo(Console.WriteLine, LogLevel.Warning);
            options.EnableSensitiveDataLogging(false);
        }

        var isDesignTime = Environment.GetCommandLineArgs().Any(a => a.Contains("dotnet-ef") || a.Contains("ef.dll"));

        if (isDesignTime)
            services.AddDbContext<ApplicationDbContext>(ConfigureOptions, ServiceLifetime.Scoped);
        else
            services.AddDbContextPool<ApplicationDbContext>(ConfigureOptions, postgresDbSettings.PoolSize);

        return services;
    }
}

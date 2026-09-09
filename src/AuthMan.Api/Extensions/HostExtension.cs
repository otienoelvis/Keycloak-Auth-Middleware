using Microsoft.EntityFrameworkCore;

namespace AuthMan.API.Extensions;

public static class HostExtension
{
    public static IHost MigrateDatabase<TContext>(this IHost host) where TContext : DbContext
    {
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;

        var logger = services.GetRequiredService<ILogger<TContext>>();
        var contextName = typeof(TContext).Name;
        try
        {
            var context = services.GetRequiredService<TContext>();
            context.Database.Migrate();
            logger.LogInformation(
                "Database migration completed successfully for context {ContextName}.",
                contextName);
        }
        catch (Exception ex)
        {
            logger.LogError(
                ex,
                "An error occurred while migrating the database for context {ContextName}.",
                contextName);
        }

        return host;
    }
}

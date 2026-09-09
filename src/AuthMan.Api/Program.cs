using System.Reflection;
using Scalar.AspNetCore;
using Serilog;
using AuthMan.API.DiCollection;
using AuthMan.API.Extensions;
using AuthMan.API.Middleware;
using AuthMan.Infrastructure.DiCollection;
using AuthMan.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);
builder.AddCoreServices();

builder.Host.UseSerilog((ctx, lc) => lc
    .WriteTo.Console()
    .ReadFrom.Configuration(ctx.Configuration));
builder.Services.AddOpenApi();
builder.Services.AddControllers();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsProduction())
{
    app.MapOpenApi();
}

app.MapScalarApiReference(options =>
{
    options.Title = "AuthMan API";
    options.Theme = ScalarTheme.Purple;
    options.WithDefaultHttpClient(ScalarTarget.CSharp, ScalarClient.HttpClient);
});

app.MigrateDatabase<ApplicationDbContext>();

app.MapGet("/health", () => new
{
    Status = "Healthy",
    Environment = app.Environment.EnvironmentName,
    Timestamp = DateTime.UtcNow,
    Version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(),
    ConfigurationFiles = new[]
    {
        "appsettings.json",
        $"appsettings.{app.Environment.EnvironmentName}.json"
    }
}).WithTags("Health");

app.MapGet("/healthz", () => Results.Ok("ok")).ExcludeFromDescription();

app.UseCors("AllowWeb");
app.UseRouting();
app.UseMiddleware<TenantResolutionMiddleware>();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

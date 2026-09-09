using Newtonsoft.Json;
using Serilog;
using AuthMan.Api.Filters;
using AuthMan.Infrastructure.DiCollection;

namespace AuthMan.API.DiCollection;

public static partial class CoreServices
{
    extension(WebApplicationBuilder builder)
    {
        public WebApplicationBuilder AddCoreServices()
        {
            builder.Services.AddControllers()
                .AddNewtonsoftJson(
                    options =>
                    {
                        options.SerializerSettings.ReferenceLoopHandling = ReferenceLoopHandling.Ignore;
                    });

            builder.Host.UseSerilog((ctx, lc) => lc
                .WriteTo.Console()
                .ReadFrom.Configuration(ctx.Configuration));

            builder.Services.AddHttpContextAccessor();
            builder.AddCors();
            builder.Services.AddInfrastructure(builder.Configuration);
            builder.Services.AddHttpClient();

            // Filters applied via BaseController [ServiceFilter(...)]
            builder.Services.AddScoped<HandleApiExceptionFilter>();

            // Server-to-server endpoints: only tokens issued for the admin
            // service-account client (azp = myapi-admin-client) are accepted.
            builder.Services.AddAuthorization(options =>
            {
                options.AddPolicy("ServerOnly", policy =>
                    policy.RequireAuthenticatedUser()
                          .RequireClaim("azp", "myapi-admin-client", "api-beta-client"));
            });

            return builder;
        }
        
        private void AddCors()
        {
            builder.Services.AddCors(options =>
            {
                options.AddPolicy("AllowWeb", policy =>
                {
                    policy.SetIsOriginAllowed(origin =>
                        {
                            if (string.IsNullOrEmpty(origin)) return false;
                            var uri = new Uri(origin);
                            return uri.Host == "localhost" ||
                                   uri.Host == "127.0.0.1" ||
                                   uri.Host == "myfrontend.org" ||
                                   uri.Host.EndsWith(".myfrontend.org") ||
                                   uri.Host == "myapi.com" ||
                                   uri.Host.EndsWith(".myapi.com");
                        })
                        .AllowAnyMethod()
                        .AllowAnyHeader()
                        .AllowCredentials();
                });
            });
        }
    }

}

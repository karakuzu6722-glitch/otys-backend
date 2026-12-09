using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using StudentCommunity.Business;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities;
using StudentCommunity.WebAPI.Errors;

namespace StudentCommunity.WebAPI.Extensions;

public static class SecurityExtensions
{
    private static readonly JsonSerializerOptions JsonErrorOptions = new(JsonSerializerDefaults.Web);

    public static IServiceCollection AddApiSecurity(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services
            .AddIdentity<AppUser, IdentityRole<int>>(IdentityConfiguration.Apply)
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        services.Configure<SecurityStampValidatorOptions>(options =>
        {
            options.ValidationInterval = TimeSpan.FromMinutes(1);
        });

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "otys.auth";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = Enum.TryParse<SameSiteMode>(
                configuration["Auth:CookieSameSite"],
                ignoreCase: true,
                out var sameSite)
                ? sameSite
                : SameSiteMode.Lax;
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.SlidingExpiration = true;

            options.Events.OnRedirectToLogin = async context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.ContentType = "application/json; charset=utf-8";
                var traceId = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
                var payload = new ApiErrorResponse(
                    StatusCodes.Status401Unauthorized,
                    ErrorCodes.Unauthorized,
                    ErrorMessages.Unauthorized,
                    null,
                    traceId);
                await context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonErrorOptions));
            };

            options.Events.OnRedirectToAccessDenied = async context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                context.Response.ContentType = "application/json; charset=utf-8";
                var traceId = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
                var payload = new ApiErrorResponse(
                    StatusCodes.Status403Forbidden,
                    ErrorCodes.Forbidden,
                    ErrorMessages.Forbidden,
                    null,
                    traceId);
                await context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonErrorOptions));
            };
        });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build());

        var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(options =>
        {
            options.AddDefaultPolicy(policy =>
            {
                if (allowedOrigins.Length > 0)
                {
                    policy.WithOrigins(allowedOrigins)
                        .AllowAnyHeader()
                        .AllowAnyMethod()
                        .AllowCredentials();
                }
            });
        });

        var configuredHttpsPort = configuration.GetValue<int?>("HttpsRedirection:HttpsPort");
        if (configuredHttpsPort.HasValue)
        {
            services.AddHttpsRedirection(options =>
            {
                options.HttpsPort = configuredHttpsPort.Value;
            });
        }

        return services;
    }

    public static WebApplication UseApiSecurity(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }

        app.UseHttpsRedirection();
        app.UseCors();
        app.UseAuthentication();
        app.UseAuthorization();

        return app;
    }
}

using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StudentCommunity.Entities;

namespace StudentCommunity.DataAccess;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        using var scope = serviceProvider.CreateScope();
        var sp = scope.ServiceProvider;

        var db = sp.GetRequiredService<AppDbContext>();
        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole<int>>>();
        var configuration = sp.GetRequiredService<IConfiguration>();
        var timeProvider = sp.GetService<TimeProvider>() ?? TimeProvider.System;
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");

        var provider = configuration["Database:Provider"] ?? "SqlServer";
        if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            await db.Database.EnsureCreatedAsync(ct);
        }
        else if (configuration.GetValue("Database:ApplyMigrationsOnStartup", true))
        {
            await db.Database.MigrateAsync(ct);
        }

        foreach (var roleName in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var result = await roleManager.CreateAsync(new IdentityRole<int>(roleName));
                if (!result.Succeeded)
                {
                    logger.LogError("Rol oluşturulamadı: {Role} - {Errors}", roleName,
                        string.Join(", ", result.Errors.Select(e => e.Description)));
                }
            }
        }

        if (configuration.GetValue("Features:ApplicationLimitEnabled", false))
        {
            var exists = await db.SystemSettings
                .AnyAsync(s => s.Key == SystemSettingKeys.ApplicationLimit, ct);

            if (!exists)
            {
                var initialValue = configuration.GetValue("Features:ApplicationLimitInitialValue", 3);
                db.SystemSettings.Add(new SystemSetting
                {
                    Key = SystemSettingKeys.ApplicationLimit,
                    Value = initialValue.ToString(CultureInfo.InvariantCulture),
                    UpdatedAt = timeProvider.GetUtcNow().UtcDateTime
                });
                await db.SaveChangesAsync(ct);
            }
        }

        if (configuration.GetValue("Seed:SampleData", false))
        {
            await SampleDataSeeder.SeedAsync(sp, ct);
        }
    }
}

using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class SampleDataSeederTests
{
    private static string GeneratePassword() =>
        "Tst!" + Guid.NewGuid().ToString("N")[..10] + "a1A";

    private static async Task<(ServiceProvider Root, IServiceScope Scope, SqliteConnection Connection)> CreateEmptyDatabaseAsync(
        string seedPassword)
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Seed:DefaultPassword"] = seedPassword,
                ["Seed:EmailDomain"] = "universite.example"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddLogging();
        services.AddDbContext<AppDbContext>(o => o.UseSqlite(connection));
        services.AddIdentityCore<AppUser>(IdentityConfiguration.Apply)
            .AddRoles<IdentityRole<int>>()
            .AddEntityFrameworkStores<AppDbContext>();

        var root = services.BuildServiceProvider();
        var scope = root.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureCreatedAsync();

        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<int>>>();
        foreach (var role in AppRoles.All)
        {
            await roles.CreateAsync(new IdentityRole<int>(role));
        }

        return (root, scope, connection);
    }

    [Fact]
    public async Task Seed_PasswordViolatesPolicy_ThrowsClearMessage_AndWritesNothing()
    {
        var (root, scope, connection) = await CreateEmptyDatabaseAsync("kisa");
        await using var _ = root;
        await using var __ = connection;
        using var ___ = scope;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            SampleDataSeeder.SeedAsync(scope.ServiceProvider));

        Assert.Equal(SampleDataSeeder.InvalidSeedPasswordMessage, ex.Message);

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.ChangeTracker.Clear();
        Assert.Equal(0, await db.Faculties.CountAsync());
        Assert.Equal(0, await db.AcademicTerms.CountAsync());
        Assert.Equal(0, await db.Users.CountAsync());
    }

    [Fact]
    public async Task Seed_FailsMidway_RollsBackEverything()
    {
        var password = GeneratePassword();
        var (root, scope, connection) = await CreateEmptyDatabaseAsync(password);
        await using var _ = root;
        await using var __ = connection;
        using var ___ = scope;

        // Tohumlamanın ilk öğrencisiyle aynı öğrenci numarasına sahip bir kullanıcı: fakülteler, dönemler ve
        // Süper Admin eklendikten sonra öğrenci oluşturulurken benzersizlik ihlali oluşur.
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var existing = new AppUser
        {
            UserName = "mevcut@universite.example",
            Email = "mevcut@universite.example",
            FullName = "Mevcut Kullanıcı",
            StudentNumber = "2026000001",
            AccountStatus = AccountStatus.Active
        };
        Assert.True((await userManager.CreateAsync(existing, password)).Succeeded);

        await Assert.ThrowsAnyAsync<Exception>(() => SampleDataSeeder.SeedAsync(scope.ServiceProvider));

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.ChangeTracker.Clear();
        Assert.Equal(0, await db.Faculties.CountAsync());
        Assert.Equal(0, await db.Departments.CountAsync());
        Assert.Equal(0, await db.AcademicTerms.CountAsync());
        Assert.Equal(0, await db.Communities.CountAsync());
        Assert.Equal(1, await db.Users.CountAsync()); // yalnızca önceden var olan kullanıcı
    }
}

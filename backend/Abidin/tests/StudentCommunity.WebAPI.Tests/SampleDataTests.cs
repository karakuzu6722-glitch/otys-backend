using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;
using StudentCommunity.WebAPI.Tests.Infrastructure;

namespace StudentCommunity.WebAPI.Tests;

public class SampleDataTests
{
    private static string GeneratePassword() =>
        "Tst!" + Guid.NewGuid().ToString("N")[..10] + "a1A";

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentBag<(LogLevel Level, string Category, string Message)> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, Entries);

        public void Dispose() { }

        private sealed class CapturingLogger(
            string category,
            ConcurrentBag<(LogLevel Level, string Category, string Message)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                entries.Add((logLevel, category, formatter(state, exception)));
            }
        }
    }

    private sealed class SeededApiFactory(string? seedPassword, CapturingLoggerProvider? loggerProvider = null) : ApiFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("Seed:SampleData", "true");
            builder.UseSetting("Seed:DefaultPassword", seedPassword ?? string.Empty);

            if (loggerProvider is not null)
            {
                builder.ConfigureLogging(logging =>
                {
                    logging.AddProvider(loggerProvider);
                });
            }
        }
    }

    [Fact]
    public async Task SampleSeed_Creates30Students_2Passive_1Admin_50Communities_45Active()
    {
        var password = GeneratePassword();
        await using var factory = new SeededApiFactory(password);
        await factory.InitializeAsync();
        using var _ = factory.CreateClient(); // Uygulamayı ve DbInitializer'ı tetikler

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

        var students = await userManager.GetUsersInRoleAsync(AppRoles.Student);
        var admins = await userManager.GetUsersInRoleAsync(AppRoles.SuperAdmin);
        var presidents = await userManager.GetUsersInRoleAsync(AppRoles.CommunityPresident);

        Assert.Equal(30, students.Count);
        Assert.Equal(28, students.Count(s => s.AccountStatus == AccountStatus.Active));
        Assert.Equal(2, students.Count(s => s.AccountStatus == AccountStatus.Passive));
        Assert.Single(admins);
        Assert.Equal("admin@universite.example", admins[0].Email);
        Assert.Equal(10, presidents.Count);

        var communities = await db.Communities.AsNoTracking().ToListAsync();
        Assert.Equal(50, communities.Count);
        Assert.Equal(45, communities.Count(c => c.Status == CommunityStatus.Active));
        Assert.Equal(5, communities.Count(c => c.Status == CommunityStatus.Passive));

        Assert.Equal(10, await db.PresidentAssignments.CountAsync(a => a.Status == AssignmentStatus.Active));
        Assert.True(await db.PresidentAssignments.AnyAsync(a => a.Status == AssignmentStatus.Passive));
        Assert.True(await db.Memberships.AnyAsync(m => m.Status == MembershipStatus.Passive && m.EndDate != null));
        Assert.True(await db.MembershipApplications.AnyAsync(a => a.Status == ApplicationStatus.Pending));
        Assert.True(await db.MembershipApplications.AnyAsync(a => a.Status == ApplicationStatus.Rejected && a.RejectionReason != null));
        Assert.True(await db.Events.AnyAsync(e => e.Status == EventStatus.Published));
        Assert.True(await db.Events.AnyAsync(e => e.Status == EventStatus.Completed));
        Assert.True(await db.Announcements.AnyAsync());
        Assert.Equal(0, await db.AuditLogs.CountAsync());

        // İdempotentlik: ikinci çağrı kayıtları çoğaltmaz
        await DbInitializer.InitializeAsync(factory.Services);
        Assert.Equal(50, await db.Communities.CountAsync());
        Assert.Equal(30, (await userManager.GetUsersInRoleAsync(AppRoles.Student)).Count);
    }

    [Fact]
    public async Task SampleSeed_StudentsHaveDepartmentsAndUniqueNumbers_NoNationalId()
    {
        var password = GeneratePassword();
        await using var factory = new SeededApiFactory(password);
        await factory.InitializeAsync();
        using var _ = factory.CreateClient();

        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

        var students = await userManager.GetUsersInRoleAsync(AppRoles.Student);
        Assert.Equal(30, students.Count);
        Assert.All(students, s =>
        {
            Assert.NotNull(s.DepartmentId);
            Assert.False(string.IsNullOrWhiteSpace(s.StudentNumber));
            Assert.Equal(10, s.StudentNumber!.Length);
            Assert.EndsWith("@universite.example", s.Email);
            Assert.Null(s.KvkkConsentAt);
            Assert.Null(s.KvkkTextVersion);
        });

        var uniqueNumbers = students.Select(s => s.StudentNumber).Distinct(StringComparer.Ordinal).Count();
        Assert.Equal(30, uniqueNumbers);

        // NFR-10: AppUser üzerinde T.C. kimlik numarası alanı yoktur
        var forbiddenTokens = new[] { "Tc", "Kimlik", "NationalId", "IdentityNumber" };
        var propertyNames = typeof(AppUser).GetProperties().Select(p => p.Name).ToList();
        foreach (var token in forbiddenTokens)
        {
            Assert.DoesNotContain(propertyNames, name => name.Contains(token, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public async Task SampleSeed_ListCommunities_RespondsUnder2Seconds()
    {
        var password = GeneratePassword();
        await using var factory = new SeededApiFactory(password);
        await factory.InitializeAsync();

        using var client = factory.CreateClient();
        await factory.LoginAsync(client, "2026000011@universite.example", password);

        // Isınma: ilk istek sorgu derlemesini ve JIT süresini içerir; NFR-01 çalışan sistemdeki açılış süresini ölçer.
        (await client.GetAsync("/api/communities")).EnsureSuccessStatusCode();

        var sw = Stopwatch.StartNew();
        var response = await client.GetAsync("/api/communities");
        sw.Stop();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2), $"Beklenen < 2 sn, gerçekleşen: {sw.Elapsed.TotalMilliseconds:F0} ms");

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(45, doc.RootElement.GetArrayLength());
    }

    [Fact]
    public async Task SampleSeed_WithoutPassword_SkipsUsers_LogsWarning()
    {
        var loggerProvider = new CapturingLoggerProvider();
        await using var factory = new SeededApiFactory(seedPassword: null, loggerProvider);
        await factory.InitializeAsync();
        using var _ = factory.CreateClient();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(0, await db.Users.CountAsync());
        Assert.Equal(0, await db.Communities.CountAsync());
        Assert.Contains(
            loggerProvider.Entries,
            e => e.Level == LogLevel.Warning
                 && e.Message.Contains("Seed:DefaultPassword tanımlı değil", StringComparison.Ordinal));
    }
}

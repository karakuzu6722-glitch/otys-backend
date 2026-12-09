using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using StudentCommunity.Business.Common;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;
using StudentCommunity.WebAPI.Tests.Infrastructure;

namespace StudentCommunity.WebAPI.Tests;

public class AuthEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string GeneratePassword() =>
        "Tst!" + Guid.NewGuid().ToString("N")[..10] + "a1A";

    [Fact]
    public async Task GetKvkk_Anonymous_ReturnsText()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/auth/kvkk");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("1.0", doc.RootElement.GetProperty("version").GetString());
        Assert.False(string.IsNullOrWhiteSpace(doc.RootElement.GetProperty("text").GetString()));
    }

    [Fact]
    public async Task Login_TwoStepKvkk_ThenSucceeds_SetsCookie()
    {
        var password = GeneratePassword();
        var email = $"kvkk-{Guid.NewGuid():N}@universite.example";
        var studentNo = $"2026{Random.Shared.Next(100000, 999999)}";

        await factory.SeedAsync(async sp =>
        {
            var userManager = sp.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = "KVKK Test Öğrenci",
                StudentNumber = studentNo,
                AccountStatus = AccountStatus.Active,
                CreatedAt = factory.Clock.GetUtcNow().UtcDateTime
            };
            var res = await userManager.CreateAsync(user, password);
            Assert.True(res.Succeeded);
            await userManager.AddToRoleAsync(user, AppRoles.Student);
        });

        using var client = factory.CreateClient();

        // 1. Adım: KVKK onayı olmadan giriş -> KvkkConsentRequired ve Set-Cookie yok
        var firstResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            identifier = email,
            password
        });

        Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
        Assert.False(firstResponse.Headers.Contains("Set-Cookie"));

        using var firstDoc = JsonDocument.Parse(await firstResponse.Content.ReadAsStringAsync());
        Assert.Equal("KvkkConsentRequired", firstDoc.RootElement.GetProperty("status").GetString());
        var kvkkVersion = firstDoc.RootElement.GetProperty("kvkk").GetProperty("version").GetString();
        Assert.False(string.IsNullOrWhiteSpace(kvkkVersion));

        // 2. Adım: KVKK onayı ile giriş -> Succeeded ve otys.auth cookie
        var secondResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            identifier = email,
            password,
            kvkkAccepted = true,
            kvkkVersion
        });

        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
        Assert.True(secondResponse.Headers.TryGetValues("Set-Cookie", out var cookies));
        Assert.Contains(cookies, c => c.Contains("otys.auth=", StringComparison.Ordinal));

        using var secondDoc = JsonDocument.Parse(await secondResponse.Content.ReadAsStringAsync());
        Assert.Equal("Succeeded", secondDoc.RootElement.GetProperty("status").GetString());
        Assert.Equal(email, secondDoc.RootElement.GetProperty("user").GetProperty("email").GetString());
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401_GenericTurkishMessage()
    {
        var password = GeneratePassword();
        var email = $"wrong-{Guid.NewGuid():N}@universite.example";

        await factory.SeedAsync(async sp =>
        {
            var userManager = sp.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = "Yanlış Parola Öğrenci",
                AccountStatus = AccountStatus.Active,
                CreatedAt = factory.Clock.GetUtcNow().UtcDateTime
            };
            var res = await userManager.CreateAsync(user, password);
            Assert.True(res.Succeeded);
            await userManager.AddToRoleAsync(user, AppRoles.Student);
        });

        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            identifier = email,
            password = GeneratePassword()
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(401, doc.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(ErrorCodes.InvalidCredentials, doc.RootElement.GetProperty("code").GetString());
        Assert.Equal(ErrorMessages.InvalidCredentials, doc.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Me_WithoutCookie_Returns401Json()
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(401, doc.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(ErrorCodes.Unauthorized, doc.RootElement.GetProperty("code").GetString());
        Assert.Equal(ErrorMessages.Unauthorized, doc.RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Logout_ThenMe_Returns401()
    {
        var password = GeneratePassword();
        var email = $"logout-{Guid.NewGuid():N}@universite.example";

        await factory.SeedAsync(async sp =>
        {
            var userManager = sp.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = "Çıkış Test Öğrenci",
                AccountStatus = AccountStatus.Active,
                CreatedAt = factory.Clock.GetUtcNow().UtcDateTime
            };
            var res = await userManager.CreateAsync(user, password);
            Assert.True(res.Succeeded);
            await userManager.AddToRoleAsync(user, AppRoles.Student);
        });

        using var client = factory.CreateClient();
        await factory.LoginAsync(client, email, password);

        var meBefore = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, meBefore.StatusCode);

        var logoutResponse = await client.PostAsync("/api/auth/logout", content: null);
        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);

        var meAfter = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, meAfter.StatusCode);
    }

    [Fact]
    public async Task Login_ResponseRoles_StudentPresidentAdmin()
    {
        var studentPassword = GeneratePassword();
        var presidentPassword = GeneratePassword();
        var adminPassword = GeneratePassword();

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var studentEmail = $"ogr-{suffix}@universite.example";
        var presidentEmail = $"baskan-{suffix}@universite.example";
        var adminEmail = $"admin-{suffix}@universite.example";
        var communityName = $"Robotik Topluluğu {suffix}";

        await factory.SeedAsync(async sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var userManager = sp.GetRequiredService<UserManager<AppUser>>();
            var now = factory.Clock.GetUtcNow().UtcDateTime;

            var term = new AcademicTerm
            {
                Name = $"2026-2027 Güz {suffix}",
                StartDate = new DateOnly(2026, 9, 14),
                EndDate = new DateOnly(2027, 1, 31)
            };
            db.AcademicTerms.Add(term);

            var community = new Community
            {
                Name = communityName,
                NormalizedName = CommunityNameNormalizer.Normalize(communityName),
                FoundedYear = 2021,
                Description = "Robotik çalışmaları topluluğu.",
                AcademicAdvisor = "Dr. Test Danışman",
                ContactInfo = $"robotik-{suffix}@universite.example",
                Status = CommunityStatus.Active,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Communities.Add(community);
            await db.SaveChangesAsync();

            var admin = new AppUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true,
                FullName = "Süper Admin Test",
                AccountStatus = AccountStatus.Active,
                CreatedAt = now
            };
            Assert.True((await userManager.CreateAsync(admin, adminPassword)).Succeeded);
            Assert.True((await userManager.AddToRoleAsync(admin, AppRoles.SuperAdmin)).Succeeded);

            var student = new AppUser
            {
                UserName = studentEmail,
                Email = studentEmail,
                EmailConfirmed = true,
                FullName = "Normal Öğrenci Test",
                StudentNumber = $"2026A{suffix[..5]}",
                AccountStatus = AccountStatus.Active,
                CreatedAt = now
            };
            Assert.True((await userManager.CreateAsync(student, studentPassword)).Succeeded);
            Assert.True((await userManager.AddToRoleAsync(student, AppRoles.Student)).Succeeded);

            var president = new AppUser
            {
                UserName = presidentEmail,
                Email = presidentEmail,
                EmailConfirmed = true,
                FullName = "Topluluk Başkanı Test",
                StudentNumber = $"2026B{suffix[..5]}",
                AccountStatus = AccountStatus.Active,
                CreatedAt = now
            };
            Assert.True((await userManager.CreateAsync(president, presidentPassword)).Succeeded);
            Assert.True((await userManager.AddToRoleAsync(president, AppRoles.Student)).Succeeded);
            Assert.True((await userManager.AddToRoleAsync(president, AppRoles.CommunityPresident)).Succeeded);

            var assignment = new PresidentAssignment
            {
                UserId = president.Id,
                CommunityId = community.Id,
                AssignedById = admin.Id,
                StartDate = now,
                Status = AssignmentStatus.Active
            };
            db.PresidentAssignments.Add(assignment);
            await db.SaveChangesAsync();

            db.Memberships.Add(new Membership
            {
                UserId = president.Id,
                CommunityId = community.Id,
                AcademicTermId = term.Id,
                StartDate = now,
                Status = MembershipStatus.Active,
                SourcePresidentAssignmentId = assignment.Id
            });
            await db.SaveChangesAsync();
        });

        // 1. Öğrenci
        using (var studentClient = factory.CreateClient())
        {
            await factory.LoginAsync(studentClient, studentEmail, studentPassword);
            var meResp = await studentClient.GetAsync("/api/auth/me");
            Assert.Equal(HttpStatusCode.OK, meResp.StatusCode);
            using var doc = JsonDocument.Parse(await meResp.Content.ReadAsStringAsync());
            var roles = doc.RootElement.GetProperty("roles").EnumerateArray().Select(e => e.GetString()).ToList();
            Assert.Contains(AppRoles.Student, roles);
            Assert.DoesNotContain(AppRoles.CommunityPresident, roles);
            Assert.Equal(JsonValueKind.Null, doc.RootElement.GetProperty("managedCommunity").ValueKind);
        }

        // 2. Topluluk Başkanı
        using (var presidentClient = factory.CreateClient())
        {
            await factory.LoginAsync(presidentClient, presidentEmail, presidentPassword);
            var meResp = await presidentClient.GetAsync("/api/auth/me");
            Assert.Equal(HttpStatusCode.OK, meResp.StatusCode);
            using var doc = JsonDocument.Parse(await meResp.Content.ReadAsStringAsync());
            var roles = doc.RootElement.GetProperty("roles").EnumerateArray().Select(e => e.GetString()).ToList();
            Assert.Contains(AppRoles.Student, roles);
            Assert.Contains(AppRoles.CommunityPresident, roles);
            Assert.Equal(communityName, doc.RootElement.GetProperty("managedCommunity").GetProperty("name").GetString());
        }

        // 3. Süper Admin
        using (var adminClient = factory.CreateClient())
        {
            await factory.LoginAsync(adminClient, adminEmail, adminPassword);
            var meResp = await adminClient.GetAsync("/api/auth/me");
            Assert.Equal(HttpStatusCode.OK, meResp.StatusCode);
            using var doc = JsonDocument.Parse(await meResp.Content.ReadAsStringAsync());
            var roles = doc.RootElement.GetProperty("roles").EnumerateArray().Select(e => e.GetString()).ToList();
            Assert.Contains(AppRoles.SuperAdmin, roles);
            Assert.Equal(JsonValueKind.Null, doc.RootElement.GetProperty("managedCommunity").ValueKind);
        }
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudentCommunity.Business.Common;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;
using StudentCommunity.WebAPI.Tests.Infrastructure;

namespace StudentCommunity.WebAPI.Tests;

public class AuthorizationTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string GeneratePassword() =>
        "Tst!" + Guid.NewGuid().ToString("N")[..10] + "a1A";

    private sealed record AuthScenario(
        string AdminEmail, string AdminPass,
        string PresAEmail, string PresAPass, int CommunityAId,
        string PresBEmail, string PresBPass, int CommunityBId,
        string StudentAEmail, string StudentAPass,
        string StudentBEmail, string StudentBPass);

    private static async Task<AuthScenario> SeedScenarioAsync(ApiFactory targetFactory)
    {
        var adminPass = GeneratePassword();
        var presAPass = GeneratePassword();
        var presBPass = GeneratePassword();
        var studentAPass = GeneratePassword();
        var studentBPass = GeneratePassword();

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var adminEmail = $"adm-{suffix}@universite.example";
        var presAEmail = $"presa-{suffix}@universite.example";
        var presBEmail = $"presb-{suffix}@universite.example";
        var studentAEmail = $"stda-{suffix}@universite.example";
        var studentBEmail = $"stdb-{suffix}@universite.example";

        var communityAId = 0;
        var communityBId = 0;

        await targetFactory.SeedAsync(async sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var userManager = sp.GetRequiredService<UserManager<AppUser>>();
            var now = targetFactory.Clock.GetUtcNow().UtcDateTime;

            var deptId = await db.Departments.Select(d => (int?)d.Id).FirstOrDefaultAsync();
            if (!deptId.HasValue)
            {
                var faculty = new Faculty { Name = "Mühendislik Fakültesi" };
                var department = new Department { Name = "Bilgisayar Mühendisliği", Faculty = faculty };
                db.Faculties.Add(faculty);
                db.Departments.Add(department);
                await db.SaveChangesAsync();
                deptId = department.Id;
            }

            var termId = await db.AcademicTerms.Select(t => (int?)t.Id).FirstOrDefaultAsync();
            if (!termId.HasValue)
            {
                var term = new AcademicTerm
                {
                    Name = "2026-2027 Güz",
                    StartDate = new DateOnly(2026, 9, 14),
                    EndDate = new DateOnly(2027, 1, 31)
                };
                db.AcademicTerms.Add(term);
                await db.SaveChangesAsync();
                termId = term.Id;
            }

            async Task<AppUser> CreateUserAsync(string email, string password, string fullName, string[] roles, bool isStudent)
            {
                var user = new AppUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    FullName = fullName,
                    StudentNumber = isStudent ? $"2026{Random.Shared.Next(100000, 999999)}" : null,
                    DepartmentId = isStudent ? deptId : null,
                    AccountStatus = AccountStatus.Active,
                    CreatedAt = now
                };
                Assert.True((await userManager.CreateAsync(user, password)).Succeeded);
                foreach (var role in roles)
                {
                    Assert.True((await userManager.AddToRoleAsync(user, role)).Succeeded);
                }
                return user;
            }

            var admin = await CreateUserAsync(adminEmail, adminPass, "Yetki Admin", [AppRoles.SuperAdmin], false);
            var presA = await CreateUserAsync(presAEmail, presAPass, "Başkan A", [AppRoles.Student, AppRoles.CommunityPresident], true);
            var presB = await CreateUserAsync(presBEmail, presBPass, "Başkan B", [AppRoles.Student, AppRoles.CommunityPresident], true);
            _ = await CreateUserAsync(studentAEmail, studentAPass, "Öğrenci A", [AppRoles.Student], true);
            _ = await CreateUserAsync(studentBEmail, studentBPass, "Öğrenci B", [AppRoles.Student], true);

            var nameA = $"Topluluk A {suffix}";
            var commA = new Community
            {
                Name = nameA,
                NormalizedName = CommunityNameNormalizer.Normalize(nameA),
                FoundedYear = 2020,
                Description = "Topluluk A açıklaması.",
                AcademicAdvisor = "Dr. Danışman A",
                ContactInfo = $"a-{suffix}@universite.example",
                Status = CommunityStatus.Active,
                CreatedAt = now,
                UpdatedAt = now
            };

            var nameB = $"Topluluk B {suffix}";
            var commB = new Community
            {
                Name = nameB,
                NormalizedName = CommunityNameNormalizer.Normalize(nameB),
                FoundedYear = 2021,
                Description = "Topluluk B açıklaması.",
                AcademicAdvisor = "Dr. Danışman B",
                ContactInfo = $"b-{suffix}@universite.example",
                Status = CommunityStatus.Active,
                CreatedAt = now,
                UpdatedAt = now
            };

            db.Communities.AddRange(commA, commB);
            await db.SaveChangesAsync();
            communityAId = commA.Id;
            communityBId = commB.Id;

            var assignA = new PresidentAssignment
            {
                UserId = presA.Id,
                CommunityId = commA.Id,
                AssignedById = admin.Id,
                StartDate = now,
                Status = AssignmentStatus.Active
            };
            var assignB = new PresidentAssignment
            {
                UserId = presB.Id,
                CommunityId = commB.Id,
                AssignedById = admin.Id,
                StartDate = now,
                Status = AssignmentStatus.Active
            };
            db.PresidentAssignments.AddRange(assignA, assignB);
            await db.SaveChangesAsync();

            db.Memberships.AddRange(
                new Membership
                {
                    UserId = presA.Id,
                    CommunityId = commA.Id,
                    AcademicTermId = termId.Value,
                    StartDate = now,
                    Status = MembershipStatus.Active,
                    SourcePresidentAssignmentId = assignA.Id
                },
                new Membership
                {
                    UserId = presB.Id,
                    CommunityId = commB.Id,
                    AcademicTermId = termId.Value,
                    StartDate = now,
                    Status = MembershipStatus.Active,
                    SourcePresidentAssignmentId = assignB.Id
                });
            await db.SaveChangesAsync();
        });

        return new AuthScenario(
            adminEmail, adminPass,
            presAEmail, presAPass, communityAId,
            presBEmail, presBPass, communityBId,
            studentAEmail, studentAPass,
            studentBEmail, studentBPass);
    }

    [Fact]
    public async Task Student_AdminEndpoints_Return403()
    {
        var s = await SeedScenarioAsync(factory);

        using var client = factory.CreateClient();
        await factory.LoginAsync(client, s.StudentAEmail, s.StudentAPass);

        var getResp = await client.GetAsync("/api/admin/communities");
        Assert.Equal(HttpStatusCode.Forbidden, getResp.StatusCode);

        var postResp = await client.PostAsJsonAsync("/api/admin/communities", new
        {
            name = "Yetkisiz Topluluk",
            foundedYear = 2024,
            description = "Açıklama",
            academicAdvisor = "Dr. X",
            contactInfo = "x@universite.example"
        });
        Assert.Equal(HttpStatusCode.Forbidden, postResp.StatusCode);
    }

    [Fact]
    public async Task Student_PresidentEndpoints_Return403()
    {
        var s = await SeedScenarioAsync(factory);

        using var client = factory.CreateClient();
        await factory.LoginAsync(client, s.StudentAEmail, s.StudentAPass);

        var commResp = await client.GetAsync("/api/president/community");
        Assert.Equal(HttpStatusCode.Forbidden, commResp.StatusCode);

        var appsResp = await client.GetAsync($"/api/president/communities/{s.CommunityAId}/applications");
        Assert.Equal(HttpStatusCode.Forbidden, appsResp.StatusCode);

        var membersResp = await client.GetAsync($"/api/president/communities/{s.CommunityAId}/members");
        Assert.Equal(HttpStatusCode.Forbidden, membersResp.StatusCode);
    }

    [Fact]
    public async Task PresidentOfA_CommunityB_Endpoints_Return403()
    {
        var s = await SeedScenarioAsync(factory);

        using var presAClient = factory.CreateClient();
        await factory.LoginAsync(presAClient, s.PresAEmail, s.PresAPass);

        var appsResp = await presAClient.GetAsync($"/api/president/communities/{s.CommunityBId}/applications");
        Assert.Equal(HttpStatusCode.Forbidden, appsResp.StatusCode);

        var membersResp = await presAClient.GetAsync($"/api/president/communities/{s.CommunityBId}/members");
        Assert.Equal(HttpStatusCode.Forbidden, membersResp.StatusCode);

        var now = factory.Clock.GetUtcNow().UtcDateTime;
        var eventResp = await presAClient.PostAsJsonAsync($"/api/president/communities/{s.CommunityBId}/events", new
        {
            name = "Yetkisiz Etkinlik",
            description = "Açıklama",
            location = "Salon",
            startTime = now.AddDays(2),
            endTime = now.AddDays(2).AddHours(2)
        });
        Assert.Equal(HttpStatusCode.Forbidden, eventResp.StatusCode);
    }

    [Fact]
    public async Task President_CannotCreateCommunity_Or_Deactivate_Return403()
    {
        var s = await SeedScenarioAsync(factory);

        using var presAClient = factory.CreateClient();
        await factory.LoginAsync(presAClient, s.PresAEmail, s.PresAPass);

        var createResp = await presAClient.PostAsJsonAsync("/api/admin/communities", new
        {
            name = "Başkanın Açtığı Topluluk",
            foundedYear = 2024,
            description = "Açıklama",
            academicAdvisor = "Dr. Y",
            contactInfo = "y@universite.example"
        });
        Assert.Equal(HttpStatusCode.Forbidden, createResp.StatusCode);

        var deactivateResp = await presAClient.PostAsJsonAsync($"/api/admin/communities/{s.CommunityAId}/deactivate", new
        {
            reason = "Yetkisiz pasifleştirme denemesi."
        });
        Assert.Equal(HttpStatusCode.Forbidden, deactivateResp.StatusCode);
    }

    [Fact]
    public async Task President_CannotApproveEvent_Return403()
    {
        await using var approvalFactory = new ApprovalEnabledApiFactory();
        await approvalFactory.InitializeAsync();

        var s = await SeedScenarioAsync(approvalFactory);

        using var presAClient = approvalFactory.CreateClient();
        await approvalFactory.LoginAsync(presAClient, s.PresAEmail, s.PresAPass);

        var now = approvalFactory.Clock.GetUtcNow().UtcDateTime;
        var createResp = await presAClient.PostAsJsonAsync($"/api/president/communities/{s.CommunityAId}/events", new
        {
            name = "Onay Bekleyen Etkinlik",
            description = "Açıklama",
            location = "Amfi 1",
            startTime = now.AddDays(3),
            endTime = now.AddDays(3).AddHours(2)
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        using var doc = JsonDocument.Parse(await createResp.Content.ReadAsStringAsync());
        var eventId = doc.RootElement.GetProperty("id").GetInt32();

        var approveResp = await presAClient.PostAsync($"/api/admin/events/{eventId}/approve", null);
        Assert.Equal(HttpStatusCode.Forbidden, approveResp.StatusCode);
    }

    [Fact]
    public async Task FormerPresident_AfterRemoval_Return403()
    {
        var s = await SeedScenarioAsync(factory);

        using var presAClient = factory.CreateClient();
        await factory.LoginAsync(presAClient, s.PresAEmail, s.PresAPass);

        // Görevdeyken erişebilir
        var beforeResp = await presAClient.GetAsync($"/api/president/communities/{s.CommunityAId}/members");
        Assert.Equal(HttpStatusCode.OK, beforeResp.StatusCode);

        // Süper Admin başkanlığı sonlandırır
        using var adminClient = factory.CreateClient();
        await factory.LoginAsync(adminClient, s.AdminEmail, s.AdminPass);

        var removeResp = await adminClient.PostAsJsonAsync($"/api/admin/communities/{s.CommunityAId}/president/remove", new
        {
            reason = "Görev süresi sona erdi."
        });
        Assert.Equal(HttpStatusCode.OK, removeResp.StatusCode);

        // Eski cookie ile anında erişim reddedilir (BR-09 aktif atama kontrolü)
        var afterImmediateResp = await presAClient.GetAsync($"/api/president/communities/{s.CommunityAId}/members");
        Assert.Equal(HttpStatusCode.Forbidden, afterImmediateResp.StatusCode);

        // Yeniden giriş yapsa bile rolü kalktığı için 403 alır
        using var reloginClient = factory.CreateClient();
        await factory.LoginAsync(reloginClient, s.PresAEmail, s.PresAPass);
        var afterReloginResp = await reloginClient.GetAsync($"/api/president/communities/{s.CommunityAId}/members");
        Assert.Equal(HttpStatusCode.Forbidden, afterReloginResp.StatusCode);
    }

    [Fact]
    public async Task StudentA_CannotSeeStudentB_Applications()
    {
        var s = await SeedScenarioAsync(factory);

        using var studentAClient = factory.CreateClient();
        await factory.LoginAsync(studentAClient, s.StudentAEmail, s.StudentAPass);

        using var studentBClient = factory.CreateClient();
        await factory.LoginAsync(studentBClient, s.StudentBEmail, s.StudentBPass);

        // Student B Topluluk A'ya başvurur
        var applyB = await studentBClient.PostAsync($"/api/communities/{s.CommunityAId}/applications", null);
        Assert.Equal(HttpStatusCode.Created, applyB.StatusCode);
        using var applyBDoc = JsonDocument.Parse(await applyB.Content.ReadAsStringAsync());
        var appBId = applyBDoc.RootElement.GetProperty("id").GetInt32();

        // Student A Topluluk B'ye başvurur
        var applyA = await studentAClient.PostAsync($"/api/communities/{s.CommunityBId}/applications", null);
        Assert.Equal(HttpStatusCode.Created, applyA.StatusCode);
        using var applyADoc = JsonDocument.Parse(await applyA.Content.ReadAsStringAsync());
        var appAId = applyADoc.RootElement.GetProperty("id").GetInt32();

        // Student A yalnızca kendi başvurusunu görür
        var myAppsResp = await studentAClient.GetAsync("/api/me/applications");
        Assert.Equal(HttpStatusCode.OK, myAppsResp.StatusCode);
        using var myAppsDoc = JsonDocument.Parse(await myAppsResp.Content.ReadAsStringAsync());
        var ids = myAppsDoc.RootElement.EnumerateArray().Select(e => e.GetProperty("id").GetInt32()).ToList();

        Assert.Contains(appAId, ids);
        Assert.DoesNotContain(appBId, ids);
    }
}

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

public class EventApprovalEndpointsTests
{
    private static string GeneratePassword() =>
        "Tst!" + Guid.NewGuid().ToString("N")[..10] + "a1A";

    private static async Task<(string AdminEmail, string AdminPass, string PresEmail, string PresPass, string StudentEmail, string StudentPass, int CommunityId)>
        SeedScenarioAsync(ApiFactory targetFactory)
    {
        var adminPass = GeneratePassword();
        var presPass = GeneratePassword();
        var studentPass = GeneratePassword();
        var adminEmail = $"adm-{Guid.NewGuid():N}@universite.example";
        var presEmail = $"pres-{Guid.NewGuid():N}@universite.example";
        var studentEmail = $"std-{Guid.NewGuid():N}@universite.example";
        var communityId = 0;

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

            var admin = new AppUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true,
                FullName = "Etkinlik Admin",
                AccountStatus = AccountStatus.Active,
                CreatedAt = now
            };
            Assert.True((await userManager.CreateAsync(admin, adminPass)).Succeeded);
            await userManager.AddToRoleAsync(admin, AppRoles.SuperAdmin);

            var president = new AppUser
            {
                UserName = presEmail,
                Email = presEmail,
                EmailConfirmed = true,
                FullName = "Etkinlik Başkanı",
                StudentNumber = $"2026{Random.Shared.Next(100000, 999999)}",
                DepartmentId = deptId,
                AccountStatus = AccountStatus.Active,
                CreatedAt = now
            };
            Assert.True((await userManager.CreateAsync(president, presPass)).Succeeded);
            await userManager.AddToRoleAsync(president, AppRoles.Student);
            await userManager.AddToRoleAsync(president, AppRoles.CommunityPresident);

            var student = new AppUser
            {
                UserName = studentEmail,
                Email = studentEmail,
                EmailConfirmed = true,
                FullName = "Etkinlik Öğrencisi",
                StudentNumber = $"2026{Random.Shared.Next(100000, 999999)}",
                DepartmentId = deptId,
                AccountStatus = AccountStatus.Active,
                CreatedAt = now
            };
            Assert.True((await userManager.CreateAsync(student, studentPass)).Succeeded);
            await userManager.AddToRoleAsync(student, AppRoles.Student);

            var communityName = $"Yazılım {Guid.NewGuid():N}"[..24];
            var community = new Community
            {
                Name = communityName,
                NormalizedName = CommunityNameNormalizer.Normalize(communityName),
                FoundedYear = 2020,
                Description = "Yazılım geliştirme topluluğu.",
                AcademicAdvisor = "Dr. Danışman",
                ContactInfo = "yazilim@universite.example",
                Status = CommunityStatus.Active,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Communities.Add(community);
            await db.SaveChangesAsync();
            communityId = community.Id;

            var assignment = new PresidentAssignment
            {
                UserId = president.Id,
                CommunityId = communityId,
                AssignedById = admin.Id,
                StartDate = now,
                Status = AssignmentStatus.Active
            };
            db.PresidentAssignments.Add(assignment);
            await db.SaveChangesAsync();

            db.Memberships.Add(new Membership
            {
                UserId = president.Id,
                CommunityId = communityId,
                AcademicTermId = termId.Value,
                StartDate = now,
                Status = MembershipStatus.Active,
                SourcePresidentAssignmentId = assignment.Id
            });
            await db.SaveChangesAsync();
        });

        return (adminEmail, adminPass, presEmail, presPass, studentEmail, studentPass, communityId);
    }

    [Fact]
    public async Task ApprovalEnabled_PendingHiddenUntilAdminApproves_PresidentGets403OnAdminApprove()
    {
        await using var approvalFactory = new ApprovalEnabledApiFactory();
        await approvalFactory.InitializeAsync();

        var (adminEmail, adminPass, presEmail, presPass, studentEmail, studentPass, communityId) =
            await SeedScenarioAsync(approvalFactory);

        using var presClient = approvalFactory.CreateClient();
        await approvalFactory.LoginAsync(presClient, presEmail, presPass);

        var now = approvalFactory.Clock.GetUtcNow().UtcDateTime;
        var createResp = await presClient.PostAsJsonAsync(
            $"/api/president/communities/{communityId}/events",
            new
            {
                name = "Onaylı Çalıştay",
                description = "Uygulamalı atölye.",
                location = "Lab 2",
                startTime = now.AddDays(3),
                endTime = now.AddDays(3).AddHours(2)
            });

        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        using var createDoc = JsonDocument.Parse(await createResp.Content.ReadAsStringAsync());
        var eventId = createDoc.RootElement.GetProperty("id").GetInt32();
        Assert.Equal("PendingApproval", createDoc.RootElement.GetProperty("status").GetString());

        // Öğrenci henüz görmez
        using var studentClient = approvalFactory.CreateClient();
        await approvalFactory.LoginAsync(studentClient, studentEmail, studentPass);

        var eventsBeforeResp = await studentClient.GetAsync("/api/events");
        Assert.Equal(HttpStatusCode.OK, eventsBeforeResp.StatusCode);
        using var eventsBeforeDoc = JsonDocument.Parse(await eventsBeforeResp.Content.ReadAsStringAsync());
        Assert.DoesNotContain(
            eventsBeforeDoc.RootElement.EnumerateArray(),
            e => e.GetProperty("id").GetInt32() == eventId);

        // Başkanın admin onay uç noktasına erişimi 403
        var presidentApproveResp = await presClient.PostAsync($"/api/admin/events/{eventId}/approve", null);
        Assert.Equal(HttpStatusCode.Forbidden, presidentApproveResp.StatusCode);

        // Admin dashboard'da pendingEventApprovals >= 1, ardından onaylar
        using var adminClient = approvalFactory.CreateClient();
        await approvalFactory.LoginAsync(adminClient, adminEmail, adminPass);

        var dashResp = await adminClient.GetAsync("/api/admin/dashboard");
        Assert.Equal(HttpStatusCode.OK, dashResp.StatusCode);
        using var dashDoc = JsonDocument.Parse(await dashResp.Content.ReadAsStringAsync());
        Assert.Equal(1, dashDoc.RootElement.GetProperty("pendingEventApprovals").GetInt32());

        var approveResp = await adminClient.PostAsync($"/api/admin/events/{eventId}/approve", null);
        Assert.Equal(HttpStatusCode.OK, approveResp.StatusCode);
        using var approveDoc = JsonDocument.Parse(await approveResp.Content.ReadAsStringAsync());
        Assert.Equal("Published", approveDoc.RootElement.GetProperty("status").GetString());

        // Onay sonrası öğrenci görür
        var eventsAfterResp = await studentClient.GetAsync("/api/events");
        Assert.Equal(HttpStatusCode.OK, eventsAfterResp.StatusCode);
        using var eventsAfterDoc = JsonDocument.Parse(await eventsAfterResp.Content.ReadAsStringAsync());
        Assert.Contains(
            eventsAfterDoc.RootElement.EnumerateArray(),
            e => e.GetProperty("id").GetInt32() == eventId);
    }
}

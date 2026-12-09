using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudentCommunity.Business.Common;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;
using StudentCommunity.WebAPI.Tests.Infrastructure;

namespace StudentCommunity.WebAPI.Tests;

public class ApplicationEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string GeneratePassword() =>
        "Tst!" + Guid.NewGuid().ToString("N")[..10] + "a1A";

    [Fact]
    public async Task StudentApplies_PresidentListsAndApproves_StudentSeesMembership()
    {
        var studentPassword = GeneratePassword();
        var presidentPassword = GeneratePassword();
        var studentEmail = $"std-{Guid.NewGuid():N}@universite.example";
        var presidentEmail = $"pres-{Guid.NewGuid():N}@universite.example";
        var studentNo = $"2026{Random.Shared.Next(100000, 999999)}";
        var presidentNo = $"2026{Random.Shared.Next(100000, 999999)}";
        var communityId = 0;

        await factory.SeedAsync(async sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var userManager = sp.GetRequiredService<UserManager<AppUser>>();
            var now = factory.Clock.GetUtcNow().UtcDateTime;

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
                UserName = $"adm-{Guid.NewGuid():N}@universite.example",
                Email = $"adm-{Guid.NewGuid():N}@universite.example",
                EmailConfirmed = true,
                FullName = "Admin",
                AccountStatus = AccountStatus.Active,
                CreatedAt = now
            };
            await userManager.CreateAsync(admin, GeneratePassword());
            await userManager.AddToRoleAsync(admin, AppRoles.SuperAdmin);

            var student = new AppUser
            {
                UserName = studentEmail,
                Email = studentEmail,
                EmailConfirmed = true,
                FullName = "Başvuran Öğrenci",
                StudentNumber = studentNo,
                DepartmentId = deptId,
                AccountStatus = AccountStatus.Active,
                CreatedAt = now
            };
            Assert.True((await userManager.CreateAsync(student, studentPassword)).Succeeded);
            await userManager.AddToRoleAsync(student, AppRoles.Student);

            var president = new AppUser
            {
                UserName = presidentEmail,
                Email = presidentEmail,
                EmailConfirmed = true,
                FullName = "Topluluk Başkanı",
                StudentNumber = presidentNo,
                DepartmentId = deptId,
                AccountStatus = AccountStatus.Active,
                CreatedAt = now
            };
            Assert.True((await userManager.CreateAsync(president, presidentPassword)).Succeeded);
            await userManager.AddToRoleAsync(president, AppRoles.Student);
            await userManager.AddToRoleAsync(president, AppRoles.CommunityPresident);

            var communityName = $"Robotik {Guid.NewGuid():N}"[..24];
            var community = new Community
            {
                Name = communityName,
                NormalizedName = CommunityNameNormalizer.Normalize(communityName),
                FoundedYear = 2021,
                Description = "Robotik çalışmaları.",
                AcademicAdvisor = "Dr. Danışman",
                ContactInfo = "robotik@universite.example",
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

        using var studentClient = factory.CreateClient();
        await factory.LoginAsync(studentClient, studentEmail, studentPassword);

        // 1. Öğrenci başvurur (201)
        var applyResp = await studentClient.PostAsync($"/api/communities/{communityId}/applications", null);
        Assert.Equal(HttpStatusCode.Created, applyResp.StatusCode);
        using var applyDoc = JsonDocument.Parse(await applyResp.Content.ReadAsStringAsync());
        var applicationId = applyDoc.RootElement.GetProperty("id").GetInt32();
        Assert.Equal("Pending", applyDoc.RootElement.GetProperty("status").GetString());

        // 2. Başkan listeler (200) ve onaylar (200)
        using var presidentClient = factory.CreateClient();
        await factory.LoginAsync(presidentClient, presidentEmail, presidentPassword);

        var listResp = await presidentClient.GetAsync($"/api/president/communities/{communityId}/applications");
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        using var listDoc = JsonDocument.Parse(await listResp.Content.ReadAsStringAsync());
        Assert.Contains(
            listDoc.RootElement.EnumerateArray(),
            e => e.GetProperty("id").GetInt32() == applicationId);

        var approveResp = await presidentClient.PostAsync(
            $"/api/president/communities/{communityId}/applications/{applicationId}/approve",
            null);
        Assert.Equal(HttpStatusCode.OK, approveResp.StatusCode);

        // 3. Öğrenci topluluk detayında aktif üyeliğini (currentUserStatus == "Member") görür
        var detailResp = await studentClient.GetAsync($"/api/communities/{communityId}");
        Assert.Equal(HttpStatusCode.OK, detailResp.StatusCode);
        using var detailDoc = JsonDocument.Parse(await detailResp.Content.ReadAsStringAsync());
        Assert.Equal("Member", detailDoc.RootElement.GetProperty("currentUserStatus").GetString());
    }

    [Fact]
    public async Task OtherCommunityPresident_Returns403_And_RejectWithoutReason_Returns400TurkishMessage()
    {
        var presidentAPassword = GeneratePassword();
        var presidentBPassword = GeneratePassword();
        var presidentAEmail = $"presA-{Guid.NewGuid():N}@universite.example";
        var presidentBEmail = $"presB-{Guid.NewGuid():N}@universite.example";
        var communityAId = 0;
        var communityBId = 0;
        var appAId = 0;

        await factory.SeedAsync(async sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var userManager = sp.GetRequiredService<UserManager<AppUser>>();
            var now = factory.Clock.GetUtcNow().UtcDateTime;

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
                UserName = $"adm2-{Guid.NewGuid():N}@universite.example",
                Email = $"adm2-{Guid.NewGuid():N}@universite.example",
                EmailConfirmed = true,
                FullName = "Admin 2",
                AccountStatus = AccountStatus.Active,
                CreatedAt = now
            };
            await userManager.CreateAsync(admin, GeneratePassword());
            await userManager.AddToRoleAsync(admin, AppRoles.SuperAdmin);

            var presA = new AppUser
            {
                UserName = presidentAEmail,
                Email = presidentAEmail,
                EmailConfirmed = true,
                FullName = "Başkan A",
                StudentNumber = $"2026{Random.Shared.Next(100000, 999999)}",
                DepartmentId = deptId,
                AccountStatus = AccountStatus.Active,
                CreatedAt = now
            };
            Assert.True((await userManager.CreateAsync(presA, presidentAPassword)).Succeeded);
            await userManager.AddToRoleAsync(presA, AppRoles.Student);
            await userManager.AddToRoleAsync(presA, AppRoles.CommunityPresident);

            var presB = new AppUser
            {
                UserName = presidentBEmail,
                Email = presidentBEmail,
                EmailConfirmed = true,
                FullName = "Başkan B",
                StudentNumber = $"2026{Random.Shared.Next(100000, 999999)}",
                DepartmentId = deptId,
                AccountStatus = AccountStatus.Active,
                CreatedAt = now
            };
            Assert.True((await userManager.CreateAsync(presB, presidentBPassword)).Succeeded);
            await userManager.AddToRoleAsync(presB, AppRoles.Student);
            await userManager.AddToRoleAsync(presB, AppRoles.CommunityPresident);

            var applicant = new AppUser
            {
                UserName = $"app-{Guid.NewGuid():N}@universite.example",
                Email = $"app-{Guid.NewGuid():N}@universite.example",
                EmailConfirmed = true,
                FullName = "Öğrenci",
                StudentNumber = $"2026{Random.Shared.Next(100000, 999999)}",
                DepartmentId = deptId,
                AccountStatus = AccountStatus.Active,
                CreatedAt = now
            };
            Assert.True((await userManager.CreateAsync(applicant, GeneratePassword())).Succeeded);
            await userManager.AddToRoleAsync(applicant, AppRoles.Student);

            var nameA = $"Topluluk A {Guid.NewGuid():N}"[..24];
            var nameB = $"Topluluk B {Guid.NewGuid():N}"[..24];
            var communityA = new Community
            {
                Name = nameA,
                NormalizedName = CommunityNameNormalizer.Normalize(nameA),
                FoundedYear = 2020,
                Description = "Açıklama A",
                AcademicAdvisor = "Dr. A",
                ContactInfo = "a@universite.example",
                Status = CommunityStatus.Active,
                CreatedAt = now,
                UpdatedAt = now
            };
            var communityB = new Community
            {
                Name = nameB,
                NormalizedName = CommunityNameNormalizer.Normalize(nameB),
                FoundedYear = 2020,
                Description = "Açıklama B",
                AcademicAdvisor = "Dr. B",
                ContactInfo = "b@universite.example",
                Status = CommunityStatus.Active,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.Communities.AddRange(communityA, communityB);
            await db.SaveChangesAsync();
            communityAId = communityA.Id;
            communityBId = communityB.Id;

            var assignA = new PresidentAssignment
            {
                UserId = presA.Id,
                CommunityId = communityAId,
                AssignedById = admin.Id,
                StartDate = now,
                Status = AssignmentStatus.Active
            };
            var assignB = new PresidentAssignment
            {
                UserId = presB.Id,
                CommunityId = communityBId,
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
                    CommunityId = communityAId,
                    AcademicTermId = termId.Value,
                    StartDate = now,
                    Status = MembershipStatus.Active,
                    SourcePresidentAssignmentId = assignA.Id
                },
                new Membership
                {
                    UserId = presB.Id,
                    CommunityId = communityBId,
                    AcademicTermId = termId.Value,
                    StartDate = now,
                    Status = MembershipStatus.Active,
                    SourcePresidentAssignmentId = assignB.Id
                });

            var app = new MembershipApplication
            {
                ApplicantId = applicant.Id,
                CommunityId = communityAId,
                AppliedAt = now,
                Status = ApplicationStatus.Pending
            };
            db.MembershipApplications.Add(app);
            await db.SaveChangesAsync();
            appAId = app.Id;
        });

        // Başka topluluk başkanı → 403
        using var clientB = factory.CreateClient();
        await factory.LoginAsync(clientB, presidentBEmail, presidentBPassword);
        var forbiddenResp = await clientB.GetAsync($"/api/president/communities/{communityAId}/applications");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResp.StatusCode);

        // Gerekçesiz ret → 400 Türkçe mesaj
        using var clientA = factory.CreateClient();
        await factory.LoginAsync(clientA, presidentAEmail, presidentAPassword);
        var rejectResp = await clientA.PostAsJsonAsync(
            $"/api/president/communities/{communityAId}/applications/{appAId}/reject",
            new { reason = "   " });
        Assert.Equal(HttpStatusCode.BadRequest, rejectResp.StatusCode);

        using var errDoc = JsonDocument.Parse(await rejectResp.Content.ReadAsStringAsync());
        Assert.Equal(ErrorCodes.RejectionReasonRequired, errDoc.RootElement.GetProperty("code").GetString());
        Assert.Equal(ErrorMessages.RejectionReasonRequired, errDoc.RootElement.GetProperty("message").GetString());
    }
}

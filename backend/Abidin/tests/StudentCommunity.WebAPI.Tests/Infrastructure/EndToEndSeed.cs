using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.WebAPI.Tests.Infrastructure;

public sealed record BaseActors(
    string AdminEmail,
    string AdminPass,
    int CandidateUserId,
    string CandidateEmail,
    string CandidatePass,
    string StudentEmail,
    string StudentPass);

public static class EndToEndSeed
{
    public static string GeneratePassword() =>
        "Tst!" + Guid.NewGuid().ToString("N")[..10] + "a1A";

    public static async Task<BaseActors> SeedBaseActorsAsync(ApiFactory targetFactory)
    {
        var adminPass = GeneratePassword();
        var candPass = GeneratePassword();
        var studentPass = GeneratePassword();

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var adminEmail = $"e2e-adm-{suffix}@universite.example";
        var candEmail = $"e2e-cand-{suffix}@universite.example";
        var studentEmail = $"e2e-std-{suffix}@universite.example";
        var candidateUserId = 0;

        await targetFactory.SeedAsync(async sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var userManager = sp.GetRequiredService<UserManager<AppUser>>();
            var now = targetFactory.Clock.GetUtcNow().UtcDateTime;

            var faculty = new Faculty { Name = "Mühendislik Fakültesi" };
            var department = new Department { Name = "Bilgisayar Mühendisliği", Faculty = faculty };
            db.Faculties.Add(faculty);
            db.Departments.Add(department);

            var term = new AcademicTerm
            {
                Name = "2026-2027 Güz",
                StartDate = new DateOnly(2026, 9, 14),
                EndDate = new DateOnly(2027, 1, 31)
            };
            db.AcademicTerms.Add(term);
            await db.SaveChangesAsync();

            var admin = new AppUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true,
                FullName = "E2E Admin",
                AccountStatus = AccountStatus.Active,
                CreatedAt = now
            };
            Assert.True((await userManager.CreateAsync(admin, adminPass)).Succeeded);
            Assert.True((await userManager.AddToRoleAsync(admin, AppRoles.SuperAdmin)).Succeeded);

            var candidate = new AppUser
            {
                UserName = candEmail,
                Email = candEmail,
                EmailConfirmed = true,
                FullName = "E2E Başkan Adayı",
                StudentNumber = $"2026{Random.Shared.Next(100000, 999999)}",
                DepartmentId = department.Id,
                AccountStatus = AccountStatus.Active,
                CreatedAt = now
            };
            Assert.True((await userManager.CreateAsync(candidate, candPass)).Succeeded);
            Assert.True((await userManager.AddToRoleAsync(candidate, AppRoles.Student)).Succeeded);
            candidateUserId = candidate.Id;

            var student = new AppUser
            {
                UserName = studentEmail,
                Email = studentEmail,
                EmailConfirmed = true,
                FullName = "E2E Öğrenci",
                StudentNumber = $"2026{Random.Shared.Next(100000, 999999)}",
                DepartmentId = department.Id,
                AccountStatus = AccountStatus.Active,
                CreatedAt = now
            };
            Assert.True((await userManager.CreateAsync(student, studentPass)).Succeeded);
            Assert.True((await userManager.AddToRoleAsync(student, AppRoles.Student)).Succeeded);
        });

        return new BaseActors(adminEmail, adminPass, candidateUserId, candEmail, candPass, studentEmail, studentPass);
    }
}

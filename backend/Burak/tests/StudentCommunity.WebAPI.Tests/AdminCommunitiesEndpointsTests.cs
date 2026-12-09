using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;
using StudentCommunity.WebAPI.Tests.Infrastructure;

namespace StudentCommunity.WebAPI.Tests;

public class AdminCommunitiesEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string GeneratePassword() =>
        "Tst!" + Guid.NewGuid().ToString("N")[..10] + "a1A";

    [Fact]
    public async Task Student_AdminEndpoints_Return403()
    {
        var studentPassword = GeneratePassword();
        var studentEmail = $"std-{Guid.NewGuid():N}@universite.example";
        var studentNo = $"2026{Random.Shared.Next(100000, 999999)}";

        await factory.SeedAsync(async sp =>
        {
            var userManager = sp.GetRequiredService<UserManager<AppUser>>();
            var student = new AppUser
            {
                UserName = studentEmail,
                Email = studentEmail,
                EmailConfirmed = true,
                FullName = "Test Öğrenci",
                StudentNumber = studentNo,
                AccountStatus = AccountStatus.Active,
                CreatedAt = factory.Clock.GetUtcNow().UtcDateTime
            };
            var res = await userManager.CreateAsync(student, studentPassword);
            Assert.True(res.Succeeded);
            await userManager.AddToRoleAsync(student, AppRoles.Student);
        });

        using var client = factory.CreateClient();
        await factory.LoginAsync(client, studentEmail, studentPassword);

        var listResp = await client.GetAsync("/api/admin/communities");
        Assert.Equal(HttpStatusCode.Forbidden, listResp.StatusCode);

        var dashResp = await client.GetAsync("/api/admin/dashboard");
        Assert.Equal(HttpStatusCode.Forbidden, dashResp.StatusCode);

        var createResp = await client.PostAsJsonAsync("/api/admin/communities", new
        {
            name = "Yetkisiz Topluluk",
            foundedYear = 2022,
            description = "Açıklama",
            academicAdvisor = "Danışman",
            contactInfo = "test@universite.example"
        });
        Assert.Equal(HttpStatusCode.Forbidden, createResp.StatusCode);
    }
}

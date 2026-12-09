using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;
using StudentCommunity.WebAPI.Tests.Infrastructure;

namespace StudentCommunity.WebAPI.Tests;

public class AdminCommunityLifecycleEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string GeneratePassword() =>
        "Tst!" + Guid.NewGuid().ToString("N")[..10] + "a1A";

    [Fact]
    public async Task Admin_CreateListDeactivateActivate_HappyPath()
    {
        var adminPassword = GeneratePassword();
        var adminEmail = $"admin-{Guid.NewGuid():N}@universite.example";

        await factory.SeedAsync(async sp =>
        {
            var userManager = sp.GetRequiredService<UserManager<AppUser>>();
            var admin = new AppUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true,
                FullName = "Test Süper Admin",
                AccountStatus = AccountStatus.Active,
                CreatedAt = factory.Clock.GetUtcNow().UtcDateTime
            };
            var res = await userManager.CreateAsync(admin, adminPassword);
            Assert.True(res.Succeeded);
            await userManager.AddToRoleAsync(admin, AppRoles.SuperAdmin);
        });

        using var client = factory.CreateClient();
        await factory.LoginAsync(client, adminEmail, adminPassword);

        var uniqueName = $"Yapay Zeka {Guid.NewGuid():N}"[..30];

        // 1. Oluştur (201)
        var createResp = await client.PostAsJsonAsync("/api/admin/communities", new
        {
            name = uniqueName,
            foundedYear = 2022,
            description = "Yapay zeka ve veri bilimi çalışmaları.",
            academicAdvisor = "Dr. Öğr. Üyesi Test Danışman",
            contactInfo = "ai@universite.example"
        });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        using var createdDoc = JsonDocument.Parse(await createResp.Content.ReadAsStringAsync());
        var communityId = createdDoc.RootElement.GetProperty("id").GetInt32();
        Assert.Equal("Active", createdDoc.RootElement.GetProperty("status").GetString());

        // 2. Listele (200)
        var listResp = await client.GetAsync("/api/admin/communities");
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        using var listDoc = JsonDocument.Parse(await listResp.Content.ReadAsStringAsync());
        Assert.Contains(
            listDoc.RootElement.GetProperty("items").EnumerateArray(),
            e => e.GetProperty("id").GetInt32() == communityId);

        // 3. Pasife al (200)
        var deactivateResp = await client.PostAsJsonAsync(
            $"/api/admin/communities/{communityId}/deactivate",
            new { reason = "Test pasife alma gerekçesi" });
        Assert.Equal(HttpStatusCode.OK, deactivateResp.StatusCode);
        using var deactivatedDoc = JsonDocument.Parse(await deactivateResp.Content.ReadAsStringAsync());
        Assert.Equal("Passive", deactivatedDoc.RootElement.GetProperty("status").GetString());

        // Pasif topluluk öğrenci detayında 404 COMMUNITY_NOT_ACTIVE döner
        var passiveDetailResp = await client.GetAsync($"/api/communities/{communityId}");
        Assert.Equal(HttpStatusCode.NotFound, passiveDetailResp.StatusCode);
        using var passiveErr = JsonDocument.Parse(await passiveDetailResp.Content.ReadAsStringAsync());
        Assert.Equal(ErrorCodes.CommunityNotActive, passiveErr.RootElement.GetProperty("code").GetString());

        // 4. Aktifleştir (200)
        var activateResp = await client.PostAsync($"/api/admin/communities/{communityId}/activate", null);
        Assert.Equal(HttpStatusCode.OK, activateResp.StatusCode);
        using var activatedDoc = JsonDocument.Parse(await activateResp.Content.ReadAsStringAsync());
        Assert.Equal("Active", activatedDoc.RootElement.GetProperty("status").GetString());

        // Aktif topluluk öğrenci görünümünde tekrar görünür
        var activeDetailResp = await client.GetAsync($"/api/communities/{communityId}");
        Assert.Equal(HttpStatusCode.OK, activeDetailResp.StatusCode);
    }
}

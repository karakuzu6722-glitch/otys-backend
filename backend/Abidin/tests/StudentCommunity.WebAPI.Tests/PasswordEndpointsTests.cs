using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;
using StudentCommunity.WebAPI.Tests.Infrastructure;

namespace StudentCommunity.WebAPI.Tests;

public class PasswordEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static string GeneratePassword() =>
        "Tst!" + Guid.NewGuid().ToString("N")[..10] + "a1A";

    [Fact]
    public async Task ChangePassword_ThenLoginWithNewPassword_Works()
    {
        var oldPassword = GeneratePassword();
        var newPassword = GeneratePassword();
        var email = $"chgpwd-{Guid.NewGuid():N}@universite.example";

        await factory.SeedAsync(async sp =>
        {
            var userManager = sp.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = "Parola Değişim Öğrenci",
                AccountStatus = AccountStatus.Active,
                CreatedAt = factory.Clock.GetUtcNow().UtcDateTime
            };
            var res = await userManager.CreateAsync(user, oldPassword);
            Assert.True(res.Succeeded);
            await userManager.AddToRoleAsync(user, AppRoles.Student);
        });

        using var client = factory.CreateClient();
        await factory.LoginAsync(client, email, oldPassword);

        var changeResponse = await client.PostAsJsonAsync("/api/auth/change-password", new
        {
            currentPassword = oldPassword,
            newPassword,
            confirmNewPassword = newPassword
        });
        Assert.Equal(HttpStatusCode.NoContent, changeResponse.StatusCode);

        // Mevcut oturum RefreshSignInAsync ile geçerli kalır
        var meStillValid = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, meStillValid.StatusCode);

        // Yeni istemcide eski parola çalışmaz, yeni parola çalışır
        using var freshClient = factory.CreateClient();
        var oldLogin = await freshClient.PostAsJsonAsync("/api/auth/login", new
        {
            identifier = email,
            password = oldPassword
        });
        Assert.Equal(HttpStatusCode.Unauthorized, oldLogin.StatusCode);

        var newLogin = await freshClient.PostAsJsonAsync("/api/auth/login", new
        {
            identifier = email,
            password = newPassword
        });
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
    }
}

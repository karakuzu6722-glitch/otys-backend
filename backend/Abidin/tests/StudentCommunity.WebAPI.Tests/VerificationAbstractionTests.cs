using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StudentCommunity.Business.Services;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;
using StudentCommunity.WebAPI.Tests.Infrastructure;

namespace StudentCommunity.WebAPI.Tests;

public class VerificationAbstractionTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Login_WithFakeExternalVerificationService_Works()
    {
        var email = $"ext-{Guid.NewGuid():N}@universite.example";
        var password = "Tst!" + Guid.NewGuid().ToString("N")[..10] + "a1A";
        var externalPassword = "Ext!" + Guid.NewGuid().ToString("N")[..10] + "a1A";
        int seededUserId = 0;

        await factory.SeedAsync(async sp =>
        {
            var userManager = sp.GetRequiredService<UserManager<AppUser>>();
            var user = new AppUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = "Harici Doğrulama Öğrenci",
                StudentNumber = $"2026{Random.Shared.Next(100000, 999999)}",
                AccountStatus = AccountStatus.Active,
                CreatedAt = factory.Clock.GetUtcNow().UtcDateTime
            };
            var res = await userManager.CreateAsync(user, password);
            Assert.True(res.Succeeded);
            await userManager.AddToRoleAsync(user, AppRoles.Student);
            seededUserId = user.Id;
        });

        using var customFactory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IStudentVerificationService>();
                services.AddScoped<IStudentVerificationService>(_ =>
                    new FakeExternalVerificationService(seededUserId, externalPassword));
            });
        });

        using var client = customFactory.CreateClient();
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            identifier = "dis-sistem-kimlik",
            password = externalPassword,
            kvkkAccepted = true,
            kvkkVersion = "1.0"
        });

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        using var doc = JsonDocument.Parse(await loginResponse.Content.ReadAsStringAsync());
        Assert.Equal("Succeeded", doc.RootElement.GetProperty("status").GetString());
        Assert.Equal(seededUserId, doc.RootElement.GetProperty("user").GetProperty("id").GetInt32());

        var meResponse = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
    }

    private sealed class FakeExternalVerificationService(int userId, string expectedPassword) : IStudentVerificationService
    {
        public Task<CredentialVerificationResult> VerifyAsync(
            string identifier,
            string password,
            CancellationToken ct = default)
        {
            var ok = identifier == "dis-sistem-kimlik" && password == expectedPassword;
            return Task.FromResult(ok
                ? new CredentialVerificationResult(true, userId, null)
                : new CredentialVerificationResult(false, null, CredentialFailureReason.InvalidCredentials));
        }
    }
}

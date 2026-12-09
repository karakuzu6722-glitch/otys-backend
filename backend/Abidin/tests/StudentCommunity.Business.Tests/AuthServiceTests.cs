using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using StudentCommunity.Business.Dtos.Auth;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Options;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities;

namespace StudentCommunity.Business.Tests;

public class AuthServiceTests
{
    [Fact]
    public async Task Login_FirstTime_RequiresKvkkConsent_AndDoesNotSucceed()
    {
        await using var host = await TestHost.CreateAsync();
        var password = TestData.GeneratePassword();
        var student = await host.CreateStudentAsync(password: password);

        var auth = host.Get<IAuthService>();
        var result = await auth.LoginAsync(new LoginRequest(student.Email, password));

        Assert.Equal(LoginStatus.KvkkConsentRequired, result.Status);
        Assert.Null(result.UserId);
        Assert.Null(result.User);
        Assert.NotNull(result.Kvkk);
        Assert.Equal("1.0", result.Kvkk.Version);
        Assert.False(string.IsNullOrWhiteSpace(result.Kvkk.Text));
    }

    [Fact]
    public async Task Login_WithKvkkAccepted_RecordsConsentTimeAndVersion()
    {
        await using var host = await TestHost.CreateAsync();
        var password = TestData.GeneratePassword();
        var student = await host.CreateStudentAsync(password: password);

        var auth = host.Get<IAuthService>();
        var result = await auth.LoginAsync(new LoginRequest(
            student.Email,
            password,
            KvkkAccepted: true,
            KvkkVersion: "1.0"));

        Assert.Equal(LoginStatus.Succeeded, result.Status);
        Assert.Equal(student.Id, result.UserId);
        Assert.NotNull(result.User);
        Assert.Null(result.Kvkk);

        var updated = await host.Db.Users.FindAsync(student.Id);
        Assert.NotNull(updated);
        Assert.Equal(host.Clock.GetUtcNow().UtcDateTime, updated.KvkkConsentAt);
        Assert.Equal("1.0", updated.KvkkTextVersion);
    }

    [Fact]
    public async Task Login_WithStudentNumber_AfterConsent_Succeeds()
    {
        await using var host = await TestHost.CreateAsync();
        var password = TestData.GeneratePassword();
        var student = await host.CreateStudentAsync(password: password);
        var auth = host.Get<IAuthService>();

        await auth.LoginAsync(new LoginRequest(student.Email, password, true, "1.0"));

        var result = await auth.LoginAsync(new LoginRequest(student.StudentNumber, password));

        Assert.Equal(LoginStatus.Succeeded, result.Status);
        Assert.Equal(student.Id, result.UserId);
        Assert.Equal(student.StudentNumber, result.User?.StudentNumber);
    }

    [Fact]
    public async Task Login_WithEmail_AfterConsent_Succeeds()
    {
        await using var host = await TestHost.CreateAsync();
        var password = TestData.GeneratePassword();
        var student = await host.CreateStudentAsync(password: password);
        var auth = host.Get<IAuthService>();

        await auth.LoginAsync(new LoginRequest(student.StudentNumber, password, true, "1.0"));

        var result = await auth.LoginAsync(new LoginRequest(student.Email, password));

        Assert.Equal(LoginStatus.Succeeded, result.Status);
        Assert.Equal(student.Id, result.UserId);
        Assert.Equal(student.Email, result.User?.Email);
    }

    [Fact]
    public async Task Login_KvkkVersionChanged_RequiresConsentAgain()
    {
        await using var host = await TestHost.CreateAsync();
        var password = TestData.GeneratePassword();
        var student = await host.CreateStudentAsync(password: password);
        var auth = host.Get<IAuthService>();

        var first = await auth.LoginAsync(new LoginRequest(student.Email, password, true, "1.0"));
        Assert.Equal(LoginStatus.Succeeded, first.Status);

        host.Get<IOptions<KvkkOptions>>().Value.Version = "2.0";

        var second = await auth.LoginAsync(new LoginRequest(student.Email, password));
        Assert.Equal(LoginStatus.KvkkConsentRequired, second.Status);
        Assert.Null(second.UserId);
        Assert.Equal("2.0", second.Kvkk?.Version);
    }

    [Fact]
    public async Task Login_WrongPassword_ThrowsInvalidCredentials()
    {
        await using var host = await TestHost.CreateAsync();
        var student = await host.CreateStudentAsync(password: TestData.GeneratePassword());
        var auth = host.Get<IAuthService>();

        var ex = await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
            auth.LoginAsync(new LoginRequest(student.Email, TestData.GeneratePassword())));

        Assert.Equal(ErrorCodes.InvalidCredentials, ex.Code);
        Assert.Equal(ErrorMessages.InvalidCredentials, ex.Message);
    }

    [Fact]
    public async Task Login_PassiveAccount_ThrowsInvalidCredentials_WithSameMessage()
    {
        await using var host = await TestHost.CreateAsync();
        var password = TestData.GeneratePassword();
        var passiveStudent = await host.CreateStudentAsync(active: false, password: password);
        var activeStudent = await host.CreateStudentAsync(active: true, password: password);
        var auth = host.Get<IAuthService>();

        var passiveEx = await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
            auth.LoginAsync(new LoginRequest(passiveStudent.Email, password)));

        var wrongPassEx = await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
            auth.LoginAsync(new LoginRequest(activeStudent.Email, TestData.GeneratePassword())));

        Assert.Equal(ErrorCodes.InvalidCredentials, passiveEx.Code);
        Assert.Equal(wrongPassEx.Code, passiveEx.Code);
        Assert.Equal(wrongPassEx.Message, passiveEx.Message);
    }

    [Fact]
    public async Task Login_UnknownUser_ThrowsInvalidCredentials()
    {
        await using var host = await TestHost.CreateAsync();
        var auth = host.Get<IAuthService>();

        var ex = await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
            auth.LoginAsync(new LoginRequest("bilinmeyen@universite.example", TestData.GeneratePassword())));

        Assert.Equal(ErrorCodes.InvalidCredentials, ex.Code);
        Assert.Equal(ErrorMessages.InvalidCredentials, ex.Message);
    }

    [Fact]
    public async Task Login_LockedOut_ThrowsInvalidCredentials_WithSameMessage()
    {
        await using var host = await TestHost.CreateAsync();
        var password = TestData.GeneratePassword();
        var student = await host.CreateStudentAsync(password: password);
        var auth = host.Get<IAuthService>();

        for (var i = 0; i < 5; i++)
        {
            await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
                auth.LoginAsync(new LoginRequest(student.Email, TestData.GeneratePassword())));
        }

        Assert.True(await host.Users.IsLockedOutAsync(student));

        var lockedEx = await Assert.ThrowsAsync<AuthenticationFailedException>(() =>
            auth.LoginAsync(new LoginRequest(student.Email, password)));

        Assert.Equal(ErrorCodes.InvalidCredentials, lockedEx.Code);
        Assert.Equal(ErrorMessages.InvalidCredentials, lockedEx.Message);
    }

    [Fact]
    public async Task Login_UsesVerificationAbstraction()
    {
        int? targetUserId = null;

        await using var host = await TestHost.CreateAsync(configureServices: services =>
        {
            services.RemoveAll<IStudentVerificationService>();
            services.AddScoped<IStudentVerificationService>(_ =>
                new FakeVerificationService(() => targetUserId));
        });

        var student = await host.CreateStudentAsync(password: TestData.GeneratePassword());
        targetUserId = student.Id;

        var auth = host.Get<IAuthService>();
        var result = await auth.LoginAsync(new LoginRequest(
            "harici-kimlik",
            "harici-parola",
            KvkkAccepted: true,
            KvkkVersion: "1.0"));

        Assert.Equal(LoginStatus.Succeeded, result.Status);
        Assert.Equal(student.Id, result.UserId);
        Assert.Equal(student.FullName, result.User?.FullName);
    }

    [Fact]
    public async Task GetMe_President_ReturnsManagedCommunity()
    {
        await using var host = await TestHost.CreateAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync("Yazılım Topluluğu");
        await host.MakePresidentAsync(student.Id, community.Id);

        var auth = host.Get<IAuthService>();
        var me = await auth.GetMeAsync(student.Id);

        Assert.Equal(student.Id, me.Id);
        Assert.Contains(AppRoles.Student, me.Roles);
        Assert.Contains(AppRoles.CommunityPresident, me.Roles);
        Assert.NotNull(me.ManagedCommunity);
        Assert.Equal(community.Id, me.ManagedCommunity.Id);
        Assert.Equal("Yazılım Topluluğu", me.ManagedCommunity.Name);
        Assert.Equal("Mühendislik Fakültesi", me.FacultyName);
        Assert.Equal("Bilgisayar Mühendisliği", me.DepartmentName);
    }

    [Fact]
    public void AppUser_HasNoNationalIdField()
    {
        var forbiddenTokens = new[] { "Tc", "Kimlik", "NationalId", "IdentityNumber" };
        var properties = typeof(AppUser).GetProperties();

        foreach (var prop in properties)
        {
            foreach (var token in forbiddenTokens)
            {
                Assert.DoesNotContain(token, prop.Name, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    private sealed class FakeVerificationService(Func<int?> userIdProvider) : IStudentVerificationService
    {
        public Task<CredentialVerificationResult> VerifyAsync(
            string identifier,
            string password,
            CancellationToken ct = default)
        {
            var userId = userIdProvider();
            return Task.FromResult(userId.HasValue
                ? new CredentialVerificationResult(true, userId.Value, null)
                : new CredentialVerificationResult(false, null, CredentialFailureReason.InvalidCredentials));
        }
    }
}

using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;

namespace StudentCommunity.Business.Tests;

public class StudentVerificationServiceTests
{
    [Fact]
    public async Task Verify_WithEmail_Succeeds()
    {
        await using var host = await TestHost.CreateAsync();
        var password = TestData.GeneratePassword();
        var student = await host.CreateStudentAsync(password: password);

        var service = host.Get<IStudentVerificationService>();
        var result = await service.VerifyAsync(student.Email!, password);

        Assert.True(result.Succeeded);
        Assert.Equal(student.Id, result.UserId);
        Assert.Null(result.FailureReason);
    }

    [Fact]
    public async Task Verify_WithStudentNumber_Succeeds()
    {
        await using var host = await TestHost.CreateAsync();
        var password = TestData.GeneratePassword();
        var student = await host.CreateStudentAsync(password: password);

        var service = host.Get<IStudentVerificationService>();
        var result = await service.VerifyAsync(student.StudentNumber!, password);

        Assert.True(result.Succeeded);
        Assert.Equal(student.Id, result.UserId);
        Assert.Null(result.FailureReason);
    }

    [Fact]
    public async Task Verify_PassiveAccount_ReturnsAccountPassive()
    {
        await using var host = await TestHost.CreateAsync();
        var password = TestData.GeneratePassword();
        var student = await host.CreateStudentAsync(active: false, password: password);

        var service = host.Get<IStudentVerificationService>();
        var result = await service.VerifyAsync(student.Email!, password);

        Assert.False(result.Succeeded);
        Assert.Null(result.UserId);
        Assert.Equal(CredentialFailureReason.AccountPassive, result.FailureReason);
    }

    [Fact]
    public async Task Verify_WrongPassword_Fails_AndIncrementsAccessFailedCount()
    {
        await using var host = await TestHost.CreateAsync();
        var student = await host.CreateStudentAsync(password: TestData.GeneratePassword());

        var service = host.Get<IStudentVerificationService>();
        var result = await service.VerifyAsync(student.Email!, TestData.GeneratePassword());

        Assert.False(result.Succeeded);
        Assert.Null(result.UserId);
        Assert.Equal(CredentialFailureReason.InvalidCredentials, result.FailureReason);

        var reloaded = await host.Users.FindByIdAsync(student.Id.ToString());
        Assert.NotNull(reloaded);
        Assert.Equal(1, await host.Users.GetAccessFailedCountAsync(reloaded));
    }
}

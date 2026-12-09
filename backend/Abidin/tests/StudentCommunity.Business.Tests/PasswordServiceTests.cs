using StudentCommunity.Business.Dtos.Auth;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;

namespace StudentCommunity.Business.Tests;

public class PasswordServiceTests
{
    [Fact]
    public async Task ChangePassword_Valid_ChangesHash()
    {
        await using var host = await TestHost.CreateAsync();
        var oldPassword = TestData.GeneratePassword();
        var newPassword = TestData.GeneratePassword();
        var student = await host.CreateStudentAsync(password: oldPassword);
        var originalHash = student.PasswordHash;

        var passwordService = host.Get<IPasswordService>();
        await passwordService.ChangePasswordAsync(student.Id, new ChangePasswordRequest(oldPassword, newPassword, newPassword));

        var reloaded = await host.Users.FindByIdAsync(student.Id.ToString());
        Assert.NotNull(reloaded);
        Assert.NotEqual(originalHash, reloaded.PasswordHash);
        Assert.True(await host.Users.CheckPasswordAsync(reloaded, newPassword));
        Assert.False(await host.Users.CheckPasswordAsync(reloaded, oldPassword));
    }

    [Fact]
    public async Task ChangePassword_WrongCurrent_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var oldPassword = TestData.GeneratePassword();
        var newPassword = TestData.GeneratePassword();
        var student = await host.CreateStudentAsync(password: oldPassword);

        var passwordService = host.Get<IPasswordService>();
        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            passwordService.ChangePasswordAsync(student.Id, new ChangePasswordRequest(
                TestData.GeneratePassword(),
                newPassword,
                newPassword)));

        Assert.Equal(ErrorCodes.CurrentPasswordInvalid, ex.Code);
        Assert.Equal(ErrorMessages.CurrentPasswordInvalid, ex.Message);
    }

    [Fact]
    public async Task ChangePassword_PolicyViolation_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var oldPassword = TestData.GeneratePassword();
        var student = await host.CreateStudentAsync(password: oldPassword);

        var passwordService = host.Get<IPasswordService>();
        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            passwordService.ChangePasswordAsync(student.Id, new ChangePasswordRequest(oldPassword, "zayif", "zayif")));

        Assert.Equal(ErrorCodes.PasswordPolicyViolation, ex.Code);
        Assert.Equal(ErrorMessages.PasswordPolicyViolation, ex.Message);
    }

    [Fact]
    public async Task ChangePassword_ConfirmationMismatch_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var oldPassword = TestData.GeneratePassword();
        var student = await host.CreateStudentAsync(password: oldPassword);

        var passwordService = host.Get<IPasswordService>();
        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            passwordService.ChangePasswordAsync(student.Id, new ChangePasswordRequest(
                oldPassword,
                TestData.GeneratePassword(),
                TestData.GeneratePassword())));

        Assert.Equal(ErrorCodes.PasswordConfirmationMismatch, ex.Code);
        Assert.Equal(ErrorMessages.PasswordConfirmationMismatch, ex.Message);
    }

    [Fact]
    public async Task ChangePassword_SameAsOld_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var oldPassword = TestData.GeneratePassword();
        var student = await host.CreateStudentAsync(password: oldPassword);

        var passwordService = host.Get<IPasswordService>();
        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            passwordService.ChangePasswordAsync(student.Id, new ChangePasswordRequest(oldPassword, oldPassword, oldPassword)));

        Assert.Equal(ErrorCodes.PasswordSameAsOld, ex.Code);
        Assert.Equal(ErrorMessages.PasswordSameAsOld, ex.Message);
    }
}

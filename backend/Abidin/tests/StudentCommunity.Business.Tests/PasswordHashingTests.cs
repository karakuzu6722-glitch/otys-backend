using StudentCommunity.Business.Tests.Infrastructure;

namespace StudentCommunity.Business.Tests;

public class PasswordHashingTests
{
    [Fact]
    public async Task PasswordHash_IsNotPlainText()
    {
        await using var host = await TestHost.CreateAsync();
        var password = TestData.GeneratePassword();
        var student = await host.CreateStudentAsync(password: password);

        Assert.False(string.IsNullOrWhiteSpace(student.PasswordHash));
        Assert.NotEqual(password, student.PasswordHash);
        Assert.DoesNotContain(password, student.PasswordHash, StringComparison.Ordinal);
    }
}

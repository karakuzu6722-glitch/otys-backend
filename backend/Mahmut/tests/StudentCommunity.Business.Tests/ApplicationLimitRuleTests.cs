using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;

namespace StudentCommunity.Business.Tests;

public class ApplicationLimitRuleTests
{
    [Fact]
    public async Task EnsureWithinLimit_FeatureDisabled_DoesNotThrow()
    {
        await using var host = await TestHost.CreateAsync(f =>
        {
            f.ApplicationLimitEnabled = false;
            f.ApplicationLimitInitialValue = 1;
        });
        var student = await host.CreateStudentAsync();
        var c1 = await host.CreateCommunityAsync("C1");
        var c2 = await host.CreateCommunityAsync("C2");
        await host.AddMemberAsync(student.Id, c1.Id);
        await host.CreatePendingApplicationAsync(student.Id, c2.Id);

        var settings = host.Get<ISettingsService>();
        await settings.EnsureWithinApplicationLimitAsync(student.Id);
    }

    [Fact]
    public async Task EnsureWithinLimit_BelowLimit_DoesNotThrow()
    {
        await using var host = await TestHost.CreateAsync(f =>
        {
            f.ApplicationLimitEnabled = true;
            f.ApplicationLimitInitialValue = 3;
        });
        var student = await host.CreateStudentAsync();
        var c1 = await host.CreateCommunityAsync("C1");
        var c2 = await host.CreateCommunityAsync("C2");
        await host.AddMemberAsync(student.Id, c1.Id);
        await host.CreatePendingApplicationAsync(student.Id, c2.Id);

        var settings = host.Get<ISettingsService>();
        await settings.EnsureWithinApplicationLimitAsync(student.Id);
    }

    [Fact]
    public async Task EnsureWithinLimit_PendingPlusActiveEqualsLimit_ThrowsApplicationLimitReached()
    {
        await using var host = await TestHost.CreateAsync(f =>
        {
            f.ApplicationLimitEnabled = true;
            f.ApplicationLimitInitialValue = 2;
        });
        var student = await host.CreateStudentAsync();
        var c1 = await host.CreateCommunityAsync("C1");
        var c2 = await host.CreateCommunityAsync("C2");
        await host.AddMemberAsync(student.Id, c1.Id);
        await host.CreatePendingApplicationAsync(student.Id, c2.Id);

        var settings = host.Get<ISettingsService>();
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            settings.EnsureWithinApplicationLimitAsync(student.Id));

        Assert.Equal(ErrorCodes.ApplicationLimitReached, ex.Code);
    }
}

using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class ApplicationLimitSettingTests
{
    [Fact]
    public async Task SetLimit_Invalid_Throws()
    {
        await using var host = await TestHost.CreateAsync(f =>
        {
            f.ApplicationLimitEnabled = true;
            f.ApplicationLimitInitialValue = 3;
        });
        var admin = await host.CreateAdminAsync();
        var settings = host.Get<ISettingsService>();

        var exZero = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            settings.UpdateApplicationLimitAsync(admin.Id, 0));
        Assert.Equal(ErrorCodes.InvalidLimit, exZero.Code);

        var exNull = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            settings.UpdateApplicationLimitAsync(admin.Id, null));
        Assert.Equal(ErrorCodes.InvalidLimit, exNull.Code);
    }

    [Fact]
    public async Task SetLimit_BelowCurrentUsage_Throws()
    {
        await using var host = await TestHost.CreateAsync(f =>
        {
            f.ApplicationLimitEnabled = true;
            f.ApplicationLimitInitialValue = 5;
        });
        var admin = await host.CreateAdminAsync();
        var student = await host.CreateStudentAsync();
        var c1 = await host.CreateCommunityAsync("C1");
        var c2 = await host.CreateCommunityAsync("C2");
        var c3 = await host.CreateCommunityAsync("C3");
        await host.AddMemberAsync(student.Id, c1.Id);
        await host.AddMemberAsync(student.Id, c2.Id);
        await host.CreatePendingApplicationAsync(student.Id, c3.Id);

        var settings = host.Get<ISettingsService>();
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            settings.UpdateApplicationLimitAsync(admin.Id, 2));

        Assert.Equal(ErrorCodes.LimitBelowCurrentUsage, ex.Code);
        Assert.Contains("1", ex.Message);
    }

    [Fact]
    public async Task SetLimit_Valid_AuditLogged()
    {
        await using var host = await TestHost.CreateAsync(f =>
        {
            f.ApplicationLimitEnabled = true;
            f.ApplicationLimitInitialValue = 3;
        });
        var admin = await host.CreateAdminAsync();
        var settings = host.Get<ISettingsService>();

        var dto = await settings.UpdateApplicationLimitAsync(admin.Id, 5);

        Assert.True(dto.Enabled);
        Assert.Equal(5, dto.Value);
        Assert.Equal(host.Clock.GetUtcNow().UtcDateTime, dto.UpdatedAt);

        var audit = await host.Db.AuditLogs
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.ActionType == AuditActionType.ApplicationLimitChanged);
        Assert.NotNull(audit);
        Assert.Equal(admin.Id, audit.ActorUserId);
        Assert.Equal("3 → 5", audit.Details);
    }

    [Fact]
    public async Task SetLimit_FeatureDisabled_Throws()
    {
        await using var host = await TestHost.CreateAsync(f => f.ApplicationLimitEnabled = false);
        var admin = await host.CreateAdminAsync();
        var settings = host.Get<ISettingsService>();

        var ex = await Assert.ThrowsAsync<FeatureDisabledException>(() =>
            settings.UpdateApplicationLimitAsync(admin.Id, 4));
        Assert.Equal(ErrorCodes.FeatureDisabled, ex.Code);
    }
}

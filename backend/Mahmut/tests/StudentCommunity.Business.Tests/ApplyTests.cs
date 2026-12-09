using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Dtos.Admin;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class ApplyTests
{
    [Fact]
    public async Task Apply_ActiveCommunity_CreatesPending()
    {
        await using var host = await TestHost.CreateAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync("Yazılım Topluluğu");
        var service = host.Get<IApplicationService>();

        var result = await service.ApplyAsync(student.Id, community.Id);

        Assert.Equal(community.Id, result.CommunityId);
        Assert.Equal("Yazılım Topluluğu", result.CommunityName);
        Assert.Equal(ApplicationStatus.Pending, result.Status);
        Assert.Equal("Beklemede", result.StatusText);
        Assert.Null(result.DecidedAt);
        Assert.Null(result.RejectionReason);
    }

    [Fact]
    public async Task Apply_DuplicatePending_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        var service = host.Get<IApplicationService>();

        await service.ApplyAsync(student.Id, community.Id);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.ApplyAsync(student.Id, community.Id));
        Assert.Equal(ErrorCodes.DuplicateApplication, ex.Code);
    }

    [Fact]
    public async Task Apply_AlreadyMember_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.AddMemberAsync(student.Id, community.Id);
        var service = host.Get<IApplicationService>();

        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.ApplyAsync(student.Id, community.Id));
        Assert.Equal(ErrorCodes.DuplicateApplication, ex.Code);
    }

    [Fact]
    public async Task Apply_PassiveCommunity_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync(status: CommunityStatus.Passive);
        var service = host.Get<IApplicationService>();

        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.ApplyAsync(student.Id, community.Id));
        Assert.Equal(ErrorCodes.CommunityNotAccepting, ex.Code);
    }

    [Fact]
    public async Task Apply_AfterRejection_IsAllowed()
    {
        await using var host = await TestHost.CreateAsync();
        var student = await host.CreateStudentAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);
        var service = host.Get<IApplicationService>();

        var first = await service.ApplyAsync(student.Id, community.Id);

        var firstEntity = await host.Db.MembershipApplications.SingleAsync(a => a.Id == first.Id);
        firstEntity.Status = ApplicationStatus.Rejected;
        firstEntity.RejectionReason = "Eksik bilgi";
        firstEntity.DecidedById = president.Id;
        firstEntity.DecidedAt = host.Clock.GetUtcNow().UtcDateTime;
        await host.Db.SaveChangesAsync();

        var second = await service.ApplyAsync(student.Id, community.Id);

        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(ApplicationStatus.Pending, second.Status);
    }

    [Fact]
    public async Task Apply_UserWithoutStudentRole_Forbidden()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var community = await host.CreateCommunityAsync();
        var service = host.Get<IApplicationService>();

        await Assert.ThrowsAsync<ForbiddenException>(() => service.ApplyAsync(admin.Id, community.Id));
    }

    [Fact]
    public async Task Apply_President_CanApplyToOtherCommunity()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var communityA = await host.CreateCommunityAsync("Topluluk A");
        var communityB = await host.CreateCommunityAsync("Topluluk B");
        await host.MakePresidentAsync(president.Id, communityA.Id);
        var service = host.Get<IApplicationService>();

        var result = await service.ApplyAsync(president.Id, communityB.Id);

        Assert.Equal(communityB.Id, result.CommunityId);
        Assert.Equal(ApplicationStatus.Pending, result.Status);
    }

    [Fact]
    public async Task Limit_Enabled_LimitReached_Throws()
    {
        await using var host = await TestHost.CreateAsync(f =>
        {
            f.ApplicationLimitEnabled = true;
            f.ApplicationLimitInitialValue = 2;
        });
        var student = await host.CreateStudentAsync();
        var c1 = await host.CreateCommunityAsync("C1");
        var c2 = await host.CreateCommunityAsync("C2");
        var c3 = await host.CreateCommunityAsync("C3");
        var service = host.Get<IApplicationService>();

        await service.ApplyAsync(student.Id, c1.Id);
        await service.ApplyAsync(student.Id, c2.Id);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.ApplyAsync(student.Id, c3.Id));
        Assert.Equal(ErrorCodes.ApplicationLimitReached, ex.Code);
    }

    [Fact]
    public async Task Limit_CountsPendingAndActive()
    {
        await using var host = await TestHost.CreateAsync(f =>
        {
            f.ApplicationLimitEnabled = true;
            f.ApplicationLimitInitialValue = 2;
        });
        var student = await host.CreateStudentAsync();
        var c1 = await host.CreateCommunityAsync("C1");
        var c2 = await host.CreateCommunityAsync("C2");
        var c3 = await host.CreateCommunityAsync("C3");

        await host.AddMemberAsync(student.Id, c1.Id);
        var service = host.Get<IApplicationService>();
        await service.ApplyAsync(student.Id, c2.Id);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.ApplyAsync(student.Id, c3.Id));
        Assert.Equal(ErrorCodes.ApplicationLimitReached, ex.Code);
    }

    [Fact]
    public async Task Limit_Disabled_NoLimit()
    {
        await using var host = await TestHost.CreateAsync(f =>
        {
            f.ApplicationLimitEnabled = false;
            f.ApplicationLimitInitialValue = 1;
        });
        var student = await host.CreateStudentAsync();
        var c1 = await host.CreateCommunityAsync("C1");
        var c2 = await host.CreateCommunityAsync("C2");
        var service = host.Get<IApplicationService>();

        await service.ApplyAsync(student.Id, c1.Id);
        var second = await service.ApplyAsync(student.Id, c2.Id);

        Assert.Equal(ApplicationStatus.Pending, second.Status);
    }

    [Fact]
    public async Task CreateCommunityWithPresident_ExceedingLimit_Throws()
    {
        await using var host = await TestHost.CreateAsync(f =>
        {
            f.ApplicationLimitEnabled = true;
            f.ApplicationLimitInitialValue = 1;
        });
        var admin = await host.CreateAdminAsync();
        var student = await host.CreateStudentAsync();
        var existingCommunity = await host.CreateCommunityAsync("Mevcut Topluluk");
        await host.AddMemberAsync(student.Id, existingCommunity.Id);

        var adminService = host.Get<ICommunityAdminService>();
        var ex = await Assert.ThrowsAsync<ConflictException>(() => adminService.CreateAsync(
            admin.Id,
            new CommunityCreateRequest(
                "Yeni Topluluk",
                2024,
                "Açıklama",
                "Dr. Danışman",
                "yeni@universite.example",
                student.Id)));

        Assert.Equal(ErrorCodes.ApplicationLimitReached, ex.Code);
    }
}

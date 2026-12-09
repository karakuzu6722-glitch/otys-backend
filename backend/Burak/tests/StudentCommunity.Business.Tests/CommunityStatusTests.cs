using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class CommunityStatusTests
{
    [Fact]
    public async Task Deactivate_WithoutReason_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var community = await host.CreateCommunityAsync();
        var service = host.Get<ICommunityAdminService>();

        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            service.DeactivateAsync(admin.Id, community.Id, "   "));

        Assert.Equal(ErrorCodes.ReasonRequired, ex.Code);
    }

    [Fact]
    public async Task Deactivate_EndsPresidency_RemovesRole_KeepsMembershipsEventsAndPendingApplications()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var community = await host.CreateCommunityAsync("Dağcılık");
        var president = await host.CreateStudentAsync("Başkan");
        var member = await host.CreateStudentAsync("Üye");
        var applicant = await host.CreateStudentAsync("Başvuran");

        await host.MakePresidentAsync(president.Id, community.Id, admin.Id);
        await host.AddMemberAsync(member.Id, community.Id);
        var pendingApp = await host.CreatePendingApplicationAsync(applicant.Id, community.Id);
        var now = host.Clock.GetUtcNow().UtcDateTime;
        var ev = await host.CreateEventAsync(community.Id, EventStatus.Published, now.AddDays(3), now.AddDays(3).AddHours(2), president.Id);

        var service = host.Get<ICommunityAdminService>();
        var result = await service.DeactivateAsync(admin.Id, community.Id, "Dönem içi faaliyet yok");

        Assert.Equal(CommunityStatus.Passive, result.Status);
        Assert.Null(result.President);
        Assert.False(await host.Users.IsInRoleAsync(president, AppRoles.CommunityPresident));

        // BR-06 & BR-07 & AK-11: Üyelikler, etkinlikler ve bekleyen başvurular korunur
        var activeMembersCount = await host.Db.Memberships.CountAsync(m =>
            m.CommunityId == community.Id && m.Status == MembershipStatus.Active);
        Assert.Equal(2, activeMembersCount);

        var appAfter = await host.Db.MembershipApplications.SingleAsync(a => a.Id == pendingApp.Id);
        Assert.Equal(ApplicationStatus.Pending, appAfter.Status);

        var evAfter = await host.Db.Events.SingleAsync(e => e.Id == ev.Id);
        Assert.Equal(EventStatus.Published, evAfter.Status);

        Assert.True(await host.Db.AuditLogs.AnyAsync(a =>
            a.ActionType == AuditActionType.CommunityPassivated && a.Reason == "Dönem içi faaliyet yok"));
        Assert.True(await host.Db.AuditLogs.AnyAsync(a => a.ActionType == AuditActionType.PresidentRemoved));
    }

    [Fact]
    public async Task Deactivate_AlreadyPassive_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var community = await host.CreateCommunityAsync("Pasif", CommunityStatus.Passive);
        var service = host.Get<ICommunityAdminService>();

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.DeactivateAsync(admin.Id, community.Id, "Gerekçe"));

        Assert.Equal(ErrorCodes.CommunityAlreadyPassive, ex.Code);
    }

    [Fact]
    public async Task Activate_PassiveCommunity_BecomesVisible_PresidentNotRestored()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var community = await host.CreateCommunityAsync("Yeniden Aktif");
        var president = await host.CreateStudentAsync("Eski Başkan");
        await host.MakePresidentAsync(president.Id, community.Id, admin.Id);

        var adminService = host.Get<ICommunityAdminService>();
        var queryService = host.Get<ICommunityQueryService>();

        await adminService.DeactivateAsync(admin.Id, community.Id, "Geçici kapatma");
        var activated = await adminService.ActivateAsync(admin.Id, community.Id);

        Assert.Equal(CommunityStatus.Active, activated.Status);
        Assert.Null(activated.President);
        Assert.False(await host.Users.IsInRoleAsync(president, AppRoles.CommunityPresident));

        var visibleList = await queryService.ListActiveAsync();
        Assert.Contains(visibleList, c => c.Id == community.Id);
        Assert.True(await host.Db.AuditLogs.AnyAsync(a => a.ActionType == AuditActionType.CommunityActivated));
    }
}

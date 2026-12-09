using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class PresidentAssignmentTests
{
    [Fact]
    public async Task AssignPresident_ActiveMember_Succeeds_PreviousPresidentRemainsMember()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var community = await host.CreateCommunityAsync("Sinema");
        var oldPresident = await host.CreateStudentAsync("Eski Başkan");
        var newPresident = await host.CreateStudentAsync("Yeni Başkan");

        await host.MakePresidentAsync(oldPresident.Id, community.Id, admin.Id);
        await host.AddMemberAsync(newPresident.Id, community.Id);

        var service = host.Get<ICommunityAdminService>();
        var detail = await service.AssignPresidentAsync(admin.Id, community.Id, newPresident.Id);

        Assert.NotNull(detail.President);
        Assert.Equal(newPresident.Id, detail.President.UserId);
        Assert.False(await host.Users.IsInRoleAsync(oldPresident, AppRoles.CommunityPresident));
        Assert.True(await host.Users.IsInRoleAsync(newPresident, AppRoles.CommunityPresident));

        // Önceki başkanın üyeliği aktif kalır
        Assert.True(await host.Db.Memberships.AnyAsync(m =>
            m.CommunityId == community.Id && m.UserId == oldPresident.Id && m.Status == MembershipStatus.Active));
        Assert.Equal(2, detail.PresidentHistory.Count);
    }

    [Fact]
    public async Task AssignPresident_NonMember_WhenOtherMembersExist_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var community = await host.CreateCommunityAsync("Edebiyat");
        var existingMember = await host.CreateStudentAsync("Mevcut Üye");
        var outsider = await host.CreateStudentAsync("Dışarıdan Öğrenci");
        await host.AddMemberAsync(existingMember.Id, community.Id);

        var service = host.Get<ICommunityAdminService>();
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.AssignPresidentAsync(admin.Id, community.Id, outsider.Id));

        Assert.Equal(ErrorCodes.PresidentNotMember, ex.Code);
    }

    [Fact]
    public async Task AssignPresident_NoOtherMembers_AutoCreatesMembership()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var community = await host.CreateCommunityAsync("Yeni Kurulan");
        var student = await host.CreateStudentAsync("İlk Başkan");

        var service = host.Get<ICommunityAdminService>();
        var detail = await service.AssignPresidentAsync(admin.Id, community.Id, student.Id);

        Assert.NotNull(detail.President);
        Assert.Equal(student.Id, detail.President.UserId);
        Assert.Equal(1, detail.ActiveMemberCount);
        Assert.True(await host.Users.IsInRoleAsync(student, AppRoles.CommunityPresident));
        Assert.True(await host.Db.Memberships.AnyAsync(m =>
            m.CommunityId == community.Id && m.UserId == student.Id && m.Status == MembershipStatus.Active));
    }

    [Fact]
    public async Task AssignPresident_PassiveCommunity_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var community = await host.CreateCommunityAsync("Pasif", CommunityStatus.Passive);
        var student = await host.CreateStudentAsync();

        var service = host.Get<ICommunityAdminService>();
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.AssignPresidentAsync(admin.Id, community.Id, student.Id));

        Assert.Equal(ErrorCodes.CommunityPassive, ex.Code);
    }

    [Fact]
    public async Task AssignPresident_AlreadyPresidentElsewhere_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var commA = await host.CreateCommunityAsync("Topluluk A");
        var commB = await host.CreateCommunityAsync("Topluluk B");
        var student = await host.CreateStudentAsync();

        await host.MakePresidentAsync(student.Id, commA.Id, admin.Id);

        var service = host.Get<ICommunityAdminService>();
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.AssignPresidentAsync(admin.Id, commB.Id, student.Id));

        Assert.Equal(ErrorCodes.PresidentAlreadyAssigned, ex.Code);
    }

    [Fact]
    public async Task RemovePresident_PendingApplicationsStayPending_NewPresidentSeesThem()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var community = await host.CreateCommunityAsync("Başvuru Topluluğu");
        var oldPresident = await host.CreateStudentAsync("Eski Başkan");
        var applicant = await host.CreateStudentAsync("Aday Öğrenci");
        var newPresident = await host.CreateStudentAsync("Yeni Başkan");

        await host.MakePresidentAsync(oldPresident.Id, community.Id, admin.Id);
        var pendingApp = await host.CreatePendingApplicationAsync(applicant.Id, community.Id);

        var service = host.Get<ICommunityAdminService>();
        var afterRemove = await service.RemovePresidentAsync(admin.Id, community.Id, "Görev süresi doldu");

        Assert.Null(afterRemove.President);
        Assert.Equal(1, afterRemove.PendingApplicationCount);
        Assert.False(await host.Users.IsInRoleAsync(oldPresident, AppRoles.CommunityPresident));
        Assert.True(await host.Db.Memberships.AnyAsync(m =>
            m.CommunityId == community.Id && m.UserId == oldPresident.Id && m.Status == MembershipStatus.Active));

        // Yeni başkan atanınca (önce üye yapalım) bekleyen başvuru hala Beklemede kalır
        await host.AddMemberAsync(newPresident.Id, community.Id);
        var afterAssign = await service.AssignPresidentAsync(admin.Id, community.Id, newPresident.Id);

        Assert.Equal(newPresident.Id, afterAssign.President?.UserId);
        Assert.Equal(1, afterAssign.PendingApplicationCount);

        var appStillPending = await host.Db.MembershipApplications.SingleAsync(a => a.Id == pendingApp.Id);
        Assert.Equal(ApplicationStatus.Pending, appStillPending.Status);
    }
}

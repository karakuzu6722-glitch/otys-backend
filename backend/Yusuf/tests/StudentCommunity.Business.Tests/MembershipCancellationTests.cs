using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class MembershipCancellationTests
{
    [Fact]
    public async Task CancelMembership_WithoutReason_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        var membership = await host.AddMemberAsync(student.Id, community.Id);

        var service = host.Get<IMembershipService>();
        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            service.CancelMembershipAsync(admin.Id, membership.Id, ""));
        Assert.Equal(ErrorCodes.ReasonRequired, ex.Code);
        Assert.True(ex.Errors.ContainsKey("reason"));
    }

    [Fact]
    public async Task CancelMembership_OfActivePresident_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id, admin.Id);
        var membership = await host.Db.Memberships
            .FirstAsync(m => m.UserId == president.Id && m.CommunityId == community.Id);

        var service = host.Get<IMembershipService>();
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CancelMembershipAsync(admin.Id, membership.Id, "İptal gerekçesi"));
        Assert.Equal(ErrorCodes.MembershipIsPresident, ex.Code);
    }

    [Fact]
    public async Task CancelMembership_Valid_RemovesFromActiveList_EndsTeamRoles_AndAudit()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var president = await host.CreateStudentAsync();
        var member = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id, admin.Id);
        var membership = await host.AddMemberAsync(member.Id, community.Id);

        var teamService = host.Get<IManagementTeamService>();
        var role = await teamService.AddAsync(president.Id, community.Id, membership.Id, "İletişim Sorumlusu");

        var membershipService = host.Get<IMembershipService>();
        await membershipService.CancelMembershipAsync(admin.Id, membership.Id, "Hatalı kayıt düzeltmesi");

        var activeMembers = await membershipService.AdminListActiveMembersAsync(community.Id);
        Assert.DoesNotContain(activeMembers, m => m.MembershipId == membership.Id);

        var dbRole = await host.Db.ManagementTeamRoles.AsNoTracking().FirstAsync(r => r.Id == role.RoleId);
        Assert.Equal(AssignmentStatus.Passive, dbRole.Status);
        Assert.NotNull(dbRole.EndDate);

        var audit = await host.Db.AuditLogs
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.ActionType == AuditActionType.MembershipCancelled && l.TargetId == membership.Id);
        Assert.NotNull(audit);
        Assert.Equal("Hatalı kayıt düzeltmesi", audit.Reason);
    }
}

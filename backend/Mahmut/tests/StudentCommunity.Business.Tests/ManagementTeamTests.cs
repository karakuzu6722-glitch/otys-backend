using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class ManagementTeamTests
{
    [Fact]
    public async Task ManagementTeam_AddActiveMember_Succeeds_AndAudit()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var member = await host.CreateStudentAsync("Ece Üye");
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);
        var membership = await host.AddMemberAsync(member.Id, community.Id);

        var teamService = host.Get<IManagementTeamService>();
        var role = await teamService.AddAsync(president.Id, community.Id, membership.Id, "Sayman");

        Assert.Equal(membership.Id, role.MembershipId);
        Assert.Equal(member.Id, role.UserId);
        Assert.Equal("Sayman", role.Title);
        Assert.Equal(AssignmentStatus.Active, role.Status);

        var audit = await host.Db.AuditLogs
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.ActionType == AuditActionType.ManagementTeamMemberAdded && l.TargetId == role.RoleId);
        Assert.NotNull(audit);
        Assert.Equal(president.Id, audit.ActorUserId);
    }

    [Fact]
    public async Task ManagementTeam_AddNonActiveMember_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var member = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);
        var passiveMembership = await host.AddMemberAsync(member.Id, community.Id, MembershipStatus.Passive);

        var teamService = host.Get<IManagementTeamService>();
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            teamService.AddAsync(president.Id, community.Id, passiveMembership.Id, "Sekreter"));
        Assert.Equal(ErrorCodes.OnlyActiveMembers, ex.Code);
    }

    [Fact]
    public async Task ManagementTeam_AddWithoutTitle_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var member = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);
        var membership = await host.AddMemberAsync(member.Id, community.Id);

        var teamService = host.Get<IManagementTeamService>();
        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            teamService.AddAsync(president.Id, community.Id, membership.Id, "  "));
        Assert.Equal(ErrorCodes.TitleRequired, ex.Code);
        Assert.True(ex.Errors.ContainsKey("title"));
    }

    [Fact]
    public async Task ManagementTeam_End_KeepsMembershipActive_AppearsInHistory()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var member = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);
        var membership = await host.AddMemberAsync(member.Id, community.Id);

        var teamService = host.Get<IManagementTeamService>();
        var added = await teamService.AddAsync(president.Id, community.Id, membership.Id, "Etkinlik Sorumlusu");

        host.Clock.Advance(TimeSpan.FromDays(5));
        var ended = await teamService.EndAsync(president.Id, community.Id, added.RoleId);

        Assert.Equal(AssignmentStatus.Passive, ended.Status);
        Assert.NotNull(ended.EndDate);

        var dbMembership = await host.Db.Memberships.AsNoTracking().FirstAsync(m => m.Id == membership.Id);
        Assert.Equal(MembershipStatus.Active, dbMembership.Status);

        var team = await teamService.ListAsync(president.Id, community.Id);
        Assert.Empty(team.Active);
        var historyRole = Assert.Single(team.History);
        Assert.Equal("Etkinlik Sorumlusu", historyRole.Title);
    }
}

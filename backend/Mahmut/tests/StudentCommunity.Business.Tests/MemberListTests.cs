using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class MemberListTests
{
    [Fact]
    public async Task ListMembers_ReturnsOnlyActive_WithPresidentFlag()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync("Ayşe Başkan");
        var activeMember = await host.CreateStudentAsync("Bora Üye");
        var passiveMember = await host.CreateStudentAsync("Cem Pasif");
        var cancelledMember = await host.CreateStudentAsync("Deniz İptal");
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);
        await host.AddMemberAsync(activeMember.Id, community.Id, MembershipStatus.Active);
        await host.AddMemberAsync(passiveMember.Id, community.Id, MembershipStatus.Passive);
        await host.AddMemberAsync(cancelledMember.Id, community.Id, MembershipStatus.Cancelled);

        var service = host.Get<IMembershipService>();
        var members = await service.ListActiveMembersAsync(president.Id, community.Id);

        Assert.Equal(2, members.Count);
        Assert.Equal(president.Id, members[0].UserId);
        Assert.True(members[0].IsPresident);
        Assert.Equal(activeMember.Id, members[1].UserId);
        Assert.False(members[1].IsPresident);
    }

    [Fact]
    public async Task ListMembers_OtherPresident_Forbidden()
    {
        await using var host = await TestHost.CreateAsync();
        var presidentA = await host.CreateStudentAsync();
        var communityA = await host.CreateCommunityAsync("A");
        var communityB = await host.CreateCommunityAsync("B");
        await host.MakePresidentAsync(presidentA.Id, communityA.Id);

        var service = host.Get<IMembershipService>();
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.ListActiveMembersAsync(presidentA.Id, communityB.Id));
    }
}

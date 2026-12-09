using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class MyMembershipsTests
{
    [Fact]
    public async Task MyMemberships_ReturnsActiveAndHistory_ExcludesCancelled()
    {
        await using var host = await TestHost.CreateAsync();
        var student = await host.CreateStudentAsync();
        var admin = await host.CreateAdminAsync();
        var activeCommunity = await host.CreateCommunityAsync("Aktif Topluluk");
        var passiveCommunity = await host.CreateCommunityAsync("Eski Topluluk");
        var cancelledCommunity = await host.CreateCommunityAsync("İptal Topluluk");

        await host.MakePresidentAsync(student.Id, activeCommunity.Id, admin.Id);
        var activeMembership = await host.Db.Memberships
            .FirstAsync(m => m.UserId == student.Id && m.CommunityId == activeCommunity.Id);

        host.Db.ManagementTeamRoles.Add(new ManagementTeamRole
        {
            MembershipId = activeMembership.Id,
            Title = "Genel Sekreter",
            StartDate = host.Clock.GetUtcNow().UtcDateTime,
            Status = AssignmentStatus.Active
        });

        await host.AddMemberAsync(student.Id, passiveCommunity.Id, MembershipStatus.Passive);
        await host.AddMemberAsync(student.Id, cancelledCommunity.Id, MembershipStatus.Cancelled);

        host.Db.PresidentAssignments.Add(new PresidentAssignment
        {
            UserId = student.Id,
            CommunityId = passiveCommunity.Id,
            AssignedById = admin.Id,
            StartDate = host.Clock.GetUtcNow().UtcDateTime.AddMonths(-6),
            EndDate = host.Clock.GetUtcNow().UtcDateTime.AddMonths(-1),
            Status = AssignmentStatus.Passive
        });
        await host.Db.SaveChangesAsync();

        var service = host.Get<IMembershipService>();
        var result = await service.GetMyMembershipsAsync(student.Id);

        var activeItem = Assert.Single(result.Active);
        Assert.Equal(activeCommunity.Id, activeItem.CommunityId);
        Assert.Contains("Topluluk Başkanı", activeItem.Roles);
        Assert.Contains("Genel Sekreter", activeItem.Roles);

        Assert.Equal(2, result.History.Count);
        Assert.Contains(result.History, h => h.Type == "Membership" && h.CommunityId == passiveCommunity.Id);
        Assert.Contains(result.History, h => h.Type == "Presidency" && h.CommunityId == passiveCommunity.Id);
        Assert.DoesNotContain(result.History, h => h.CommunityId == cancelledCommunity.Id);
    }
}

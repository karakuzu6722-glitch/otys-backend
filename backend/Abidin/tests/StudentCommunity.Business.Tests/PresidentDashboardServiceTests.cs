using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class PresidentDashboardServiceTests
{
    [Fact]
    public async Task GetDashboard_OwnCommunity_ReturnsAccurateCounts()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync("Başkan");
        var member = await host.CreateStudentAsync("Üye");
        var applicant1 = await host.CreateStudentAsync("Aday 1");
        var applicant2 = await host.CreateStudentAsync("Aday 2");
        var community = await host.CreateCommunityAsync("Yazılım Topluluğu");

        await host.MakePresidentAsync(president.Id, community.Id);
        await host.AddMemberAsync(member.Id, community.Id);

        var now = host.Clock.GetUtcNow().UtcDateTime;
        await host.CreatePendingApplicationAsync(applicant1.Id, community.Id, now.AddHours(-2));
        await host.CreatePendingApplicationAsync(applicant2.Id, community.Id, now.AddHours(-1));

        await host.CreateEventAsync(community.Id, EventStatus.PendingApproval, now.AddDays(1), now.AddDays(1).AddHours(2), president.Id);
        await host.CreateEventAsync(community.Id, EventStatus.Published, now.AddDays(2), now.AddDays(2).AddHours(2), president.Id);
        await host.CreateEventAsync(community.Id, EventStatus.Rejected, now.AddDays(3), now.AddDays(3).AddHours(2), president.Id);
        await host.CreateEventAsync(community.Id, EventStatus.Completed, now.AddDays(-2), now.AddDays(-2).AddHours(2), president.Id);
        await host.CreateEventAsync(community.Id, EventStatus.Cancelled, now.AddDays(4), now.AddDays(4).AddHours(2), president.Id);

        var service = host.Get<IPresidentDashboardService>();
        var dashboard = await service.GetDashboardAsync(president.Id, community.Id);

        Assert.Equal(community.Id, dashboard.CommunityId);
        Assert.Equal(2, dashboard.PendingApplicationCount);
        Assert.Equal(2, dashboard.ActiveMemberCount);
        Assert.Equal(1, dashboard.EventCounts.PendingApproval);
        Assert.Equal(1, dashboard.EventCounts.Published);
        Assert.Equal(1, dashboard.EventCounts.Rejected);
        Assert.Equal(1, dashboard.EventCounts.Completed);
        Assert.Equal(1, dashboard.EventCounts.Cancelled);
    }

    [Fact]
    public async Task GetDashboard_OtherCommunity_ThrowsForbidden()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var commA = await host.CreateCommunityAsync("A");
        var commB = await host.CreateCommunityAsync("B");
        await host.MakePresidentAsync(president.Id, commA.Id);

        var service = host.Get<IPresidentDashboardService>();
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.GetDashboardAsync(president.Id, commB.Id));
    }
}

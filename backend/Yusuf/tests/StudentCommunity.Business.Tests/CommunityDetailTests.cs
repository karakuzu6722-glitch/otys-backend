using StudentCommunity.Business.Dtos.Communities;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class CommunityDetailTests
{
    [Fact]
    public async Task GetDetail_PassiveCommunity_ThrowsCommunityNotActive()
    {
        await using var host = await TestHost.CreateAsync();
        var passive = await host.CreateCommunityAsync("Pasif Topluluk", CommunityStatus.Passive);
        var student = await host.CreateStudentAsync();

        var service = host.Get<ICommunityDetailService>();
        var ex = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.GetActiveDetailAsync(passive.Id, student.Id));

        Assert.Equal(ErrorCodes.CommunityNotActive, ex.Code);
        Assert.Equal(ErrorMessages.CommunityNotActive, ex.Message);
    }

    [Fact]
    public async Task GetDetail_ShowsOnlyPublishedAndCompleted_SortedByStart()
    {
        await using var host = await TestHost.CreateAsync();
        var community = await host.CreateCommunityAsync("Yazılım Topluluğu");
        var student = await host.CreateStudentAsync();
        var now = host.Clock.GetUtcNow().UtcDateTime;

        var publishedLater = await host.CreateEventAsync(community.Id, EventStatus.Published, now.AddDays(5), now.AddDays(5).AddHours(2), student.Id);
        var publishedExpired = await host.CreateEventAsync(community.Id, EventStatus.Published, now.AddDays(-2), now.AddDays(-2).AddHours(2), student.Id);
        var completedEarlier = await host.CreateEventAsync(community.Id, EventStatus.Completed, now.AddDays(-5), now.AddDays(-5).AddHours(2), student.Id);
        await host.CreateEventAsync(community.Id, EventStatus.PendingApproval, now.AddDays(1), now.AddDays(1).AddHours(2), student.Id);
        await host.CreateEventAsync(community.Id, EventStatus.Rejected, now.AddDays(2), now.AddDays(2).AddHours(2), student.Id);
        await host.CreateEventAsync(community.Id, EventStatus.Cancelled, now.AddDays(3), now.AddDays(3).AddHours(2), student.Id);

        var service = host.Get<ICommunityDetailService>();
        var detail = await service.GetActiveDetailAsync(community.Id, student.Id);

        Assert.Equal(3, detail.Events.Count);
        Assert.Equal(completedEarlier.Id, detail.Events[0].Id);
        Assert.Equal(EventStatus.Completed, detail.Events[0].Status);

        // Süresi dolan Published etkinlik sorgu anında Completed'a geçmeli (BR-08)
        Assert.Equal(publishedExpired.Id, detail.Events[1].Id);
        Assert.Equal(EventStatus.Completed, detail.Events[1].Status);

        Assert.Equal(publishedLater.Id, detail.Events[2].Id);
        Assert.Equal(EventStatus.Published, detail.Events[2].Status);
    }

    [Fact]
    public async Task GetDetail_ShowsOnlyAnnouncementsInPublishWindow()
    {
        await using var host = await TestHost.CreateAsync();
        var community = await host.CreateCommunityAsync("Duyuru Topluluğu");
        var student = await host.CreateStudentAsync();
        var now = host.Clock.GetUtcNow().UtcDateTime;

        var pastAnnouncement = new Announcement
        {
            CommunityId = community.Id,
            Title = "Geçmiş Duyuru",
            Content = "İçerik",
            PublishStart = now.AddDays(-5),
            PublishEnd = now.AddDays(-1),
            CreatedById = student.Id,
            CreatedAt = now.AddDays(-5)
        };
        var activeOlder = new Announcement
        {
            CommunityId = community.Id,
            Title = "Aktif Eski Duyuru",
            Content = "İçerik",
            PublishStart = now.AddDays(-2),
            PublishEnd = now.AddDays(2),
            CreatedById = student.Id,
            CreatedAt = now.AddDays(-2)
        };
        var activeNewer = new Announcement
        {
            CommunityId = community.Id,
            Title = "Aktif Yeni Duyuru",
            Content = "İçerik",
            PublishStart = now.AddHours(-1),
            PublishEnd = now.AddDays(1),
            CreatedById = student.Id,
            CreatedAt = now.AddHours(-1)
        };
        var futureAnnouncement = new Announcement
        {
            CommunityId = community.Id,
            Title = "Gelecek Duyuru",
            Content = "İçerik",
            PublishStart = now.AddDays(1),
            PublishEnd = now.AddDays(5),
            CreatedById = student.Id,
            CreatedAt = now
        };

        host.Db.Announcements.AddRange(pastAnnouncement, activeOlder, activeNewer, futureAnnouncement);
        await host.Db.SaveChangesAsync();

        var service = host.Get<ICommunityDetailService>();
        var detail = await service.GetActiveDetailAsync(community.Id, student.Id);

        Assert.Equal(2, detail.Announcements.Count);
        Assert.Equal("Aktif Yeni Duyuru", detail.Announcements[0].Title);
        Assert.Equal("Aktif Eski Duyuru", detail.Announcements[1].Title);
    }

    [Fact]
    public async Task GetDetail_CurrentUserStatus_NonePendingMember()
    {
        await using var host = await TestHost.CreateAsync();
        var community = await host.CreateCommunityAsync("Durum Topluluğu");
        var noneUser = await host.CreateStudentAsync("Hiçbiri");
        var pendingUser = await host.CreateStudentAsync("Bekleyen");
        var memberUser = await host.CreateStudentAsync("Üye");

        await host.CreatePendingApplicationAsync(pendingUser.Id, community.Id);
        await host.AddMemberAsync(memberUser.Id, community.Id);

        var service = host.Get<ICommunityDetailService>();

        var dNone = await service.GetActiveDetailAsync(community.Id, noneUser.Id);
        var dPending = await service.GetActiveDetailAsync(community.Id, pendingUser.Id);
        var dMember = await service.GetActiveDetailAsync(community.Id, memberUser.Id);

        Assert.Equal(CurrentUserCommunityStatus.None, dNone.CurrentUserStatus);
        Assert.Equal(CurrentUserCommunityStatus.PendingApplication, dPending.CurrentUserStatus);
        Assert.Equal(CurrentUserCommunityStatus.Member, dMember.CurrentUserStatus);
    }
}

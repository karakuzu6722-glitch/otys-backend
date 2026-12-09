using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Dtos.Announcements;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class AnnouncementServiceTests
{
    [Fact]
    public async Task Create_Valid_VisibleDuringWindowOnly()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var now = host.Clock.GetUtcNow().UtcDateTime;
        var start = now.AddHours(2);
        var end = now.AddHours(6);

        var service = host.Get<IAnnouncementService>();
        var created = await service.CreateAsync(
            president.Id,
            community.Id,
            new AnnouncementCreateRequest("Toplantı Duyurusu", "Haftalık toplantı saat 14:00'te.", start, end));

        Assert.Equal("Toplantı Duyurusu", created.Title);
        Assert.True(await host.Db.AuditLogs.AnyAsync(a =>
            a.ActionType == AuditActionType.AnnouncementCreated && a.TargetId == created.Id));

        var detailService = host.Get<ICommunityDetailService>();

        // Pencere öncesi: öğrenci görmez, başkan isActive = false görür
        var beforeStudent = await service.ListActiveAnnouncementsAsync();
        Assert.DoesNotContain(beforeStudent, a => a.Id == created.Id);
        var beforePres = await service.ListForPresidentAsync(president.Id, community.Id);
        Assert.False(beforePres.Single(a => a.Id == created.Id).IsActive);

        // Pencere içi: öğrenci görür, başkan isActive = true görür
        host.Clock.Advance(TimeSpan.FromHours(3));
        var duringStudent = await service.ListActiveAnnouncementsAsync();
        Assert.Contains(duringStudent, a => a.Id == created.Id);
        var duringDetail = await detailService.GetActiveDetailAsync(community.Id, student.Id);
        Assert.Contains(duringDetail.Announcements, a => a.Id == created.Id);
        var duringPres = await service.ListForPresidentAsync(president.Id, community.Id);
        Assert.True(duringPres.Single(a => a.Id == created.Id).IsActive);

        // Pencere sonrası: öğrenci görmez, başkan isActive = false görür
        host.Clock.Advance(TimeSpan.FromHours(4));
        var afterStudent = await service.ListActiveAnnouncementsAsync();
        Assert.DoesNotContain(afterStudent, a => a.Id == created.Id);
        var afterPres = await service.ListForPresidentAsync(president.Id, community.Id);
        Assert.False(afterPres.Single(a => a.Id == created.Id).IsActive);
    }

    [Fact]
    public async Task Create_EndBeforeStart_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var now = host.Clock.GetUtcNow().UtcDateTime;
        var service = host.Get<IAnnouncementService>();

        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            service.CreateAsync(
                president.Id,
                community.Id,
                new AnnouncementCreateRequest("Başlık", "İçerik", now.AddHours(3), now.AddHours(2))));

        Assert.Equal(ErrorCodes.AnnouncementEndBeforeStart, ex.Code);
    }

    [Fact]
    public async Task Create_MissingTitle_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var now = host.Clock.GetUtcNow().UtcDateTime;
        var service = host.Get<IAnnouncementService>();

        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            service.CreateAsync(
                president.Id,
                community.Id,
                new AnnouncementCreateRequest("  ", "İçerik", now, now.AddHours(2))));

        Assert.Equal(ErrorCodes.ValidationFailed, ex.Code);
        Assert.Contains("title", ex.Errors.Keys);
    }

    [Fact]
    public async Task Create_PassiveCommunity_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync(status: CommunityStatus.Passive);
        await host.MakePresidentAsync(president.Id, community.Id);

        var now = host.Clock.GetUtcNow().UtcDateTime;
        var service = host.Get<IAnnouncementService>();

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateAsync(
                president.Id,
                community.Id,
                new AnnouncementCreateRequest("Başlık", "İçerik", now, now.AddHours(2))));

        Assert.Equal(ErrorCodes.CommunityPassive, ex.Code);
    }

    [Fact]
    public async Task Create_OtherPresident_Forbidden()
    {
        await using var host = await TestHost.CreateAsync();
        var presA = await host.CreateStudentAsync();
        var presB = await host.CreateStudentAsync();
        var commA = await host.CreateCommunityAsync("Topluluk A");
        var commB = await host.CreateCommunityAsync("Topluluk B");
        await host.MakePresidentAsync(presA.Id, commA.Id);
        await host.MakePresidentAsync(presB.Id, commB.Id);

        var now = host.Clock.GetUtcNow().UtcDateTime;
        var service = host.Get<IAnnouncementService>();

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.CreateAsync(
                presB.Id,
                commA.Id,
                new AnnouncementCreateRequest("Başlık", "İçerik", now, now.AddHours(2))));
    }
}

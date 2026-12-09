using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class EventLifecycleTests
{
    [Fact]
    public async Task AutoComplete_PublishedAfterEnd_BecomesCompleted()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var now = host.Clock.GetUtcNow().UtcDateTime;
        var ev = await host.CreateEventAsync(
            community.Id,
            EventStatus.Published,
            now.AddHours(1),
            now.AddHours(3),
            president.Id);

        host.Clock.Advance(TimeSpan.FromHours(4));

        var query = host.Get<IEventQueryService>();
        var detail = await query.GetVisibleEventAsync(ev.Id);

        Assert.Equal(EventStatus.Completed, detail.Status);
        Assert.Equal("Tamamlandı", detail.StatusText);
    }

    [Fact]
    public async Task AutoComplete_DoesNotTouchPendingRejectedCancelled()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var now = host.Clock.GetUtcNow().UtcDateTime;
        var pending = await host.CreateEventAsync(community.Id, EventStatus.PendingApproval, now.AddHours(1), now.AddHours(2), president.Id);
        var rejected = await host.CreateEventAsync(community.Id, EventStatus.Rejected, now.AddHours(1), now.AddHours(2), president.Id);
        var cancelled = await host.CreateEventAsync(community.Id, EventStatus.Cancelled, now.AddHours(1), now.AddHours(2), president.Id);

        host.Clock.Advance(TimeSpan.FromHours(5));

        var service = host.Get<IEventService>();
        var count = await service.MarkExpiredEventsCompletedAsync();

        Assert.Equal(0, count);
        Assert.Equal(EventStatus.PendingApproval, (await host.Db.Events.AsNoTracking().SingleAsync(e => e.Id == pending.Id)).Status);
        Assert.Equal(EventStatus.Rejected, (await host.Db.Events.AsNoTracking().SingleAsync(e => e.Id == rejected.Id)).Status);
        Assert.Equal(EventStatus.Cancelled, (await host.Db.Events.AsNoTracking().SingleAsync(e => e.Id == cancelled.Id)).Status);
    }

    [Fact]
    public async Task ListVisibleEvents_ExcludesPassiveCommunities()
    {
        await using var host = await TestHost.CreateAsync();
        var active = await host.CreateCommunityAsync("Aktif Topluluk", CommunityStatus.Active);
        var passive = await host.CreateCommunityAsync("Pasif Topluluk", CommunityStatus.Passive);
        var student = await host.CreateStudentAsync();
        var now = host.Clock.GetUtcNow().UtcDateTime;

        var activeEv = await host.CreateEventAsync(active.Id, EventStatus.Published, now.AddDays(1), now.AddDays(1).AddHours(2), student.Id);
        var passiveEv = await host.CreateEventAsync(passive.Id, EventStatus.Published, now.AddDays(1), now.AddDays(1).AddHours(2), student.Id);

        var service = host.Get<IEventQueryService>();
        var events = await service.ListVisibleEventsAsync();

        var only = Assert.Single(events);
        Assert.Equal(activeEv.Id, only.Id);

        var ex = await Assert.ThrowsAsync<NotFoundException>(() => service.GetVisibleEventAsync(passiveEv.Id));
        Assert.Equal(ErrorCodes.EventNotFound, ex.Code);
    }
}

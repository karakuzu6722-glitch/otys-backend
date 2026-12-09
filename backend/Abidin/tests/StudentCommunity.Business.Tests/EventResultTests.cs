using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class EventResultTests
{
    [Fact]
    public async Task RecordResult_Completed_Succeeds_AndAudit()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var now = host.Clock.GetUtcNow().UtcDateTime;
        var ev = await host.CreateEventAsync(community.Id, EventStatus.Published, now.AddHours(1), now.AddHours(2), president.Id);
        host.Clock.Advance(TimeSpan.FromHours(3));

        var service = host.Get<IEventService>();
        var heldOn = now.AddHours(1);
        var result = await service.RecordResultAsync(
            president.Id,
            community.Id,
            ev.Id,
            new EventResultRequest(heldOn, 45, "Etkinlik verimli geçti."));

        Assert.Equal(EventStatus.Completed, result.Status);
        Assert.NotNull(result.Result);
        Assert.Equal(45, result.Result.ParticipantCount);
        Assert.Equal("Etkinlik verimli geçti.", result.Result.Summary);
        Assert.Equal(heldOn, result.Result.HeldOn);

        Assert.True(await host.Db.AuditLogs.AnyAsync(a =>
            a.ActionType == AuditActionType.EventResultRecorded && a.TargetId == ev.Id));
    }

    [Fact]
    public async Task RecordResult_NotCompleted_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var now = host.Clock.GetUtcNow().UtcDateTime;
        var ev = await host.CreateEventAsync(community.Id, EventStatus.Published, now.AddDays(1), now.AddDays(1).AddHours(2), president.Id);

        var service = host.Get<IEventService>();
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.RecordResultAsync(president.Id, community.Id, ev.Id, new EventResultRequest(now, 10, "Özet")));

        Assert.Equal(ErrorCodes.EventNotCompleted, ex.Code);
    }

    [Fact]
    public async Task RecordResult_NegativeParticipants_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var now = host.Clock.GetUtcNow().UtcDateTime;
        var ev = await host.CreateEventAsync(community.Id, EventStatus.Completed, now.AddHours(-3), now.AddHours(-1), president.Id);

        var service = host.Get<IEventService>();
        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            service.RecordResultAsync(president.Id, community.Id, ev.Id, new EventResultRequest(now.AddHours(-3), -5, "Özet")));

        Assert.Equal(ErrorCodes.ValidationFailed, ex.Code);
        Assert.Contains("participantCount", ex.Errors.Keys);
    }

    [Fact]
    public async Task RecordResult_Twice_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var now = host.Clock.GetUtcNow().UtcDateTime;
        var ev = await host.CreateEventAsync(community.Id, EventStatus.Completed, now.AddHours(-3), now.AddHours(-1), president.Id);

        var service = host.Get<IEventService>();
        await service.RecordResultAsync(president.Id, community.Id, ev.Id, new EventResultRequest(now.AddHours(-3), 20, "İlk rapor"));

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.RecordResultAsync(president.Id, community.Id, ev.Id, new EventResultRequest(now.AddHours(-3), 25, "İkinci rapor")));

        Assert.Equal(ErrorCodes.ResultAlreadyRecorded, ex.Code);
    }

    [Fact]
    public async Task RecordResult_OtherPresident_Forbidden()
    {
        await using var host = await TestHost.CreateAsync();
        var presA = await host.CreateStudentAsync();
        var presB = await host.CreateStudentAsync();
        var commA = await host.CreateCommunityAsync("Topluluk A");
        var commB = await host.CreateCommunityAsync("Topluluk B");
        await host.MakePresidentAsync(presA.Id, commA.Id);
        await host.MakePresidentAsync(presB.Id, commB.Id);

        var now = host.Clock.GetUtcNow().UtcDateTime;
        var ev = await host.CreateEventAsync(commA.Id, EventStatus.Completed, now.AddHours(-3), now.AddHours(-1), presA.Id);

        var service = host.Get<IEventService>();
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.RecordResultAsync(presB.Id, commA.Id, ev.Id, new EventResultRequest(now.AddHours(-3), 15, "Yetkisiz")));
    }
}

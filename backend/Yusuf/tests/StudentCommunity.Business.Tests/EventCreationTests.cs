using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class EventCreationTests
{
    private static EventUpsertRequest ValidRequest(TestHost host, string name = "Yapay Zeka Semineri")
    {
        var now = host.Clock.GetUtcNow().UtcDateTime;
        return new EventUpsertRequest(
            name,
            "Sektör uzmanlarıyla yapay zeka uygulamaları.",
            "Mühendislik Konferans Salonu",
            now.AddDays(2),
            now.AddDays(2).AddHours(2));
    }

    [Fact]
    public async Task Create_ApprovalDisabled_Published()
    {
        await using var host = await TestHost.CreateAsync(f => f.EventApprovalEnabled = false);
        var president = await host.CreateStudentAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var service = host.Get<IEventService>();
        var created = await service.CreateAsync(president.Id, community.Id, ValidRequest(host));

        Assert.Equal(EventStatus.Published, created.Status);
        Assert.Equal("Yayımlandı", created.StatusText);

        var audit = await host.Db.AuditLogs.SingleAsync(a =>
            a.ActionType == AuditActionType.EventCreated && a.TargetId == created.Id);
        Assert.Equal(president.Id, audit.ActorUserId);

        var detailService = host.Get<ICommunityDetailService>();
        var detail = await detailService.GetActiveDetailAsync(community.Id, student.Id);
        Assert.Contains(detail.Events, e => e.Id == created.Id);
    }

    [Fact]
    public async Task Create_ApprovalEnabled_PendingApproval_NotVisibleToStudents()
    {
        await using var host = await TestHost.CreateAsync(f => f.EventApprovalEnabled = true);
        var president = await host.CreateStudentAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var service = host.Get<IEventService>();
        var created = await service.CreateAsync(president.Id, community.Id, ValidRequest(host));

        Assert.Equal(EventStatus.PendingApproval, created.Status);
        Assert.Equal("Onay Bekliyor", created.StatusText);

        var detailService = host.Get<ICommunityDetailService>();
        var detail = await detailService.GetActiveDetailAsync(community.Id, student.Id);
        Assert.DoesNotContain(detail.Events, e => e.Id == created.Id);

        var eventQuery = host.Get<IEventQueryService>();
        var visibleEvents = await eventQuery.ListVisibleEventsAsync();
        Assert.DoesNotContain(visibleEvents, e => e.Id == created.Id);

        var presidentList = await service.ListForPresidentAsync(president.Id, community.Id);
        Assert.Contains(presidentList, e => e.Id == created.Id);
    }

    [Fact]
    public async Task Create_MissingFields_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var service = host.Get<IEventService>();
        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            service.CreateAsync(president.Id, community.Id, new EventUpsertRequest(" ", null, "", null, null)));

        Assert.Equal(ErrorCodes.ValidationFailed, ex.Code);
        Assert.Contains("name", ex.Errors.Keys);
        Assert.Contains("description", ex.Errors.Keys);
        Assert.Contains("location", ex.Errors.Keys);
        Assert.Contains("startTime", ex.Errors.Keys);
        Assert.Contains("endTime", ex.Errors.Keys);
    }

    [Fact]
    public async Task Create_StartInPast_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var now = host.Clock.GetUtcNow().UtcDateTime;
        var service = host.Get<IEventService>();

        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            service.CreateAsync(
                president.Id,
                community.Id,
                new EventUpsertRequest("Geçmiş", "Açıklama", "Salon", now.AddMinutes(-1), now.AddHours(1))));

        Assert.Equal(ErrorCodes.EventStartInPast, ex.Code);
    }

    [Fact]
    public async Task Create_EndBeforeStart_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var now = host.Clock.GetUtcNow().UtcDateTime;
        var service = host.Get<IEventService>();

        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            service.CreateAsync(
                president.Id,
                community.Id,
                new EventUpsertRequest("Ters Tarih", "Açıklama", "Salon", now.AddHours(3), now.AddHours(2))));

        Assert.Equal(ErrorCodes.EventEndBeforeStart, ex.Code);
    }

    [Fact]
    public async Task Create_PassiveCommunity_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync(status: CommunityStatus.Passive);
        await host.MakePresidentAsync(president.Id, community.Id);

        var service = host.Get<IEventService>();
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateAsync(president.Id, community.Id, ValidRequest(host)));

        Assert.Equal(ErrorCodes.CommunityPassive, ex.Code);
    }

    [Fact]
    public async Task Create_NotPresident_Forbidden()
    {
        await using var host = await TestHost.CreateAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();

        var service = host.Get<IEventService>();
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.CreateAsync(student.Id, community.Id, ValidRequest(host)));
    }
}

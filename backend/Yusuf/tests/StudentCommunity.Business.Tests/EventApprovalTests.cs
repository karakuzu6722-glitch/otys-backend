using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class EventApprovalTests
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
    public async Task Approve_Pending_Publishes_RecordsDecider()
    {
        await using var host = await TestHost.CreateAsync(f => f.EventApprovalEnabled = true);
        var admin = await host.CreateAdminAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var eventService = host.Get<IEventService>();
        var created = await eventService.CreateAsync(president.Id, community.Id, ValidRequest(host));

        var adminService = host.Get<IAdminEventService>();
        var pendingList = await adminService.ListPendingAsync();
        Assert.Single(pendingList, e => e.Id == created.Id);

        var approved = await adminService.ApproveAsync(admin.Id, created.Id);

        Assert.Equal(EventStatus.Published, approved.Status);
        Assert.Equal(host.Clock.GetUtcNow().UtcDateTime, approved.DecidedAt);

        var entity = await host.Db.Events.AsNoTracking().SingleAsync(e => e.Id == created.Id);
        Assert.Equal(admin.Id, entity.DecidedById);

        Assert.True(await host.Db.AuditLogs.AnyAsync(a =>
            a.ActionType == AuditActionType.EventApproved && a.TargetId == created.Id));
    }

    [Fact]
    public async Task Approve_NotPending_Throws()
    {
        await using var host = await TestHost.CreateAsync(f => f.EventApprovalEnabled = true);
        var admin = await host.CreateAdminAsync();
        var community = await host.CreateCommunityAsync();
        var now = host.Clock.GetUtcNow().UtcDateTime;
        var ev = await host.CreateEventAsync(community.Id, EventStatus.Published, now.AddDays(1), now.AddDays(1).AddHours(2));

        var adminService = host.Get<IAdminEventService>();
        var ex = await Assert.ThrowsAsync<ConflictException>(() => adminService.ApproveAsync(admin.Id, ev.Id));

        Assert.Equal(ErrorCodes.EventNotPending, ex.Code);
    }

    [Fact]
    public async Task Approve_FeatureDisabled_Throws()
    {
        await using var host = await TestHost.CreateAsync(f => f.EventApprovalEnabled = false);
        var admin = await host.CreateAdminAsync();
        var community = await host.CreateCommunityAsync();
        var now = host.Clock.GetUtcNow().UtcDateTime;
        var ev = await host.CreateEventAsync(community.Id, EventStatus.PendingApproval, now.AddDays(1), now.AddDays(1).AddHours(2));

        var adminService = host.Get<IAdminEventService>();
        await Assert.ThrowsAsync<FeatureDisabledException>(() => adminService.ApproveAsync(admin.Id, ev.Id));
        await Assert.ThrowsAsync<FeatureDisabledException>(() => adminService.ListPendingAsync());
    }

    [Fact]
    public async Task Reject_WithoutReason_Throws()
    {
        await using var host = await TestHost.CreateAsync(f => f.EventApprovalEnabled = true);
        var admin = await host.CreateAdminAsync();
        var community = await host.CreateCommunityAsync();
        var now = host.Clock.GetUtcNow().UtcDateTime;
        var ev = await host.CreateEventAsync(community.Id, EventStatus.PendingApproval, now.AddDays(1), now.AddDays(1).AddHours(2));

        var adminService = host.Get<IAdminEventService>();
        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() => adminService.RejectAsync(admin.Id, ev.Id, "   "));

        Assert.Equal(ErrorCodes.RejectionReasonRequired, ex.Code);
    }

    [Fact]
    public async Task Reject_StoresReasonVisibleToPresident()
    {
        await using var host = await TestHost.CreateAsync(f => f.EventApprovalEnabled = true);
        var admin = await host.CreateAdminAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var eventService = host.Get<IEventService>();
        var created = await eventService.CreateAsync(president.Id, community.Id, ValidRequest(host));

        var adminService = host.Get<IAdminEventService>();
        var rejected = await adminService.RejectAsync(admin.Id, created.Id, "Salon rezervasyonu eksik.");

        Assert.Equal(EventStatus.Rejected, rejected.Status);
        Assert.Equal("Salon rezervasyonu eksik.", rejected.RejectionReason);

        var detail = await eventService.GetForPresidentAsync(president.Id, community.Id, created.Id);
        Assert.Equal(EventStatus.Rejected, detail.Status);
        Assert.Equal("Salon rezervasyonu eksik.", detail.RejectionReason);
        Assert.NotNull(detail.DecidedAt);

        Assert.True(await host.Db.AuditLogs.AnyAsync(a =>
            a.ActionType == AuditActionType.EventRejected &&
            a.TargetId == created.Id &&
            a.Reason == "Salon rezervasyonu eksik."));
    }

    [Fact]
    public async Task Resubmit_Rejected_BecomesPending()
    {
        await using var host = await TestHost.CreateAsync(f => f.EventApprovalEnabled = true);
        var admin = await host.CreateAdminAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var eventService = host.Get<IEventService>();
        var created = await eventService.CreateAsync(president.Id, community.Id, ValidRequest(host));

        var adminService = host.Get<IAdminEventService>();
        await adminService.RejectAsync(admin.Id, created.Id, "Konum belirsiz.");

        var updatedRequest = ValidRequest(host, "Güncellenmiş Seminer");
        var resubmitted = await eventService.ResubmitAsync(president.Id, community.Id, created.Id, updatedRequest);

        Assert.Equal(EventStatus.PendingApproval, resubmitted.Status);
        Assert.Equal("Güncellenmiş Seminer", resubmitted.Name);
        Assert.Null(resubmitted.RejectionReason);
        Assert.Null(resubmitted.DecidedAt);

        Assert.True(await host.Db.AuditLogs.AnyAsync(a =>
            a.ActionType == AuditActionType.EventResubmitted && a.TargetId == created.Id));
    }

    [Fact]
    public async Task Resubmit_NotRejected_Throws()
    {
        await using var host = await TestHost.CreateAsync(f => f.EventApprovalEnabled = true);
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var eventService = host.Get<IEventService>();
        var created = await eventService.CreateAsync(president.Id, community.Id, ValidRequest(host));

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            eventService.ResubmitAsync(president.Id, community.Id, created.Id, ValidRequest(host)));

        Assert.Equal(ErrorCodes.EventNotRejected, ex.Code);
    }
}

using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class EventCorrectionTests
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
    public async Task Completed_CannotBeApprovedOrCorrected()
    {
        await using var host = await TestHost.CreateAsync(f => f.EventApprovalEnabled = true);
        var admin = await host.CreateAdminAsync();
        var community = await host.CreateCommunityAsync();
        var now = host.Clock.GetUtcNow().UtcDateTime;
        var ev = await host.CreateEventAsync(community.Id, EventStatus.Published, now.AddHours(1), now.AddHours(2));

        host.Clock.Advance(TimeSpan.FromHours(4));

        var adminService = host.Get<IAdminEventService>();
        var approveEx = await Assert.ThrowsAsync<ConflictException>(() => adminService.ApproveAsync(admin.Id, ev.Id));
        Assert.Equal(ErrorCodes.EventNotPending, approveEx.Code);

        var future = host.Clock.GetUtcNow().UtcDateTime;
        var correctEx = await Assert.ThrowsAsync<ConflictException>(() =>
            adminService.CorrectAsync(
                admin.Id,
                ev.Id,
                new EventCorrectionRequest("Yeni Ad", "Yeni Açıklama", "Yeni Salon", future.AddDays(1), future.AddDays(1).AddHours(2), "Düzeltme")));
        Assert.Equal(ErrorCodes.EventNotCorrectable, correctEx.Code);

        var cancelEx = await Assert.ThrowsAsync<ConflictException>(() =>
            adminService.CancelAsync(admin.Id, ev.Id, "İptal gerekçesi"));
        Assert.Equal(ErrorCodes.EventNotCorrectable, cancelEx.Code);
    }

    [Fact]
    public async Task Correct_Published_UpdatesFields_AndAudit()
    {
        // FR-19: EventApprovalEnabled = false iken bile düzeltme çalışır.
        await using var host = await TestHost.CreateAsync(f => f.EventApprovalEnabled = false);
        var admin = await host.CreateAdminAsync();
        var president = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var eventService = host.Get<IEventService>();
        var created = await eventService.CreateAsync(president.Id, community.Id, ValidRequest(host));

        var now = host.Clock.GetUtcNow().UtcDateTime;
        var adminService = host.Get<IAdminEventService>();
        var corrected = await adminService.CorrectAsync(
            admin.Id,
            created.Id,
            new EventCorrectionRequest(
                "Düzeltilmiş Etkinlik",
                "Güncel açıklama.",
                "B Blok Amfi",
                now.AddDays(3),
                now.AddDays(3).AddHours(2),
                "Salon değişikliği"));

        Assert.Equal("Düzeltilmiş Etkinlik", corrected.Name);
        Assert.Equal("B Blok Amfi", corrected.Location);
        Assert.Equal(EventStatus.Published, corrected.Status);

        Assert.True(await host.Db.AuditLogs.AnyAsync(a =>
            a.ActionType == AuditActionType.EventCorrected &&
            a.TargetId == created.Id &&
            a.Reason == "Salon değişikliği"));
    }

    [Fact]
    public async Task Cancel_Published_BecomesCancelled_HiddenFromStudents()
    {
        await using var host = await TestHost.CreateAsync(f => f.EventApprovalEnabled = false);
        var admin = await host.CreateAdminAsync();
        var president = await host.CreateStudentAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);

        var eventService = host.Get<IEventService>();
        var created = await eventService.CreateAsync(president.Id, community.Id, ValidRequest(host));

        var adminService = host.Get<IAdminEventService>();
        var cancelled = await adminService.CancelAsync(admin.Id, created.Id, "Hava muhalefeti");

        Assert.Equal(EventStatus.Cancelled, cancelled.Status);
        Assert.Equal("İptal Edildi", cancelled.StatusText);

        var detailService = host.Get<ICommunityDetailService>();
        var detail = await detailService.GetActiveDetailAsync(community.Id, student.Id);
        Assert.DoesNotContain(detail.Events, e => e.Id == created.Id);

        var eventQuery = host.Get<IEventQueryService>();
        await Assert.ThrowsAsync<NotFoundException>(() => eventQuery.GetVisibleEventAsync(created.Id));

        Assert.True(await host.Db.AuditLogs.AnyAsync(a =>
            a.ActionType == AuditActionType.EventCancelled &&
            a.TargetId == created.Id &&
            a.Reason == "Hava muhalefeti"));
    }
}

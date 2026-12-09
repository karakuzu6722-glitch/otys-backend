using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class DataIntegrityTests
{
    [Fact]
    public async Task DateTimes_ReadBackFromDatabase_AreUtc()
    {
        await using var host = await TestHost.CreateAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        var app = await host.CreatePendingApplicationAsync(student.Id, community.Id);

        host.Db.ChangeTracker.Clear();
        var stored = await host.Db.MembershipApplications.AsNoTracking().SingleAsync(a => a.Id == app.Id);
        var storedCommunity = await host.Db.Communities.AsNoTracking().SingleAsync(c => c.Id == community.Id);

        // API, tarihleri "Z" ekli UTC olarak döndürmeli; Kind kaybolursa istemci yerel saat sanar.
        Assert.Equal(DateTimeKind.Utc, stored.AppliedAt.Kind);
        Assert.Equal(DateTimeKind.Utc, storedCommunity.CreatedAt.Kind);
        Assert.EndsWith("Z", System.Text.Json.JsonSerializer.Serialize(stored.AppliedAt).Trim('"'));
    }

    [Fact]
    public async Task DeletingDomainEntity_Community_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var community = await host.CreateCommunityAsync();

        host.Db.Communities.Remove(community);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => host.Db.SaveChangesAsync());
        Assert.Contains("BR-07", ex.Message);
    }

    [Fact]
    public async Task DeletingDomainEntity_Membership_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        var membership = await host.AddMemberAsync(student.Id, community.Id);

        host.Db.Memberships.Remove(membership);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => host.Db.SaveChangesAsync());
        Assert.Contains("BR-07", ex.Message);
    }

    [Fact]
    public async Task DeletingDomainEntity_Event_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        var start = host.Clock.GetUtcNow().UtcDateTime.AddDays(2);
        var ev = await host.CreateEventAsync(community.Id, EventStatus.Published, start, start.AddHours(2), student.Id);

        host.Db.Events.Remove(ev);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => host.Db.SaveChangesAsync());
        Assert.Contains("BR-07", ex.Message);
    }

    [Fact]
    public async Task ModifyingAuditLog_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();

        var log = new AuditLog
        {
            ActorUserId = admin.Id,
            ActionType = AuditActionType.CommunityCreated,
            TargetEntity = "Community",
            TargetId = 1,
            Timestamp = host.Clock.GetUtcNow().UtcDateTime,
            Result = "Basarili"
        };
        host.Db.AuditLogs.Add(log);
        await host.Db.SaveChangesAsync();

        log.Details = "Değiştirildi";

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => host.Db.SaveChangesAsync());
        Assert.Contains("değiştirilemez", ex.Message);
    }

    [Fact]
    public async Task DeletingAuditLog_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();

        var log = new AuditLog
        {
            ActorUserId = admin.Id,
            ActionType = AuditActionType.CommunityCreated,
            TargetEntity = "Community",
            TargetId = 1,
            Timestamp = host.Clock.GetUtcNow().UtcDateTime,
            Result = "Basarili"
        };
        host.Db.AuditLogs.Add(log);
        await host.Db.SaveChangesAsync();

        host.Db.AuditLogs.Remove(log);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => host.Db.SaveChangesAsync());
        Assert.Contains("değiştirilemez", ex.Message);
    }

    [Fact]
    public async Task UniqueIndex_PreventsTwoPendingApplications()
    {
        await using var host = await TestHost.CreateAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();

        await host.CreatePendingApplicationAsync(student.Id, community.Id);

        host.Db.MembershipApplications.Add(new MembershipApplication
        {
            ApplicantId = student.Id,
            CommunityId = community.Id,
            AppliedAt = host.Clock.GetUtcNow().UtcDateTime,
            Status = ApplicationStatus.Pending
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => host.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task UniqueIndex_PreventsTwoActiveMemberships()
    {
        await using var host = await TestHost.CreateAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();

        await host.AddMemberAsync(student.Id, community.Id);

        host.Db.Memberships.Add(new Membership
        {
            UserId = student.Id,
            CommunityId = community.Id,
            AcademicTermId = host.DefaultTermId,
            StartDate = host.Clock.GetUtcNow().UtcDateTime,
            Status = MembershipStatus.Active
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => host.Db.SaveChangesAsync());
    }

    [Fact]
    public async Task UniqueIndex_PreventsTwoActivePresidentsPerCommunity()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var student1 = await host.CreateStudentAsync();
        var student2 = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();

        await host.MakePresidentAsync(student1.Id, community.Id, admin.Id);

        host.Db.PresidentAssignments.Add(new PresidentAssignment
        {
            UserId = student2.Id,
            CommunityId = community.Id,
            AssignedById = admin.Id,
            StartDate = host.Clock.GetUtcNow().UtcDateTime,
            Status = AssignmentStatus.Active
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => host.Db.SaveChangesAsync());
    }
}

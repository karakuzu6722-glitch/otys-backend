using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Services;
using StudentCommunity.Business.Tests.Infrastructure;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Tests;

public class ApplicationDecisionTests
{
    [Fact]
    public async Task Approve_CreatesActiveMembershipWithCurrentTerm_AndAudit()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);
        var app = await host.CreatePendingApplicationAsync(student.Id, community.Id);
        var service = host.Get<IApplicationService>();

        var result = await service.ApproveAsync(president.Id, community.Id, app.Id);

        Assert.Equal(ApplicationStatus.Approved, result.Status);
        Assert.Equal("Onaylandı", result.StatusText);
        Assert.NotNull(result.DecidedAt);

        var membership = await host.Db.Memberships
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.UserId == student.Id && m.CommunityId == community.Id);
        Assert.NotNull(membership);
        Assert.Equal(MembershipStatus.Active, membership.Status);
        Assert.Equal(host.DefaultTermId, membership.AcademicTermId);
        Assert.Equal(app.Id, membership.SourceApplicationId);

        var audit = await host.Db.AuditLogs
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.ActionType == AuditActionType.ApplicationApproved && l.TargetId == app.Id);
        Assert.NotNull(audit);
        Assert.Equal(president.Id, audit.ActorUserId);
    }

    [Fact]
    public async Task Approve_AlreadyDecided_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);
        var app = await host.CreatePendingApplicationAsync(student.Id, community.Id);
        var service = host.Get<IApplicationService>();

        await service.ApproveAsync(president.Id, community.Id, app.Id);

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.ApproveAsync(president.Id, community.Id, app.Id));
        Assert.Equal(ErrorCodes.ApplicationAlreadyDecided, ex.Code);
    }

    [Fact]
    public async Task Approve_ApplicantBecameMemberViaPresidency_ThrowsConflict_NoSecondMembership()
    {
        await using var host = await TestHost.CreateAsync();
        var admin = await host.CreateAdminAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        var app = await host.CreatePendingApplicationAsync(student.Id, community.Id);

        // BR-10: Üyesi olmayan başkansız topluluğa atanan başkan için otomatik üyelik açılır.
        await host.Get<ICommunityAdminService>().AssignPresidentAsync(admin.Id, community.Id, student.Id);

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            host.Get<IApplicationService>().ApproveAsync(student.Id, community.Id, app.Id));
        Assert.Equal(ErrorCodes.ApplicantAlreadyMember, ex.Code);

        host.Db.ChangeTracker.Clear();
        var activeMemberships = await host.Db.Memberships.CountAsync(m =>
            m.UserId == student.Id && m.CommunityId == community.Id && m.Status == MembershipStatus.Active);
        Assert.Equal(1, activeMemberships);
        var stored = await host.Db.MembershipApplications.SingleAsync(a => a.Id == app.Id);
        Assert.Equal(ApplicationStatus.Pending, stored.Status);
    }

    [Fact]
    public async Task Approve_ByOtherCommunityPresident_Forbidden()
    {
        await using var host = await TestHost.CreateAsync();
        var presidentA = await host.CreateStudentAsync();
        var student = await host.CreateStudentAsync();
        var communityA = await host.CreateCommunityAsync("A");
        var communityB = await host.CreateCommunityAsync("B");
        await host.MakePresidentAsync(presidentA.Id, communityA.Id);
        var appB = await host.CreatePendingApplicationAsync(student.Id, communityB.Id);
        var service = host.Get<IApplicationService>();

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.ApproveAsync(presidentA.Id, communityB.Id, appB.Id));
    }

    [Fact]
    public async Task Approve_CommunityWithoutPresident_Forbidden_StaysPending()
    {
        await using var host = await TestHost.CreateAsync();
        var someone = await host.CreateStudentAsync();
        var applicant = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        var app = await host.CreatePendingApplicationAsync(applicant.Id, community.Id);
        var service = host.Get<IApplicationService>();

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.ApproveAsync(someone.Id, community.Id, app.Id));

        var unchanged = await host.Db.MembershipApplications.AsNoTracking().FirstAsync(a => a.Id == app.Id);
        Assert.Equal(ApplicationStatus.Pending, unchanged.Status);
    }

    [Fact]
    public async Task Approve_PassiveCommunity_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);
        var app = await host.CreatePendingApplicationAsync(student.Id, community.Id);

        community.Status = CommunityStatus.Passive;
        await host.Db.SaveChangesAsync();

        var service = host.Get<IApplicationService>();
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.ApproveAsync(president.Id, community.Id, app.Id));
        Assert.Equal(ErrorCodes.CommunityPassiveCannotEvaluate, ex.Code);
    }

    [Fact]
    public async Task Approve_NoTermCoversToday_UsesLastTerm_AndWritesWarningAudit()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);
        var app = await host.CreatePendingApplicationAsync(student.Id, community.Id);

        // Hiçbir dönemin kapsamadığı bir tarihe ilerle (2027-08-15).
        host.Clock.SetUtcNow(new DateTimeOffset(2027, 8, 15, 10, 0, 0, TimeSpan.Zero));

        var service = host.Get<IApplicationService>();
        await service.ApproveAsync(president.Id, community.Id, app.Id);

        var membership = await host.Db.Memberships
            .AsNoTracking()
            .FirstAsync(m => m.UserId == student.Id && m.CommunityId == community.Id);
        Assert.Equal(host.DefaultTermId, membership.AcademicTermId);

        var fallbackAudit = await host.Db.AuditLogs
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.ActionType == AuditActionType.AcademicTermFallback);
        Assert.NotNull(fallbackAudit);
        Assert.Equal("Uyari", fallbackAudit.Result);
    }

    [Fact]
    public async Task Reject_WithoutReason_Throws()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);
        var app = await host.CreatePendingApplicationAsync(student.Id, community.Id);
        var service = host.Get<IApplicationService>();

        var ex = await Assert.ThrowsAsync<ValidationFailedException>(() =>
            service.RejectAsync(president.Id, community.Id, app.Id, "   "));
        Assert.Equal(ErrorCodes.RejectionReasonRequired, ex.Code);
        Assert.True(ex.Errors.ContainsKey("reason"));
    }

    [Fact]
    public async Task Reject_WithReason_StoresReasonDeciderAndTime_AndAudit()
    {
        await using var host = await TestHost.CreateAsync();
        var president = await host.CreateStudentAsync();
        var student = await host.CreateStudentAsync();
        var community = await host.CreateCommunityAsync();
        await host.MakePresidentAsync(president.Id, community.Id);
        var app = await host.CreatePendingApplicationAsync(student.Id, community.Id);
        var service = host.Get<IApplicationService>();

        var result = await service.RejectAsync(president.Id, community.Id, app.Id, "  Kriterler karşılanmadı  ");

        Assert.Equal(ApplicationStatus.Rejected, result.Status);
        Assert.Equal("Kriterler karşılanmadı", result.RejectionReason);
        Assert.Equal(host.Clock.GetUtcNow().UtcDateTime, result.DecidedAt);

        var entity = await host.Db.MembershipApplications.AsNoTracking().FirstAsync(a => a.Id == app.Id);
        Assert.Equal(president.Id, entity.DecidedById);

        var audit = await host.Db.AuditLogs
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.ActionType == AuditActionType.ApplicationRejected && l.TargetId == app.Id);
        Assert.NotNull(audit);
        Assert.Equal("Kriterler karşılanmadı", audit.Reason);
    }
}

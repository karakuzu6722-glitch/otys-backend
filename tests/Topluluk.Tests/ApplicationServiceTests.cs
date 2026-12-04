using Microsoft.EntityFrameworkCore;
using Topluluk.Business.Common;
using Topluluk.Business.Services;
using Topluluk.DataAccess;
using Topluluk.Entities.Membership;
using Topluluk.Entities.Shared;

namespace Topluluk.Tests;

/// <summary>TC-03 (FR-04, FR-05), TC-04 (FR-10, FR-11), TC-15 (iş kuralları ve veri bütünlüğü).</summary>
public sealed class ApplicationServiceTests : IDisposable
{
    private readonly TestDb _testDb = new();
    private readonly FixedTime _time = new(TestDb.Now);

    public void Dispose() => _testDb.Dispose();

    private Actor As(int userId, string[] roles) => new(_testDb.NewContext(), _time, userId, roles);
    private Actor Ece => As(Ids.StudentEce, Actor.Student);
    private Actor Mehmet => As(Ids.StudentMehmet, Actor.Student);
    private Actor PresidentA => As(Ids.PresidentA, Actor.President);
    private Actor PresidentB => As(Ids.PresidentB, Actor.President);
    private AppDbContext Db => _testDb.NewContext();

    private async Task<int> ApplyAsync(Actor actor, int communityId) =>
        (await actor.Applications.ApplyAsync(communityId)).Id;

    private static async Task<T> AssertThrows<T>(Func<Task> act, string message) where T : AppException
    {
        var ex = await Assert.ThrowsAsync<T>(act);
        Assert.Equal(message, ex.Message);
        return ex;
    }

    // ---------- FR-04 ----------

    [Fact]
    public async Task Apply_ToActiveCommunity_SavesPendingWithDateAndMessage()
    {
        var result = await Ece.Applications.ApplyAsync(Ids.CommunityA);

        Assert.Equal(Messages.ApplicationReceived, result.Message);
        var saved = await Db.MembershipApplications.SingleAsync();
        Assert.Equal(ApplicationStatus.Pending, saved.Status);
        Assert.Equal(TestDb.Now.UtcDateTime, saved.AppliedAt);
        Assert.Equal(Ids.StudentEce, saved.ApplicantId);
        Assert.Null(saved.DecidedById);
    }

    [Fact]
    public async Task Apply_WhenPendingExists_RejectsAndDoesNotCreateSecond()
    {
        await ApplyAsync(Ece, Ids.CommunityA);

        await AssertThrows<BusinessRuleException>(() => Ece.Applications.ApplyAsync(Ids.CommunityA), Messages.DuplicateApplication);
        Assert.Equal(1, await Db.MembershipApplications.CountAsync());
    }

    [Fact]
    public async Task Apply_WhenActiveMember_Rejects()
    {
        var id = await ApplyAsync(Ece, Ids.CommunityA);
        await PresidentA.Applications.ApproveAsync(id);

        await AssertThrows<BusinessRuleException>(() => Ece.Applications.ApplyAsync(Ids.CommunityA), Messages.DuplicateApplication);
        Assert.Equal(1, await Db.MembershipApplications.CountAsync());
    }

    [Fact]
    public async Task Apply_ToPassiveCommunity_Rejects()
    {
        await AssertThrows<BusinessRuleException>(() => Ece.Applications.ApplyAsync(Ids.PassiveC),
            Messages.CommunityNotAcceptingApplications);
        Assert.Empty(await Db.MembershipApplications.ToListAsync());
    }

    [Fact]
    public async Task Apply_AfterRejection_IsAllowedImmediately()
    {
        var id = await ApplyAsync(Ece, Ids.CommunityA);
        await PresidentA.Applications.RejectAsync(id, "Kontenjan dolu");

        var again = await Ece.Applications.ApplyAsync(Ids.CommunityA);

        Assert.Equal(ApplicationStatus.Pending, again.Status);
        Assert.Equal(2, await Db.MembershipApplications.CountAsync());
    }

    [Fact]
    public async Task Apply_PresidentKeepsStudentRole_CanApplyToOtherCommunity()
    {
        var result = await PresidentA.Applications.ApplyAsync(Ids.CommunityB);
        Assert.Equal(Messages.ApplicationReceived, result.Message);
    }

    [Fact]
    public async Task Apply_UnknownCommunity_NotFound()
    {
        await AssertThrows<NotFoundException>(() => Ece.Applications.ApplyAsync(999), Messages.CommunityNotFound);
    }

    [Fact]
    public async Task Apply_DatabaseError_RollsBackWithTurkishMessage()
    {
        var actor = new Actor(_testDb.NewContext(new FailingSaveInterceptor()), _time, Ids.StudentEce, Actor.Student);

        var ex = await AssertThrows<TechnicalException>(() => actor.Applications.ApplyAsync(Ids.CommunityA),
            Messages.ApplicationTechnicalError);

        Assert.IsType<DbUpdateException>(ex.InnerException); // teknik ayrıntı yalnızca iç hatada
        Assert.Empty(await Db.MembershipApplications.ToListAsync());
    }

    [Fact]
    public async Task Database_SecondPendingForSameStudentAndCommunity_IsBlockedByFilteredUniqueIndex()
    {
        await using var db = Db;
        db.MembershipApplications.AddRange(
            new MembershipApplication { ApplicantId = Ids.StudentEce, CommunityId = Ids.CommunityA, AppliedAt = TestDb.Now.UtcDateTime },
            new MembershipApplication { ApplicantId = Ids.StudentEce, CommunityId = Ids.CommunityA, AppliedAt = TestDb.Now.UtcDateTime });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    // ---------- FR-05 ----------

    [Fact]
    public async Task Mine_Empty_ReturnsMessage()
    {
        var result = await Ece.Applications.GetMineAsync();

        Assert.Empty(result.Items);
        Assert.Equal(Messages.NoApplicationsYet, result.Message);
    }

    [Fact]
    public async Task Mine_ShowsStatusAndOnlyRejectedHaveDecisionDateAndReason()
    {
        var pending = await ApplyAsync(Ece, Ids.ChairlessD);
        var approved = await ApplyAsync(Ece, Ids.CommunityA);
        await PresidentA.Applications.ApproveAsync(approved);
        var rejected = await ApplyAsync(Ece, Ids.CommunityB);
        await PresidentB.Applications.RejectAsync(rejected, "  Kontenjan dolu  ");
        await ApplyAsync(Mehmet, Ids.CommunityA); // başkasının başvurusu listede görünmez

        var result = await Ece.Applications.GetMineAsync();

        Assert.Null(result.Message);
        Assert.Equal(3, result.Items.Count);
        var p = result.Items.Single(i => i.Id == pending);
        Assert.Equal(("Tiyatro Topluluğu", ApplicationStatus.Pending, (DateTime?)null, (string?)null),
            (p.CommunityName, p.Status, p.DecidedAt, p.RejectionReason));
        var a = result.Items.Single(i => i.Id == approved);
        Assert.Equal((ApplicationStatus.Approved, (DateTime?)null, (string?)null), (a.Status, a.DecidedAt, a.RejectionReason));
        var r = result.Items.Single(i => i.Id == rejected);
        Assert.Equal(ApplicationStatus.Rejected, r.Status);
        Assert.Equal("Kontenjan dolu", r.RejectionReason);
        Assert.Equal(TestDb.Now.UtcDateTime, r.DecidedAt);
        Assert.Equal(TestDb.Now.UtcDateTime, r.AppliedAt);
    }

    [Fact]
    public async Task MineById_OtherStudentsApplication_Forbidden()
    {
        var id = await ApplyAsync(Ece, Ids.CommunityA);
        await PresidentA.Applications.RejectAsync(id, "Gizli gerekçe");

        await Assert.ThrowsAsync<ForbiddenException>(() => Mehmet.Applications.GetMineByIdAsync(id));
        Assert.Equal("Gizli gerekçe", (await Ece.Applications.GetMineByIdAsync(id)).RejectionReason);
    }

    // ---------- FR-10 ----------

    [Fact]
    public async Task Pending_ListedOldestFirstWithStudentFields()
    {
        var first = await ApplyAsync(Mehmet, Ids.CommunityA);
        _time.Now = TestDb.Now.AddMinutes(5);
        var second = await ApplyAsync(Ece, Ids.CommunityA);
        _time.Now = TestDb.Now.AddMinutes(10);
        var third = await ApplyAsync(PresidentB, Ids.CommunityA);
        await ApplyAsync(Ece, Ids.CommunityB); // başka topluluk

        var result = await PresidentA.Applications.GetPendingAsync(Ids.CommunityA);

        Assert.Null(result.Message);
        Assert.Equal([first, second, third], result.Items.Select(i => i.Id));
        var m = result.Items[0];
        Assert.Equal(("Mehmet Kaya", "1234567890", "Mühendislik Fakültesi", "Bilgisayar Mühendisliği"),
            (m.FullName, m.StudentNumber, m.Faculty, m.Department));
    }

    [Fact]
    public async Task Pending_Empty_ReturnsMessage()
    {
        var result = await PresidentA.Applications.GetPendingAsync(Ids.CommunityA);

        Assert.Empty(result.Items);
        Assert.Equal(Messages.NoPendingApplications, result.Message);
    }

    [Fact]
    public async Task Pending_OtherCommunitysPresident_Forbidden()
    {
        await Assert.ThrowsAsync<ForbiddenException>(() => PresidentB.Applications.GetPendingAsync(Ids.CommunityA));
    }

    [Fact]
    public async Task Pending_ChairlessCommunity_KeptAndShownToNewPresidentInSameOrder()
    {
        var first = await ApplyAsync(Ece, Ids.ChairlessD);
        _time.Now = TestDb.Now.AddMinutes(1);
        var second = await ApplyAsync(PresidentB, Ids.ChairlessD);

        await Assert.ThrowsAsync<ForbiddenException>(() => PresidentA.Applications.GetPendingAsync(Ids.ChairlessD));

        // Süper Admin Mehmet'i başkan atar (Burak'ın FR-15 akışının taklidi).
        await using (var db = Db)
        {
            db.PresidentAssignments.Add(new PresidentAssignment { UserId = Ids.StudentMehmet, CommunityId = Ids.ChairlessD, StartDate = TestDb.Now.UtcDateTime });
            await db.SaveChangesAsync();
        }
        var newPresident = As(Ids.StudentMehmet, Actor.President);

        var result = await newPresident.Applications.GetPendingAsync(Ids.ChairlessD);
        Assert.Equal([first, second], result.Items.Select(i => i.Id));
        Assert.Equal("Ece Yılmaz", result.Items[0].FullName);
    }

    // ---------- FR-11 ----------

    [Fact]
    public async Task Approve_SetsDecision_CreatesActiveMembershipInCurrentTerm_AndLogs()
    {
        var id = await ApplyAsync(Ece, Ids.CommunityA);
        _time.Now = TestDb.Now.AddHours(1);

        var result = await PresidentA.Applications.ApproveAsync(id);

        Assert.Equal(ApplicationStatus.Approved, result.Status);
        await using var db = Db;
        var app = await db.MembershipApplications.SingleAsync(a => a.Id == id);
        Assert.Equal((ApplicationStatus.Approved, Ids.PresidentA, _time.Now.UtcDateTime),
            (app.Status, app.DecidedById, app.DecidedAt!.Value));
        var membership = await db.Memberships.SingleAsync(m => m.UserId == Ids.StudentEce);
        Assert.Equal((Ids.CommunityA, Ids.CurrentTerm, MembershipStatus.Active, (int?)id, _time.Now.UtcDateTime),
            (membership.CommunityId, membership.AcademicTermId, membership.Status, membership.ApplicationId, membership.StartDate));
        var log = await db.AuditLogs.SingleAsync();
        Assert.Equal((Ids.PresidentA, AuditActions.ApplicationApproved, nameof(MembershipApplication), id, _time.Now.UtcDateTime),
            (log.UserId, log.Action, log.TargetEntity, log.TargetId, log.Timestamp));
    }

    [Fact]
    public async Task Approve_NoTermCoversToday_LinksToLastTermAndLogsWarning()
    {
        _time.Now = new DateTimeOffset(2027, 3, 1, 9, 0, 0, TimeSpan.Zero); // iki dönemin de dışında
        var id = await ApplyAsync(Ece, Ids.CommunityA);

        await PresidentA.Applications.ApproveAsync(id);

        await using var db = Db;
        Assert.Equal(Ids.CurrentTerm, (await db.Memberships.SingleAsync(m => m.UserId == Ids.StudentEce)).AcademicTermId);
        var warning = await db.AuditLogs.SingleAsync(l => l.Action == AuditActions.MembershipTermWarning);
        Assert.Equal(("Uyarı", id), (warning.Result, warning.TargetId));
        Assert.Contains("2026-2027 Güz", warning.Reason);
        Assert.Single(db.AuditLogs.Where(l => l.Action == AuditActions.ApplicationApproved));
    }

    [Fact]
    public async Task Approve_TermBoundaryUsesTurkeyDate()
    {
        // 2027-01-31 21:30 UTC = 2027-02-01 00:30 Türkiye: dönem bitmiştir → son döneme bağlanır, uyarı yazılır.
        _time.Now = new DateTimeOffset(2027, 1, 31, 21, 30, 0, TimeSpan.Zero);
        var id = await ApplyAsync(Ece, Ids.CommunityA);

        await PresidentA.Applications.ApproveAsync(id);

        Assert.Single(Db.AuditLogs.Where(l => l.Action == AuditActions.MembershipTermWarning));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Reject_WithoutReason_NotSaved(string? reason)
    {
        var id = await ApplyAsync(Ece, Ids.CommunityA);

        await AssertThrows<ValidationException>(() => PresidentA.Applications.RejectAsync(id, reason), Messages.RejectionReasonRequired);

        Assert.Equal(ApplicationStatus.Pending, (await Db.MembershipApplications.SingleAsync()).Status);
        Assert.Empty(await Db.AuditLogs.ToListAsync());
    }

    [Fact]
    public async Task Reject_ReasonOver500Chars_NotSaved()
    {
        var id = await ApplyAsync(Ece, Ids.CommunityA);

        await AssertThrows<ValidationException>(() => PresidentA.Applications.RejectAsync(id, new string('a', 501)),
            Messages.RejectionReasonTooLong);
        await PresidentA.Applications.RejectAsync(id, new string('a', 500)); // sınır değeri kabul edilir
    }

    [Fact]
    public async Task Reject_WithReason_SavesDecisionAndLogsWithReason()
    {
        var id = await ApplyAsync(Ece, Ids.CommunityA);

        var result = await PresidentA.Applications.RejectAsync(id, "Kontenjan dolu");

        Assert.Equal(ApplicationStatus.Rejected, result.Status);
        await using var db = Db;
        var app = await db.MembershipApplications.SingleAsync();
        Assert.Equal((Ids.PresidentA, "Kontenjan dolu"), (app.DecidedById, app.RejectionReason));
        Assert.NotNull(app.DecidedAt);
        Assert.Empty(await db.Memberships.Where(m => m.UserId == Ids.StudentEce).ToListAsync());
        var log = await db.AuditLogs.SingleAsync();
        Assert.Equal((Ids.PresidentA, AuditActions.ApplicationRejected, id, "Kontenjan dolu", TestDb.Now.UtcDateTime),
            (log.UserId, log.Action, log.TargetId, log.Reason, log.Timestamp));
    }

    [Fact]
    public async Task Decide_AlreadyDecided_Rejected()
    {
        var id = await ApplyAsync(Ece, Ids.CommunityA);
        await PresidentA.Applications.ApproveAsync(id);

        await AssertThrows<BusinessRuleException>(() => PresidentA.Applications.RejectAsync(id, "Geç kaldı"), Messages.ApplicationAlreadyDecided);
        await AssertThrows<BusinessRuleException>(() => PresidentA.Applications.ApproveAsync(id), Messages.ApplicationAlreadyDecided);
        Assert.Single(Db.Memberships.Where(m => m.UserId == Ids.StudentEce));
    }

    [Fact]
    public async Task Decide_ConcurrentSessions_OnlyFirstDecisionWins()
    {
        var id = await ApplyAsync(Ece, Ids.CommunityA);
        var staleSession = PresidentA;
        await staleSession.Db.MembershipApplications.FindAsync(id); // bu oturum başvuruyu "Beklemede" iken açtı

        await PresidentA.Applications.ApproveAsync(id); // başka oturum önce onayladı

        await AssertThrows<BusinessRuleException>(() => staleSession.Applications.RejectAsync(id, "Uygun değil"),
            Messages.ApplicationAlreadyDecided);
        await using var db = Db;
        Assert.Equal(ApplicationStatus.Approved, (await db.MembershipApplications.SingleAsync()).Status);
        Assert.Single(db.AuditLogs);
    }

    [Fact]
    public async Task Decide_PassiveCommunity_NotSaved()
    {
        var id = await ApplyAsync(Ece, Ids.CommunityA);
        await using (var db = Db)
        {
            (await db.Communities.FindAsync(Ids.CommunityA))!.Status = CommunityStatus.Passive;
            await db.SaveChangesAsync();
        }

        await AssertThrows<BusinessRuleException>(() => PresidentA.Applications.ApproveAsync(id), Messages.CommunityPassiveCannotDecide);
        await AssertThrows<BusinessRuleException>(() => PresidentA.Applications.RejectAsync(id, "x"), Messages.CommunityPassiveCannotDecide);
        Assert.Equal(ApplicationStatus.Pending, (await Db.MembershipApplications.SingleAsync()).Status);
    }

    [Fact]
    public async Task Decide_OtherCommunitysPresident_Forbidden()
    {
        var id = await ApplyAsync(Ece, Ids.CommunityA);

        await Assert.ThrowsAsync<ForbiddenException>(() => PresidentB.Applications.ApproveAsync(id));
        await Assert.ThrowsAsync<ForbiddenException>(() => PresidentB.Applications.RejectAsync(id, "x"));
        Assert.Equal(ApplicationStatus.Pending, (await Db.MembershipApplications.SingleAsync()).Status);
    }

    [Fact]
    public async Task Decide_PresidentRoleWithoutActiveAssignment_Forbidden()
    {
        var id = await ApplyAsync(Ece, Ids.CommunityA);
        await using (var db = Db)
        {
            (await db.PresidentAssignments.SingleAsync(a => a.UserId == Ids.PresidentA)).Status = "Pasif";
            await db.SaveChangesAsync();
        }

        await Assert.ThrowsAsync<ForbiddenException>(() => PresidentA.Applications.ApproveAsync(id)); // BR-09
    }

    [Fact]
    public async Task Decide_ChairlessCommunity_NobodyCanDecide_StaysPending()
    {
        var id = await ApplyAsync(Ece, Ids.ChairlessD);

        await Assert.ThrowsAsync<ForbiddenException>(() => PresidentA.Applications.ApproveAsync(id));
        await Assert.ThrowsAsync<ForbiddenException>(() => PresidentB.Applications.RejectAsync(id, "x"));
        await Assert.ThrowsAsync<ForbiddenException>(() => Mehmet.Applications.ApproveAsync(id));
        Assert.Equal(ApplicationStatus.Pending, (await Db.MembershipApplications.SingleAsync()).Status);
    }

    [Fact]
    public async Task Database_RejectedWithoutReason_IsBlockedByCheckConstraint()
    {
        await using var db = Db;
        db.MembershipApplications.Add(new MembershipApplication
        {
            ApplicantId = Ids.StudentEce, CommunityId = Ids.CommunityA, AppliedAt = TestDb.Now.UtcDateTime,
            Status = ApplicationStatus.Rejected, DecidedById = Ids.PresidentA, DecidedAt = TestDb.Now.UtcDateTime,
            RejectionReason = "  ",
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Database_UnknownStatus_IsBlockedByCheckConstraint()
    {
        await using var db = Db;
        db.MembershipApplications.Add(new MembershipApplication
        {
            ApplicantId = Ids.StudentEce, CommunityId = Ids.CommunityA, AppliedAt = TestDb.Now.UtcDateTime, Status = "Silindi",
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}

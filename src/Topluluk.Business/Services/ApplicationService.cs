using Microsoft.EntityFrameworkCore;
using Topluluk.Business.Abstractions;
using Topluluk.Business.Common;
using Topluluk.Business.Dtos;
using Topluluk.DataAccess;
using Topluluk.Entities.Membership;
using Topluluk.Entities.Shared;

namespace Topluluk.Business.Services;

/// <summary>FR-04, FR-05, FR-10, FR-11.</summary>
public class ApplicationService(
    AppDbContext db,
    ICurrentUser currentUser,
    ICommunityAccessGuard accessGuard,
    IAuditLogger audit,
    IApplicationLimitPolicy limitPolicy,
    MembershipService membershipService,
    TimeProvider time)
{
    public const int MaxRejectionReasonLength = 500;

    private int UserId => currentUser.UserId ?? throw new ForbiddenException();

    // FR-04
    public async Task<ApplicationCreatedDto> ApplyAsync(int communityId, CancellationToken ct = default)
    {
        var userId = UserId;
        var communityStatus = await db.Communities.AsNoTracking()
            .Where(c => c.Id == communityId).Select(c => c.Status).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException(Messages.CommunityNotFound);

        if (communityStatus != CommunityStatus.Active)
            throw new BusinessRuleException(Messages.CommunityNotAcceptingApplications); // BR-06

        if (await HasPendingOrActiveAsync(userId, communityId, ct))
            throw new BusinessRuleException(Messages.DuplicateApplication); // BR-01

        await limitPolicy.EnsureCanApplyAsync(userId, ct); // FR-21 genişleme noktası

        var application = new MembershipApplication
        {
            ApplicantId = userId,
            CommunityId = communityId,
            AppliedAt = time.GetUtcNow().UtcDateTime,
            Status = ApplicationStatus.Pending,
        };
        db.MembershipApplications.Add(application);

        try
        {
            await db.SaveChangesAsync(ct); // tek SaveChanges = tek transaction; hata olursa hiçbir şey yazılmaz
        }
        catch (DbUpdateException ex)
        {
            db.ChangeTracker.Clear();
            // Kontrol ile kayıt arasındaki yarışı filtreli benzersiz indeks yakalar.
            if (await HasPendingOrActiveAsync(userId, communityId, ct))
                throw new BusinessRuleException(Messages.DuplicateApplication);
            throw new TechnicalException(Messages.ApplicationTechnicalError, ex); // UC-01 5a
        }

        return new ApplicationCreatedDto(application.Id, communityId, application.Status, application.AppliedAt,
            Messages.ApplicationReceived);
    }

    // FR-05
    public async Task<ListResult<MyApplicationDto>> GetMineAsync(CancellationToken ct = default)
    {
        var userId = UserId;
        var items = await ProjectForApplicant(db.MembershipApplications.Where(a => a.ApplicantId == userId)
                .OrderByDescending(a => a.AppliedAt).ThenByDescending(a => a.Id))
            .ToListAsync(ct);
        return new ListResult<MyApplicationDto>(items, items.Count == 0 ? Messages.NoApplicationsYet : null);
    }

    // FR-05 — KVKK: yalnızca sahibi görür.
    public async Task<MyApplicationDto> GetMineByIdAsync(int applicationId, CancellationToken ct = default)
    {
        var userId = UserId;
        var ownerId = await db.MembershipApplications.AsNoTracking()
            .Where(a => a.Id == applicationId).Select(a => (int?)a.ApplicantId).FirstOrDefaultAsync(ct)
            ?? throw new NotFoundException(Messages.ApplicationNotFound);
        if (ownerId != userId)
            throw new ForbiddenException();

        return await ProjectForApplicant(db.MembershipApplications.Where(a => a.Id == applicationId)).FirstAsync(ct);
    }

    // FR-10
    public async Task<ListResult<PendingApplicationDto>> GetPendingAsync(int communityId, CancellationToken ct = default)
    {
        await EnsureCommunityExistsAsync(communityId, ct);
        if (!await accessGuard.IsActivePresidentAsync(communityId, ct))
            throw new ForbiddenException(); // BR-02, BR-10 (başkansız toplulukta kimse göremez)

        var items = await db.MembershipApplications.AsNoTracking()
            .Where(a => a.CommunityId == communityId && a.Status == ApplicationStatus.Pending)
            .OrderBy(a => a.AppliedAt).ThenBy(a => a.Id)
            .Select(a => new PendingApplicationDto(
                a.Id,
                a.Applicant.FullName,
                a.Applicant.StudentNumber,
                a.Applicant.Department!.Faculty.Name,
                a.Applicant.Department!.Name,
                a.AppliedAt))
            .ToListAsync(ct);
        return new ListResult<PendingApplicationDto>(items, items.Count == 0 ? Messages.NoPendingApplications : null);
    }

    // FR-11
    public Task<DecisionResultDto> ApproveAsync(int applicationId, CancellationToken ct = default) =>
        DecideAsync(applicationId, approve: true, reason: null, ct);

    // FR-11
    public Task<DecisionResultDto> RejectAsync(int applicationId, string? reason, CancellationToken ct = default) =>
        DecideAsync(applicationId, approve: false, reason, ct);

    private async Task<DecisionResultDto> DecideAsync(int applicationId, bool approve, string? reason, CancellationToken ct)
    {
        var userId = UserId;
        var application = await db.MembershipApplications
            .Include(a => a.Community)
            .FirstOrDefaultAsync(a => a.Id == applicationId, ct)
            ?? throw new NotFoundException(Messages.ApplicationNotFound);

        // Pasif kontrolü yetkiden önce: pasife almada başkanlık ataması da sona erdiği için (BR-11)
        // aksi halde başkan anlamlı uyarı yerine 403 görürdü (FR-11, AK-11).
        if (application.Community.Status != CommunityStatus.Active)
            throw new BusinessRuleException(Messages.CommunityPassiveCannotDecide);

        if (!await accessGuard.IsActivePresidentAsync(application.CommunityId, ct))
            throw new ForbiddenException(); // BR-02; başkansız toplulukta başvuru Beklemede kalır (BR-10)

        if (application.Status != ApplicationStatus.Pending)
            throw new BusinessRuleException(Messages.ApplicationAlreadyDecided);

        var trimmedReason = reason?.Trim();
        if (!approve)
        {
            if (string.IsNullOrEmpty(trimmedReason))
                throw new ValidationException(Messages.RejectionReasonRequired);
            if (trimmedReason.Length > MaxRejectionReasonLength)
                throw new ValidationException(Messages.RejectionReasonTooLong);
        }

        var now = time.GetUtcNow().UtcDateTime;
        application.Status = approve ? ApplicationStatus.Approved : ApplicationStatus.Rejected;
        application.DecidedById = userId;
        application.DecidedAt = now;

        if (approve)
        {
            await membershipService.AddFromApplicationAsync(application, userId, now, ct);
            audit.Add(userId, AuditActions.ApplicationApproved, nameof(MembershipApplication), application.Id, "Başarılı");
        }
        else
        {
            application.RejectionReason = trimmedReason;
            audit.Add(userId, AuditActions.ApplicationRejected, nameof(MembershipApplication), application.Id, "Başarılı",
                trimmedReason);
        }

        try
        {
            await db.SaveChangesAsync(ct); // karar + üyelik + günlük: tek SaveChanges, tek transaction
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new BusinessRuleException(Messages.ApplicationAlreadyDecided); // başka oturum az önce karar verdi
        }
        catch (DbUpdateException ex)
        {
            db.ChangeTracker.Clear();
            throw new TechnicalException(Messages.TechnicalError, ex);
        }

        return new DecisionResultDto(application.Id, application.Status, now,
            approve ? Messages.ApplicationApproved : Messages.ApplicationRejected);
    }

    private async Task<bool> HasPendingOrActiveAsync(int userId, int communityId, CancellationToken ct) =>
        await db.MembershipApplications.AnyAsync(a =>
            a.ApplicantId == userId && a.CommunityId == communityId && a.Status == ApplicationStatus.Pending, ct)
        || await db.Memberships.AnyAsync(m =>
            m.UserId == userId && m.CommunityId == communityId && m.Status == MembershipStatus.Active, ct);

    private async Task EnsureCommunityExistsAsync(int communityId, CancellationToken ct)
    {
        if (!await db.Communities.AnyAsync(c => c.Id == communityId, ct))
            throw new NotFoundException(Messages.CommunityNotFound);
    }

    private static IQueryable<MyApplicationDto> ProjectForApplicant(IQueryable<MembershipApplication> query) =>
        query.AsNoTracking().Select(a => new MyApplicationDto(
            a.Id,
            a.CommunityId,
            a.Community.Name,
            a.AppliedAt,
            a.Status,
            a.Status == ApplicationStatus.Rejected ? a.DecidedAt : null,
            a.Status == ApplicationStatus.Rejected ? a.RejectionReason : null));
}

public static class AuditActions
{
    public const string ApplicationApproved = "UyelikBasvurusuKabul";
    public const string ApplicationRejected = "UyelikBasvurusuRet";
    public const string MembershipTermWarning = "UyelikDonemUyarisi";
}

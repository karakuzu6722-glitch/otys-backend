using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Dtos.Applications;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public partial interface IApplicationService
{
    Task<ApplicationReviewDto> ApproveAsync(int presidentId, int communityId, int applicationId, CancellationToken ct = default);
    Task<ApplicationReviewDto> RejectAsync(
        int presidentId,
        int communityId,
        int applicationId,
        string? reason,
        CancellationToken ct = default);
}

public sealed partial class ApplicationService
{
    public async Task<ApplicationReviewDto> ApproveAsync(
        int presidentId,
        int communityId,
        int applicationId,
        CancellationToken ct = default)
    {
        // 1. Başvuru yok veya CommunityId eşleşmiyor → 404.
        var application = await db.MembershipApplications
            .Include(a => a.Community)
            .Include(a => a.Applicant)
                .ThenInclude(u => u.Department)
                    .ThenInclude(d => d!.Faculty)
            .FirstOrDefaultAsync(a => a.Id == applicationId && a.CommunityId == communityId, ct);

        if (application is null)
        {
            throw new NotFoundException(ErrorCodes.ApplicationNotFound, ErrorMessages.ApplicationNotFound);
        }

        // 2. BR-06: Topluluk pasif ise değerlendirme yapılamaz.
        if (application.Community.Status == CommunityStatus.Passive)
        {
            throw new ConflictException(
                ErrorCodes.CommunityPassiveCannotEvaluate,
                ErrorMessages.CommunityPassiveCannotEvaluate);
        }

        // 3. BR-10: Aktif başkan kontrolü (başkansız toplulukta kimse karar veremez).
        await presidentAccessService.EnsureActivePresidentAsync(presidentId, communityId, ct);

        // 4. Durum Pending değilse → 409.
        if (application.Status != ApplicationStatus.Pending)
        {
            throw new ConflictException(ErrorCodes.ApplicationAlreadyDecided, ErrorMessages.ApplicationAlreadyDecided);
        }

        // DR-04: Başvuru beklerken başkan ataması gibi bir yolla aktif üyelik açılmış olabilir;
        // ikinci aktif üyelik oluşturulmaz.
        var alreadyMember = await db.Memberships
            .AsNoTracking()
            .AnyAsync(m =>
                m.UserId == application.ApplicantId &&
                m.CommunityId == communityId &&
                m.Status == MembershipStatus.Active, ct);

        if (alreadyMember)
        {
            throw new ConflictException(ErrorCodes.ApplicantAlreadyMember, ErrorMessages.ApplicantAlreadyMember);
        }

        // 5. Atomik onay: başvuru güncelle + üyelik aç + dönem fallback uyarısı + audit tek SaveChanges içinde.
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var (termId, isFallback) = await termResolver.ResolveAsync(now, ct);

        application.Status = ApplicationStatus.Approved;
        application.DecidedById = presidentId;
        application.DecidedAt = now;
        application.ConcurrencyStamp = Guid.NewGuid();

        var membership = new Membership
        {
            UserId = application.ApplicantId,
            CommunityId = communityId,
            AcademicTermId = termId,
            StartDate = now,
            Status = MembershipStatus.Active,
            SourceApplicationId = application.Id
        };
        db.Memberships.Add(membership);

        if (isFallback)
        {
            // DR-10: Dönem fallback audit kaydı.
            auditLogger.Add(
                presidentId,
                AuditActionType.AcademicTermFallback,
                "Membership",
                application.Id,
                details: $"TermId={termId}",
                result: "Uyari");
        }

        auditLogger.Add(
            presidentId,
            AuditActionType.ApplicationApproved,
            "MembershipApplication",
            application.Id,
            details: $"ApplicantId={application.ApplicantId}, CommunityId={communityId}");

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException(ErrorCodes.ApplicationAlreadyDecided, ErrorMessages.ApplicationAlreadyDecided);
        }

        return ToReviewDto(application);
    }

    public async Task<ApplicationReviewDto> RejectAsync(
        int presidentId,
        int communityId,
        int applicationId,
        string? reason,
        CancellationToken ct = default)
    {
        // BR-04: Ret gerekçesi zorunludur.
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ValidationFailedException(
                "reason",
                ErrorMessages.RejectionReasonRequired,
                ErrorCodes.RejectionReasonRequired,
                ErrorMessages.RejectionReasonRequired);
        }

        var trimmedReason = reason.Trim();
        if (trimmedReason.Length > 500)
        {
            throw new ValidationFailedException(
                "reason",
                "Ret gerekçesi en fazla 500 karakter olabilir.",
                ErrorCodes.ValidationFailed,
                ErrorMessages.ValidationFailed);
        }

        // 1–4. Approve ile aynı kontrol sırası.
        var application = await db.MembershipApplications
            .Include(a => a.Community)
            .Include(a => a.Applicant)
                .ThenInclude(u => u.Department)
                    .ThenInclude(d => d!.Faculty)
            .FirstOrDefaultAsync(a => a.Id == applicationId && a.CommunityId == communityId, ct);

        if (application is null)
        {
            throw new NotFoundException(ErrorCodes.ApplicationNotFound, ErrorMessages.ApplicationNotFound);
        }

        if (application.Community.Status == CommunityStatus.Passive)
        {
            throw new ConflictException(
                ErrorCodes.CommunityPassiveCannotEvaluate,
                ErrorMessages.CommunityPassiveCannotEvaluate);
        }

        await presidentAccessService.EnsureActivePresidentAsync(presidentId, communityId, ct);

        if (application.Status != ApplicationStatus.Pending)
        {
            throw new ConflictException(ErrorCodes.ApplicationAlreadyDecided, ErrorMessages.ApplicationAlreadyDecided);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        application.Status = ApplicationStatus.Rejected;
        application.RejectionReason = trimmedReason;
        application.DecidedById = presidentId;
        application.DecidedAt = now;
        application.ConcurrencyStamp = Guid.NewGuid();

        auditLogger.Add(
            presidentId,
            AuditActionType.ApplicationRejected,
            "MembershipApplication",
            application.Id,
            reason: trimmedReason,
            details: $"ApplicantId={application.ApplicantId}, CommunityId={communityId}");

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException(ErrorCodes.ApplicationAlreadyDecided, ErrorMessages.ApplicationAlreadyDecided);
        }

        return ToReviewDto(application);
    }
}

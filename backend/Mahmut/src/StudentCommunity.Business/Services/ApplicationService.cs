using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Common;
using StudentCommunity.Business.Dtos.Applications;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public partial interface IApplicationService
{
    Task<MyApplicationDto> ApplyAsync(int studentId, int communityId, CancellationToken ct = default);
}

public sealed partial class ApplicationService(
    AppDbContext db,
    UserManager<AppUser> userManager,
    IPresidentAccessService presidentAccessService,
    IAcademicTermResolver termResolver,
    ISettingsService settingsService,
    IAuditLogger auditLogger,
    TimeProvider timeProvider) : IApplicationService
{
    public async Task<MyApplicationDto> ApplyAsync(int studentId, int communityId, CancellationToken ct = default)
    {
        // 1. UC-01 2a: Kullanıcı Ogrenci rolünde ve hesabı aktif olmalı (başkan Ogrenci rolünü korur).
        var user = await userManager.FindByIdAsync(studentId.ToString(CultureInfo.InvariantCulture));
        if (user is null ||
            user.AccountStatus != AccountStatus.Active ||
            !await userManager.IsInRoleAsync(user, AppRoles.Student))
        {
            throw new ForbiddenException();
        }

        // 2. Topluluk var ve aktif olmalı.
        var community = await db.Communities
            .AsNoTracking()
            .Where(c => c.Id == communityId)
            .Select(c => new { c.Id, c.Name, c.Status })
            .FirstOrDefaultAsync(ct);

        if (community is null)
        {
            throw new NotFoundException(ErrorCodes.CommunityNotFound, ErrorMessages.CommunityNotFound);
        }

        if (community.Status == CommunityStatus.Passive)
        {
            throw new ConflictException(ErrorCodes.CommunityNotAccepting, ErrorMessages.CommunityNotAccepting);
        }

        // 3. Aynı toplulukta bekleyen başvuru veya aktif üyelik olmamalı (reddedilmiş başvuru engel değildir, AK-19).
        var hasPending = await db.MembershipApplications
            .AsNoTracking()
            .AnyAsync(a =>
                a.ApplicantId == studentId &&
                a.CommunityId == communityId &&
                a.Status == ApplicationStatus.Pending, ct);

        if (hasPending)
        {
            throw new ConflictException(ErrorCodes.DuplicateApplication, ErrorMessages.DuplicateApplication);
        }

        var hasActiveMembership = await db.Memberships
            .AsNoTracking()
            .AnyAsync(m =>
                m.UserId == studentId &&
                m.CommunityId == communityId &&
                m.Status == MembershipStatus.Active, ct);

        if (hasActiveMembership)
        {
            throw new ConflictException(ErrorCodes.DuplicateApplication, ErrorMessages.DuplicateApplication);
        }

        // 4. BR-01, AK-15: Başvuru/üyelik üst sınırı kontrolü.
        await settingsService.EnsureWithinApplicationLimitAsync(studentId, ct);

        // 5. Başvuru oluştur.
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var application = new MembershipApplication
        {
            ApplicantId = studentId,
            CommunityId = communityId,
            AppliedAt = now,
            Status = ApplicationStatus.Pending
        };

        db.MembershipApplications.Add(application);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Filtreli benzersiz indeks ihlali (eşzamanlı çift başvuru).
            throw new ConflictException(ErrorCodes.DuplicateApplication, ErrorMessages.DuplicateApplication);
        }

        return new MyApplicationDto(
            application.Id,
            community.Id,
            community.Name,
            application.AppliedAt,
            application.Status,
            StatusTexts.Get(application.Status),
            application.DecidedAt,
            application.RejectionReason);
    }
}

using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Common;
using StudentCommunity.Business.Dtos.Applications;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public partial interface IApplicationService
{
    Task<IReadOnlyList<ApplicationReviewDto>> ListForCommunityAsync(
        int presidentId,
        int communityId,
        ApplicationStatus status = ApplicationStatus.Pending,
        CancellationToken ct = default);
    Task<ApplicationCountsDto> GetCountsAsync(int presidentId, int communityId, CancellationToken ct = default);
}

public sealed partial class ApplicationService
{
    public async Task<IReadOnlyList<ApplicationReviewDto>> ListForCommunityAsync(
        int presidentId,
        int communityId,
        ApplicationStatus status = ApplicationStatus.Pending,
        CancellationToken ct = default)
    {
        await presidentAccessService.EnsureActivePresidentAsync(presidentId, communityId, ct);

        // FR-10: En eski başvuru üstte (AppliedAt artan); AK-09: yalnızca temel öğrenci bilgileri.
        var rows = await db.MembershipApplications
            .AsNoTracking()
            .Where(a => a.CommunityId == communityId && a.Status == status)
            .OrderBy(a => a.AppliedAt)
            .Select(a => new
            {
                a.Id,
                a.ApplicantId,
                ApplicantName = a.Applicant.FullName,
                a.Applicant.StudentNumber,
                FacultyName = a.Applicant.Department != null ? a.Applicant.Department.Faculty.Name : null,
                DepartmentName = a.Applicant.Department != null ? a.Applicant.Department.Name : null,
                a.AppliedAt,
                a.Status,
                a.DecidedAt,
                a.RejectionReason
            })
            .ToListAsync(ct);

        return rows
            .Select(a => new ApplicationReviewDto(
                a.Id,
                a.ApplicantId,
                a.ApplicantName,
                a.StudentNumber,
                a.FacultyName,
                a.DepartmentName,
                a.AppliedAt,
                a.Status,
                StatusTexts.Get(a.Status),
                a.DecidedAt,
                a.RejectionReason))
            .ToList();
    }

    public async Task<ApplicationCountsDto> GetCountsAsync(
        int presidentId,
        int communityId,
        CancellationToken ct = default)
    {
        await presidentAccessService.EnsureActivePresidentAsync(presidentId, communityId, ct);

        var grouped = await db.MembershipApplications
            .AsNoTracking()
            .Where(a => a.CommunityId == communityId)
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var pending = grouped.FirstOrDefault(x => x.Status == ApplicationStatus.Pending)?.Count ?? 0;
        var approved = grouped.FirstOrDefault(x => x.Status == ApplicationStatus.Approved)?.Count ?? 0;
        var rejected = grouped.FirstOrDefault(x => x.Status == ApplicationStatus.Rejected)?.Count ?? 0;

        return new ApplicationCountsDto(pending, approved, rejected);
    }

    private static ApplicationReviewDto ToReviewDto(MembershipApplication a) =>
        new(
            a.Id,
            a.ApplicantId,
            a.Applicant.FullName,
            a.Applicant.StudentNumber,
            a.Applicant.Department?.Faculty.Name,
            a.Applicant.Department?.Name,
            a.AppliedAt,
            a.Status,
            StatusTexts.Get(a.Status),
            a.DecidedAt,
            a.RejectionReason);
}

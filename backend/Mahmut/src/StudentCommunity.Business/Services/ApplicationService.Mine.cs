using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Common;
using StudentCommunity.Business.Dtos.Applications;

namespace StudentCommunity.Business.Services;

public partial interface IApplicationService
{
    Task<IReadOnlyList<MyApplicationDto>> ListMyApplicationsAsync(int studentId, CancellationToken ct = default);
}

public sealed partial class ApplicationService
{
    public async Task<IReadOnlyList<MyApplicationDto>> ListMyApplicationsAsync(
        int studentId,
        CancellationToken ct = default)
    {
        var rows = await db.MembershipApplications
            .AsNoTracking()
            .Where(a => a.ApplicantId == studentId)
            .OrderByDescending(a => a.AppliedAt)
            .Select(a => new
            {
                a.Id,
                a.CommunityId,
                CommunityName = a.Community.Name,
                a.AppliedAt,
                a.Status,
                a.DecidedAt,
                a.RejectionReason
            })
            .ToListAsync(ct);

        return rows
            .Select(a => new MyApplicationDto(
                a.Id,
                a.CommunityId,
                a.CommunityName,
                a.AppliedAt,
                a.Status,
                StatusTexts.Get(a.Status),
                a.DecidedAt,
                a.RejectionReason))
            .ToList();
    }
}

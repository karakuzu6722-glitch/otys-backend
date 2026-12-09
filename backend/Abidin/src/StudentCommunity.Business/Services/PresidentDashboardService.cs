using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Common;
using StudentCommunity.Business.Dtos.Applications;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.Business.Dtos.President;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public interface IPresidentDashboardService
{
    Task<PresidentDashboardDto> GetDashboardAsync(int presidentId, int communityId, CancellationToken ct = default);
}

public sealed class PresidentDashboardService(
    AppDbContext db,
    IPresidentAccessService presidentAccessService,
    IEventService eventService) : IPresidentDashboardService
{
    public async Task<PresidentDashboardDto> GetDashboardAsync(
        int presidentId,
        int communityId,
        CancellationToken ct = default)
    {
        await presidentAccessService.EnsureActivePresidentAsync(presidentId, communityId, ct);
        await eventService.MarkExpiredEventsCompletedAsync(ct);

        var community = await db.Communities
            .AsNoTracking()
            .Where(c => c.Id == communityId)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.FoundedYear,
                c.AcademicAdvisor,
                c.ContactInfo,
                c.Status,
                ActiveMemberCount = c.Memberships.Count(m => m.Status == MembershipStatus.Active),
                PendingApplicationCount = c.Applications.Count(a => a.Status == ApplicationStatus.Pending),
                OldestPendingAppliedAt = c.Applications
                    .Where(a => a.Status == ApplicationStatus.Pending)
                    .OrderBy(a => a.AppliedAt)
                    .Select(a => (DateTime?)a.AppliedAt)
                    .FirstOrDefault()
            })
            .FirstOrDefaultAsync(ct);

        if (community is null)
        {
            throw new NotFoundException(ErrorCodes.CommunityNotFound, ErrorMessages.CommunityNotFound);
        }

        var presidentSince = await db.PresidentAssignments
            .AsNoTracking()
            .Where(p => p.UserId == presidentId && p.CommunityId == communityId && p.Status == AssignmentStatus.Active)
            .Select(p => p.StartDate)
            .FirstAsync(ct);

        var eventGrouped = await db.Events
            .AsNoTracking()
            .Where(e => e.CommunityId == communityId)
            .GroupBy(e => e.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var eventCounts = new PresidentEventCountsDto(
            eventGrouped.FirstOrDefault(x => x.Status == EventStatus.PendingApproval)?.Count ?? 0,
            eventGrouped.FirstOrDefault(x => x.Status == EventStatus.Published)?.Count ?? 0,
            eventGrouped.FirstOrDefault(x => x.Status == EventStatus.Rejected)?.Count ?? 0,
            eventGrouped.FirstOrDefault(x => x.Status == EventStatus.Completed)?.Count ?? 0,
            eventGrouped.FirstOrDefault(x => x.Status == EventStatus.Cancelled)?.Count ?? 0);

        var pendingRaw = await db.MembershipApplications
            .AsNoTracking()
            .Where(a => a.CommunityId == communityId && a.Status == ApplicationStatus.Pending)
            .OrderBy(a => a.AppliedAt)
            .Take(3)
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

        var recentPendingApplications = pendingRaw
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

        var recentEventsRaw = await db.Events
            .AsNoTracking()
            .Where(e => e.CommunityId == communityId)
            .OrderByDescending(e => e.CreatedAt)
            .Take(3)
            .Select(e => new
            {
                e.Id,
                e.Name,
                e.Description,
                e.Location,
                e.StartTime,
                e.EndTime,
                e.Status,
                e.CreatedAt,
                e.DecidedAt,
                e.RejectionReason,
                e.ResultRecordedAt,
                e.ResultHeldOn,
                e.ResultParticipantCount,
                e.ResultSummary
            })
            .ToListAsync(ct);

        var recentEvents = recentEventsRaw
            .Select(e => new PresidentEventDto(
                e.Id,
                e.Name,
                e.Description,
                e.Location,
                e.StartTime,
                e.EndTime,
                e.Status,
                StatusTexts.Get(e.Status),
                e.CreatedAt,
                e.DecidedAt,
                e.RejectionReason,
                e.ResultRecordedAt.HasValue && e.ResultHeldOn.HasValue && e.ResultParticipantCount.HasValue && e.ResultSummary is not null
                    ? new EventResultDto(e.ResultHeldOn.Value, e.ResultParticipantCount.Value, e.ResultSummary)
                    : null))
            .ToList();

        return new PresidentDashboardDto(
            community.Id,
            community.Name,
            community.FoundedYear,
            community.AcademicAdvisor,
            community.ContactInfo,
            community.Status,
            presidentSince,
            community.PendingApplicationCount,
            community.OldestPendingAppliedAt,
            community.ActiveMemberCount,
            eventCounts,
            recentPendingApplications,
            recentEvents);
    }
}

using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Common;
using StudentCommunity.Business.Dtos.Announcements;
using StudentCommunity.Business.Dtos.Communities;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public interface ICommunityDetailService
{
    Task<CommunityDetailDto> GetActiveDetailAsync(int communityId, int currentUserId, CancellationToken ct = default);
}

public sealed class CommunityDetailService(
    AppDbContext db,
    IEventService eventService,
    TimeProvider timeProvider) : ICommunityDetailService
{
    public async Task<CommunityDetailDto> GetActiveDetailAsync(int communityId, int currentUserId, CancellationToken ct = default)
    {
        var community = await db.Communities
            .AsNoTracking()
            .Where(c => c.Id == communityId)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.FoundedYear,
                c.Description,
                c.AcademicAdvisor,
                c.ContactInfo,
                c.Status,
                ActiveMemberCount = c.Memberships.Count(m => m.Status == MembershipStatus.Active),
                PresidentName = c.PresidentAssignments
                    .Where(p => p.Status == AssignmentStatus.Active)
                    .Select(p => p.User.FullName)
                    .FirstOrDefault()
            })
            .FirstOrDefaultAsync(ct);

        if (community is null)
        {
            throw new NotFoundException(ErrorCodes.CommunityNotFound, ErrorMessages.CommunityNotFound);
        }

        if (community.Status == CommunityStatus.Passive)
        {
            throw new NotFoundException(ErrorCodes.CommunityNotActive, ErrorMessages.CommunityNotActive);
        }

        await eventService.MarkExpiredEventsCompletedAsync(ct);

        var now = timeProvider.GetUtcNow().UtcDateTime;

        var rawEvents = await db.Events
            .AsNoTracking()
            .Where(e => e.CommunityId == communityId &&
                        (e.Status == EventStatus.Published || e.Status == EventStatus.Completed))
            .OrderBy(e => e.StartTime)
            .Select(e => new
            {
                e.Id,
                e.CommunityId,
                CommunityName = community.Name,
                e.Name,
                e.Location,
                e.StartTime,
                e.EndTime,
                e.Status
            })
            .ToListAsync(ct);

        var events = rawEvents
            .Select(e => new EventSummaryDto(
                e.Id,
                e.CommunityId,
                e.CommunityName,
                e.Name,
                e.Location,
                e.StartTime,
                e.EndTime,
                e.Status,
                StatusTexts.Get(e.Status)))
            .ToList();

        var announcements = await db.Announcements
            .AsNoTracking()
            .Where(a => a.CommunityId == communityId && a.PublishStart <= now && now < a.PublishEnd)
            .OrderByDescending(a => a.PublishStart)
            .Select(a => new AnnouncementDto(
                a.Id,
                a.CommunityId,
                community.Name,
                a.Title,
                a.Content,
                a.PublishStart,
                a.PublishEnd))
            .ToListAsync(ct);

        var isMember = await db.Memberships
            .AsNoTracking()
            .AnyAsync(m => m.CommunityId == communityId &&
                           m.UserId == currentUserId &&
                           m.Status == MembershipStatus.Active, ct);

        CurrentUserCommunityStatus userStatus;
        if (isMember)
        {
            userStatus = CurrentUserCommunityStatus.Member;
        }
        else
        {
            var hasPendingApplication = await db.MembershipApplications
                .AsNoTracking()
                .AnyAsync(a => a.CommunityId == communityId &&
                               a.ApplicantId == currentUserId &&
                               a.Status == ApplicationStatus.Pending, ct);

            userStatus = hasPendingApplication
                ? CurrentUserCommunityStatus.PendingApplication
                : CurrentUserCommunityStatus.None;
        }

        return new CommunityDetailDto(
            community.Id,
            community.Name,
            community.FoundedYear,
            community.Description,
            community.AcademicAdvisor,
            community.ContactInfo,
            community.ActiveMemberCount,
            community.PresidentName,
            userStatus,
            events,
            announcements);
    }
}

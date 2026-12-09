using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Common;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public interface IEventQueryService
{
    Task<IReadOnlyList<EventSummaryDto>> ListVisibleEventsAsync(DateTime? from = null, DateTime? to = null, CancellationToken ct = default);
    Task<EventDetailDto> GetVisibleEventAsync(int eventId, CancellationToken ct = default);
}

public sealed class EventQueryService(
    AppDbContext db,
    IEventService eventService) : IEventQueryService
{
    public async Task<IReadOnlyList<EventSummaryDto>> ListVisibleEventsAsync(
        DateTime? from = null,
        DateTime? to = null,
        CancellationToken ct = default)
    {
        await eventService.MarkExpiredEventsCompletedAsync(ct);

        var query = db.Events
            .AsNoTracking()
            .Where(e => e.Community.Status == CommunityStatus.Active &&
                        (e.Status == EventStatus.Published || e.Status == EventStatus.Completed));

        if (from.HasValue)
        {
            query = query.Where(e => e.StartTime >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(e => e.StartTime <= to.Value);
        }

        var rawEvents = await query
            .OrderBy(e => e.StartTime)
            .Select(e => new
            {
                e.Id,
                e.CommunityId,
                CommunityName = e.Community.Name,
                e.Name,
                e.Location,
                e.StartTime,
                e.EndTime,
                e.Status
            })
            .ToListAsync(ct);

        return rawEvents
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
    }

    public async Task<EventDetailDto> GetVisibleEventAsync(int eventId, CancellationToken ct = default)
    {
        await eventService.MarkExpiredEventsCompletedAsync(ct);

        var ev = await db.Events
            .AsNoTracking()
            .Where(e => e.Id == eventId &&
                        e.Community.Status == CommunityStatus.Active &&
                        (e.Status == EventStatus.Published || e.Status == EventStatus.Completed))
            .Select(e => new
            {
                e.Id,
                e.CommunityId,
                CommunityName = e.Community.Name,
                e.Name,
                e.Description,
                e.Location,
                e.StartTime,
                e.EndTime,
                e.Status,
                e.ResultHeldOn,
                e.ResultParticipantCount,
                e.ResultSummary
            })
            .FirstOrDefaultAsync(ct);

        if (ev is null)
        {
            throw new NotFoundException(ErrorCodes.EventNotFound, ErrorMessages.EventNotFound);
        }

        EventResultDto? result = ev.ResultHeldOn.HasValue && ev.ResultParticipantCount.HasValue && ev.ResultSummary is not null
            ? new EventResultDto(ev.ResultHeldOn.Value, ev.ResultParticipantCount.Value, ev.ResultSummary)
            : null;

        return new EventDetailDto(
            ev.Id,
            ev.CommunityId,
            ev.CommunityName,
            ev.Name,
            ev.Description,
            ev.Location,
            ev.StartTime,
            ev.EndTime,
            ev.Status,
            StatusTexts.Get(ev.Status),
            result);
    }
}

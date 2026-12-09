using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Common;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public partial interface IEventService
{
    Task<PresidentEventDto> CreateAsync(int presidentId, int communityId, EventUpsertRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<PresidentEventDto>> ListForPresidentAsync(int presidentId, int communityId, CancellationToken ct = default);
    Task<PresidentEventDto> GetForPresidentAsync(int presidentId, int communityId, int eventId, CancellationToken ct = default);
}

public sealed partial class EventService
{
    public async Task<PresidentEventDto> CreateAsync(
        int presidentId,
        int communityId,
        EventUpsertRequest request,
        CancellationToken ct = default)
    {
        var community = await db.Communities
            .AsNoTracking()
            .Where(c => c.Id == communityId)
            .Select(c => new { c.Id, c.Status })
            .FirstOrDefaultAsync(ct);

        if (community is null)
        {
            throw new NotFoundException(ErrorCodes.CommunityNotFound, ErrorMessages.CommunityNotFound);
        }

        if (community.Status == CommunityStatus.Passive)
        {
            throw new ConflictException(ErrorCodes.CommunityPassive, ErrorMessages.CommunityPassive);
        }

        await presidentAccessService.EnsureActivePresidentAsync(presidentId, communityId, ct);

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var (name, description, location, startUtc, endUtc) = EventValidator.Validate(
            request.Name,
            request.Description,
            request.Location,
            request.StartTime,
            request.EndTime,
            now);

        var status = featureOptions.Value.EventApprovalEnabled
            ? EventStatus.PendingApproval
            : EventStatus.Published;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var ev = new Event
        {
            CommunityId = communityId,
            Name = name,
            Description = description,
            Location = location,
            StartTime = startUtc,
            EndTime = endUtc,
            Status = status,
            CreatedById = presidentId,
            CreatedAt = now,
            UpdatedAt = now,
            ConcurrencyStamp = Guid.NewGuid()
        };

        db.Events.Add(ev);
        await db.SaveChangesAsync(ct);

        auditLogger.Add(presidentId, AuditActionType.EventCreated, "Event", ev.Id, details: ev.Name);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return MapToPresidentDto(ev);
    }

    public async Task<IReadOnlyList<PresidentEventDto>> ListForPresidentAsync(
        int presidentId,
        int communityId,
        CancellationToken ct = default)
    {
        await presidentAccessService.EnsureActivePresidentAsync(presidentId, communityId, ct);
        await MarkExpiredEventsCompletedAsync(ct);

        var rawEvents = await db.Events
            .AsNoTracking()
            .Where(e => e.CommunityId == communityId)
            .OrderByDescending(e => e.CreatedAt)
            .ThenByDescending(e => e.Id)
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

        return rawEvents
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
    }

    public async Task<PresidentEventDto> GetForPresidentAsync(
        int presidentId,
        int communityId,
        int eventId,
        CancellationToken ct = default)
    {
        await presidentAccessService.EnsureActivePresidentAsync(presidentId, communityId, ct);
        await MarkExpiredEventsCompletedAsync(ct);

        var ev = await db.Events
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == eventId && e.CommunityId == communityId, ct);

        if (ev is null)
        {
            throw new NotFoundException(ErrorCodes.EventNotFound, ErrorMessages.EventNotFound);
        }

        return MapToPresidentDto(ev);
    }

    private static PresidentEventDto MapToPresidentDto(Event ev) =>
        new(
            ev.Id,
            ev.Name,
            ev.Description,
            ev.Location,
            ev.StartTime,
            ev.EndTime,
            ev.Status,
            StatusTexts.Get(ev.Status),
            ev.CreatedAt,
            ev.DecidedAt,
            ev.RejectionReason,
            ev.ResultRecordedAt.HasValue && ev.ResultHeldOn.HasValue && ev.ResultParticipantCount.HasValue && ev.ResultSummary is not null
                ? new EventResultDto(ev.ResultHeldOn.Value, ev.ResultParticipantCount.Value, ev.ResultSummary)
                : null);
}

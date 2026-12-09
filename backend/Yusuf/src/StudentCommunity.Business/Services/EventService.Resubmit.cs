using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Common;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public partial interface IEventService
{
    Task<PresidentEventDto> ResubmitAsync(int presidentId, int communityId, int eventId, EventUpsertRequest request, CancellationToken ct = default);
}

public sealed partial class EventService
{
    public async Task<PresidentEventDto> ResubmitAsync(
        int presidentId,
        int communityId,
        int eventId,
        EventUpsertRequest request,
        CancellationToken ct = default)
    {
        // FR-24: Yeniden onaya gönderme yalnızca etkinlik onay kuralı açıkken geçerlidir.
        if (!featureOptions.Value.EventApprovalEnabled)
        {
            throw new FeatureDisabledException();
        }

        await presidentAccessService.EnsureActivePresidentAsync(presidentId, communityId, ct);

        var communityStatus = await db.Communities
            .AsNoTracking()
            .Where(c => c.Id == communityId)
            .Select(c => (CommunityStatus?)c.Status)
            .FirstOrDefaultAsync(ct);

        if (!communityStatus.HasValue)
        {
            throw new NotFoundException(ErrorCodes.CommunityNotFound, ErrorMessages.CommunityNotFound);
        }

        if (communityStatus.Value == CommunityStatus.Passive)
        {
            throw new ConflictException(ErrorCodes.CommunityPassive, ErrorMessages.CommunityPassive);
        }

        await MarkExpiredEventsCompletedAsync(ct);

        var ev = await db.Events
            .FirstOrDefaultAsync(e => e.Id == eventId && e.CommunityId == communityId, ct);

        if (ev is null)
        {
            throw new NotFoundException(ErrorCodes.EventNotFound, ErrorMessages.EventNotFound);
        }

        if (ev.Status != EventStatus.Rejected)
        {
            throw new ConflictException(ErrorCodes.EventNotRejected, ErrorMessages.EventNotRejected);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var (name, description, location, startUtc, endUtc) = EventValidator.Validate(
            request.Name,
            request.Description,
            request.Location,
            request.StartTime,
            request.EndTime,
            now);

        ev.Name = name;
        ev.Description = description;
        ev.Location = location;
        ev.StartTime = startUtc;
        ev.EndTime = endUtc;
        ev.Status = EventStatus.PendingApproval;
        ev.DecidedById = null;
        ev.DecidedAt = null;
        ev.RejectionReason = null;
        ev.UpdatedAt = now;
        ev.ConcurrencyStamp = Guid.NewGuid();

        auditLogger.Add(presidentId, AuditActionType.EventResubmitted, "Event", ev.Id, details: ev.Name);
        await db.SaveChangesAsync(ct);

        return MapToPresidentDto(ev);
    }
}

using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Common;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public partial interface IEventService
{
    Task<PresidentEventDto> RecordResultAsync(int presidentId, int communityId, int eventId, EventResultRequest request, CancellationToken ct = default);
}

public sealed partial class EventService
{
    public async Task<PresidentEventDto> RecordResultAsync(
        int presidentId,
        int communityId,
        int eventId,
        EventResultRequest request,
        CancellationToken ct = default)
    {
        await presidentAccessService.EnsureActivePresidentAsync(presidentId, communityId, ct);
        await MarkExpiredEventsCompletedAsync(ct);

        var ev = await db.Events
            .FirstOrDefaultAsync(e => e.Id == eventId && e.CommunityId == communityId, ct);

        if (ev is null)
        {
            throw new NotFoundException(ErrorCodes.EventNotFound, ErrorMessages.EventNotFound);
        }

        if (ev.Status != EventStatus.Completed)
        {
            throw new ConflictException(ErrorCodes.EventNotCompleted, ErrorMessages.EventNotCompleted);
        }

        // AK-12: Sonuç raporu bir kez kaydedilir.
        if (ev.ResultRecordedAt.HasValue)
        {
            throw new ConflictException(ErrorCodes.ResultAlreadyRecorded, ErrorMessages.ResultAlreadyRecorded);
        }

        var errors = new Dictionary<string, string[]>();

        if (!request.HeldOn.HasValue)
        {
            errors["heldOn"] = ["Gerçekleşme tarihi zorunludur."];
        }

        if (!request.ParticipantCount.HasValue || request.ParticipantCount.Value < 0)
        {
            errors["participantCount"] = ["Katılımcı sayısı 0 veya daha büyük bir tam sayı olmalıdır."];
        }

        var trimmedSummary = request.Summary?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedSummary))
        {
            errors["summary"] = ["Etkinlik özeti zorunludur."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationFailedException(errors);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        ev.ResultHeldOn = EventValidator.NormalizeUtc(request.HeldOn!.Value);
        ev.ResultParticipantCount = request.ParticipantCount!.Value;
        ev.ResultSummary = trimmedSummary;
        ev.ResultRecordedById = presidentId;
        ev.ResultRecordedAt = now;
        ev.UpdatedAt = now;
        ev.ConcurrencyStamp = Guid.NewGuid();

        auditLogger.Add(
            presidentId,
            AuditActionType.EventResultRecorded,
            "Event",
            ev.Id,
            details: $"Katılımcı: {ev.ResultParticipantCount}");

        await db.SaveChangesAsync(ct);

        return MapToPresidentDto(ev);
    }
}

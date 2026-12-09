using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Common;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public partial interface IAdminEventService
{
    Task<AdminEventDto> CorrectAsync(int adminId, int eventId, EventCorrectionRequest request, CancellationToken ct = default);
    Task<AdminEventDto> CancelAsync(int adminId, int eventId, string? reason, CancellationToken ct = default);
}

public sealed partial class AdminEventService
{
    public async Task<AdminEventDto> CorrectAsync(
        int adminId,
        int eventId,
        EventCorrectionRequest request,
        CancellationToken ct = default)
    {
        // FR-19: Düzeltme onay kuralından bağımsız olarak her zaman açıktır.
        var trimmedReason = request.Reason?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedReason))
        {
            throw new ValidationFailedException("reason", ErrorMessages.ReasonRequired, ErrorCodes.ReasonRequired);
        }

        if (trimmedReason.Length > 500)
        {
            throw new ValidationFailedException("reason", "Gerekçe en fazla 500 karakter olabilir.");
        }

        await eventService.MarkExpiredEventsCompletedAsync(ct);

        var ev = await db.Events
            .Include(e => e.Community)
            .FirstOrDefaultAsync(e => e.Id == eventId, ct);

        if (ev is null)
        {
            throw new NotFoundException(ErrorCodes.EventNotFound, ErrorMessages.EventNotFound);
        }

        // BR-08: Completed ve Cancelled son durumlardır; yalnızca Published/PendingApproval düzeltilebilir.
        if (ev.Status is not (EventStatus.Published or EventStatus.PendingApproval))
        {
            throw new ConflictException(ErrorCodes.EventNotCorrectable, ErrorMessages.EventNotCorrectable);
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
        ev.UpdatedAt = now;
        ev.ConcurrencyStamp = Guid.NewGuid();

        auditLogger.Add(adminId, AuditActionType.EventCorrected, "Event", ev.Id, reason: trimmedReason, details: ev.Name);
        await db.SaveChangesAsync(ct);

        return MapToAdminDto(ev);
    }

    public async Task<AdminEventDto> CancelAsync(
        int adminId,
        int eventId,
        string? reason,
        CancellationToken ct = default)
    {
        // FR-19: İptal onay kuralından bağımsız olarak her zaman açıktır.
        var trimmedReason = reason?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedReason))
        {
            throw new ValidationFailedException("reason", ErrorMessages.ReasonRequired, ErrorCodes.ReasonRequired);
        }

        if (trimmedReason.Length > 500)
        {
            throw new ValidationFailedException("reason", "Gerekçe en fazla 500 karakter olabilir.");
        }

        await eventService.MarkExpiredEventsCompletedAsync(ct);

        var ev = await db.Events
            .Include(e => e.Community)
            .FirstOrDefaultAsync(e => e.Id == eventId, ct);

        if (ev is null)
        {
            throw new NotFoundException(ErrorCodes.EventNotFound, ErrorMessages.EventNotFound);
        }

        if (ev.Status is not (EventStatus.Published or EventStatus.PendingApproval))
        {
            throw new ConflictException(ErrorCodes.EventNotCorrectable, ErrorMessages.EventNotCorrectable);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        ev.Status = EventStatus.Cancelled;
        ev.UpdatedAt = now;
        ev.ConcurrencyStamp = Guid.NewGuid();

        auditLogger.Add(adminId, AuditActionType.EventCancelled, "Event", ev.Id, reason: trimmedReason, details: ev.Name);
        await db.SaveChangesAsync(ct);

        return MapToAdminDto(ev);
    }
}

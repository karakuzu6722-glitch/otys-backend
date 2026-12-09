using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StudentCommunity.Business.Common;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Business.Options;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public partial interface IAdminEventService
{
    Task<IReadOnlyList<AdminEventDto>> ListPendingAsync(CancellationToken ct = default);
    Task<AdminEventDto> ApproveAsync(int adminId, int eventId, CancellationToken ct = default);
    Task<AdminEventDto> RejectAsync(int adminId, int eventId, string? reason, CancellationToken ct = default);
}

public sealed partial class AdminEventService(
    AppDbContext db,
    IEventService eventService,
    IAuditLogger auditLogger,
    IOptions<FeatureOptions> featureOptions,
    TimeProvider timeProvider) : IAdminEventService
{
    public async Task<IReadOnlyList<AdminEventDto>> ListPendingAsync(CancellationToken ct = default)
    {
        if (!featureOptions.Value.EventApprovalEnabled)
        {
            throw new FeatureDisabledException();
        }

        await eventService.MarkExpiredEventsCompletedAsync(ct);

        var rawEvents = await db.Events
            .AsNoTracking()
            .Where(e => e.Status == EventStatus.PendingApproval)
            .OrderBy(e => e.CreatedAt)
            .ThenBy(e => e.Id)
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
                e.CreatedAt,
                e.DecidedAt,
                e.RejectionReason
            })
            .ToListAsync(ct);

        return rawEvents
            .Select(e => new AdminEventDto(
                e.Id,
                e.CommunityId,
                e.CommunityName,
                e.Name,
                e.Description,
                e.Location,
                e.StartTime,
                e.EndTime,
                e.Status,
                StatusTexts.Get(e.Status),
                e.CreatedAt,
                e.DecidedAt,
                e.RejectionReason))
            .ToList();
    }

    public async Task<AdminEventDto> ApproveAsync(int adminId, int eventId, CancellationToken ct = default)
    {
        if (!featureOptions.Value.EventApprovalEnabled)
        {
            throw new FeatureDisabledException();
        }

        await eventService.MarkExpiredEventsCompletedAsync(ct);

        var ev = await db.Events
            .Include(e => e.Community)
            .FirstOrDefaultAsync(e => e.Id == eventId, ct);

        if (ev is null)
        {
            throw new NotFoundException(ErrorCodes.EventNotFound, ErrorMessages.EventNotFound);
        }

        if (ev.Community.Status == CommunityStatus.Passive)
        {
            throw new ConflictException(ErrorCodes.CommunityPassive, ErrorMessages.CommunityPassive);
        }

        if (ev.Status != EventStatus.PendingApproval)
        {
            throw new ConflictException(ErrorCodes.EventNotPending, ErrorMessages.EventNotPending);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        ev.Status = EventStatus.Published;
        ev.DecidedById = adminId;
        ev.DecidedAt = now;
        ev.UpdatedAt = now;
        ev.ConcurrencyStamp = Guid.NewGuid();

        auditLogger.Add(adminId, AuditActionType.EventApproved, "Event", ev.Id, details: ev.Name);
        await db.SaveChangesAsync(ct);

        return MapToAdminDto(ev);
    }

    public async Task<AdminEventDto> RejectAsync(
        int adminId,
        int eventId,
        string? reason,
        CancellationToken ct = default)
    {
        if (!featureOptions.Value.EventApprovalEnabled)
        {
            throw new FeatureDisabledException();
        }

        var trimmedReason = reason?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedReason))
        {
            throw new ValidationFailedException(
                "reason",
                ErrorMessages.RejectionReasonRequired,
                ErrorCodes.RejectionReasonRequired);
        }

        if (trimmedReason.Length > 500)
        {
            throw new ValidationFailedException("reason", "Ret gerekçesi en fazla 500 karakter olabilir.");
        }

        await eventService.MarkExpiredEventsCompletedAsync(ct);

        var ev = await db.Events
            .Include(e => e.Community)
            .FirstOrDefaultAsync(e => e.Id == eventId, ct);

        if (ev is null)
        {
            throw new NotFoundException(ErrorCodes.EventNotFound, ErrorMessages.EventNotFound);
        }

        if (ev.Community.Status == CommunityStatus.Passive)
        {
            throw new ConflictException(ErrorCodes.CommunityPassive, ErrorMessages.CommunityPassive);
        }

        if (ev.Status != EventStatus.PendingApproval)
        {
            throw new ConflictException(ErrorCodes.EventNotPending, ErrorMessages.EventNotPending);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        ev.Status = EventStatus.Rejected;
        ev.RejectionReason = trimmedReason;
        ev.DecidedById = adminId;
        ev.DecidedAt = now;
        ev.UpdatedAt = now;
        ev.ConcurrencyStamp = Guid.NewGuid();

        auditLogger.Add(adminId, AuditActionType.EventRejected, "Event", ev.Id, reason: trimmedReason, details: ev.Name);
        await db.SaveChangesAsync(ct);

        return MapToAdminDto(ev);
    }

    private static AdminEventDto MapToAdminDto(Event ev) =>
        new(
            ev.Id,
            ev.CommunityId,
            ev.Community.Name,
            ev.Name,
            ev.Description,
            ev.Location,
            ev.StartTime,
            ev.EndTime,
            ev.Status,
            StatusTexts.Get(ev.Status),
            ev.CreatedAt,
            ev.DecidedAt,
            ev.RejectionReason);
}

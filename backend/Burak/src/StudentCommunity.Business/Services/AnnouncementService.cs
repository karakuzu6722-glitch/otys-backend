using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Common;
using StudentCommunity.Business.Dtos.Announcements;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public interface IAnnouncementService
{
    Task<AnnouncementDto> CreateAsync(int presidentId, int communityId, AnnouncementCreateRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<PresidentAnnouncementDto>> ListForPresidentAsync(int presidentId, int communityId, CancellationToken ct = default);
    Task<IReadOnlyList<AnnouncementDto>> ListActiveAnnouncementsAsync(CancellationToken ct = default);
}

public sealed class AnnouncementService(
    AppDbContext db,
    IPresidentAccessService presidentAccessService,
    IAuditLogger auditLogger,
    TimeProvider timeProvider) : IAnnouncementService
{
    public async Task<AnnouncementDto> CreateAsync(
        int presidentId,
        int communityId,
        AnnouncementCreateRequest request,
        CancellationToken ct = default)
    {
        var community = await db.Communities
            .AsNoTracking()
            .Where(c => c.Id == communityId)
            .Select(c => new { c.Id, c.Name, c.Status })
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

        var errors = new Dictionary<string, string[]>();

        var trimmedTitle = request.Title?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedTitle))
        {
            errors["title"] = ["Duyuru başlığı zorunludur."];
        }
        else if (trimmedTitle.Length > 200)
        {
            errors["title"] = ["Duyuru başlığı en fazla 200 karakter olabilir."];
        }

        var trimmedContent = request.Content?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedContent))
        {
            errors["content"] = ["Duyuru içeriği zorunludur."];
        }

        if (!request.PublishStart.HasValue)
        {
            errors["publishStart"] = ["Yayım başlangıç tarihi zorunludur."];
        }

        if (!request.PublishEnd.HasValue)
        {
            errors["publishEnd"] = ["Yayım bitiş tarihi zorunludur."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationFailedException(errors);
        }

        var publishStartUtc = EventValidator.NormalizeUtc(request.PublishStart!.Value);
        var publishEndUtc = EventValidator.NormalizeUtc(request.PublishEnd!.Value);

        if (publishEndUtc <= publishStartUtc)
        {
            throw new ValidationFailedException(
                "publishEnd",
                ErrorMessages.AnnouncementEndBeforeStart,
                ErrorCodes.AnnouncementEndBeforeStart);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var announcement = new Announcement
        {
            CommunityId = communityId,
            Title = trimmedTitle!,
            Content = trimmedContent!,
            PublishStart = publishStartUtc,
            PublishEnd = publishEndUtc,
            CreatedById = presidentId,
            CreatedAt = now
        };

        db.Announcements.Add(announcement);
        await db.SaveChangesAsync(ct);

        auditLogger.Add(presidentId, AuditActionType.AnnouncementCreated, "Announcement", announcement.Id, details: announcement.Title);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new AnnouncementDto(
            announcement.Id,
            announcement.CommunityId,
            community.Name,
            announcement.Title,
            announcement.Content,
            announcement.PublishStart,
            announcement.PublishEnd);
    }

    public async Task<IReadOnlyList<PresidentAnnouncementDto>> ListForPresidentAsync(
        int presidentId,
        int communityId,
        CancellationToken ct = default)
    {
        await presidentAccessService.EnsureActivePresidentAsync(presidentId, communityId, ct);

        var now = timeProvider.GetUtcNow().UtcDateTime;

        return await db.Announcements
            .AsNoTracking()
            .Where(a => a.CommunityId == communityId)
            .OrderByDescending(a => a.PublishStart)
            .ThenByDescending(a => a.Id)
            .Select(a => new PresidentAnnouncementDto(
                a.Id,
                a.CommunityId,
                a.Community.Name,
                a.Title,
                a.Content,
                a.PublishStart,
                a.PublishEnd,
                a.PublishStart <= now && now < a.PublishEnd))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AnnouncementDto>> ListActiveAnnouncementsAsync(CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        return await db.Announcements
            .AsNoTracking()
            .Where(a => a.Community.Status == CommunityStatus.Active &&
                        a.PublishStart <= now &&
                        now < a.PublishEnd)
            .OrderByDescending(a => a.PublishStart)
            .Select(a => new AnnouncementDto(
                a.Id,
                a.CommunityId,
                a.Community.Name,
                a.Title,
                a.Content,
                a.PublishStart,
                a.PublishEnd))
            .ToListAsync(ct);
    }
}

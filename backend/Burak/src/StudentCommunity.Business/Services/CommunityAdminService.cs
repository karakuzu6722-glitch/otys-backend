using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Common;
using StudentCommunity.Business.Dtos.Admin;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public partial interface ICommunityAdminService
{
    Task<AdminCommunityDetailDto> CreateAsync(int adminId, CommunityCreateRequest request, CancellationToken ct = default);
    Task<AdminCommunityDetailDto> UpdateAsync(int adminId, int communityId, CommunityUpsertRequest request, CancellationToken ct = default);
    Task<AdminCommunityListDto> ListAllAsync(CommunityStatus? status = null, CancellationToken ct = default);
    Task<AdminCommunityDetailDto> GetDetailAsync(int communityId, CancellationToken ct = default);
    Task<AdminDashboardDto> GetDashboardAsync(CancellationToken ct = default);
    Task<IReadOnlyList<StudentOptionDto>> SearchStudentsAsync(string? search, CancellationToken ct = default);
}

public sealed partial class CommunityAdminService(
    AppDbContext db,
    UserManager<AppUser> userManager,
    IAcademicTermResolver termResolver,
    IAuditLogger auditLogger,
    IEventService eventService,
    ISettingsService settingsService,
    TimeProvider timeProvider) : ICommunityAdminService
{
    public async Task<AdminCommunityDetailDto> CreateAsync(
        int adminId,
        CommunityCreateRequest request,
        CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        ValidateCommunityFields(
            request.Name,
            request.FoundedYear,
            request.Description,
            request.AcademicAdvisor,
            request.ContactInfo,
            now.Year);

        var trimmedName = request.Name!.Trim();
        var normalizedName = CommunityNameNormalizer.Normalize(trimmedName);

        var nameExists = await db.Communities
            .AsNoTracking()
            .AnyAsync(c => c.NormalizedName == normalizedName, ct);

        if (nameExists)
        {
            throw new ConflictException(ErrorCodes.CommunityNameExists, ErrorMessages.CommunityNameExists);
        }

        AppUser? presidentUser = null;
        if (request.PresidentUserId.HasValue)
        {
            presidentUser = await EnsureEligiblePresidentAsync(request.PresidentUserId.Value, ct);
            await settingsService.EnsureWithinApplicationLimitAsync(presidentUser.Id, ct);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var community = new Community
        {
            Name = trimmedName,
            NormalizedName = normalizedName,
            FoundedYear = request.FoundedYear!.Value,
            Description = request.Description!.Trim(),
            AcademicAdvisor = request.AcademicAdvisor!.Trim(),
            ContactInfo = request.ContactInfo!.Trim(),
            Status = CommunityStatus.Active,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Communities.Add(community);
        await db.SaveChangesAsync(ct);

        auditLogger.Add(adminId, AuditActionType.CommunityCreated, "Community", community.Id, details: community.Name);

        if (presidentUser is not null)
        {
            var (termId, isFallback) = await termResolver.ResolveAsync(now, ct);

            var assignment = new PresidentAssignment
            {
                UserId = presidentUser.Id,
                CommunityId = community.Id,
                AssignedById = adminId,
                StartDate = now,
                Status = AssignmentStatus.Active
            };
            db.PresidentAssignments.Add(assignment);
            await db.SaveChangesAsync(ct);

            var membership = new Membership
            {
                UserId = presidentUser.Id,
                CommunityId = community.Id,
                AcademicTermId = termId,
                StartDate = now,
                Status = MembershipStatus.Active,
                SourcePresidentAssignmentId = assignment.Id
            };
            db.Memberships.Add(membership);

            if (isFallback)
            {
                auditLogger.Add(
                    adminId,
                    AuditActionType.AcademicTermFallback,
                    "Membership",
                    community.Id,
                    details: $"TermId={termId}",
                    result: "Uyari");
            }

            auditLogger.Add(
                adminId,
                AuditActionType.PresidentAssigned,
                "PresidentAssignment",
                assignment.Id,
                details: $"CommunityId={community.Id}, UserId={presidentUser.Id}");

            if (!await userManager.IsInRoleAsync(presidentUser, AppRoles.CommunityPresident))
            {
                var roleResult = await userManager.AddToRoleAsync(presidentUser, AppRoles.CommunityPresident);
                EnsureIdentitySuccess(roleResult);
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return await GetDetailAsync(community.Id, ct);
    }

    public async Task<AdminCommunityDetailDto> UpdateAsync(
        int adminId,
        int communityId,
        CommunityUpsertRequest request,
        CancellationToken ct = default)
    {
        var community = await db.Communities.FirstOrDefaultAsync(c => c.Id == communityId, ct);
        if (community is null)
        {
            throw new NotFoundException(ErrorCodes.CommunityNotFound, ErrorMessages.CommunityNotFound);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        ValidateCommunityFields(
            request.Name,
            request.FoundedYear,
            request.Description,
            request.AcademicAdvisor,
            request.ContactInfo,
            now.Year);

        var trimmedName = request.Name!.Trim();
        var normalizedName = CommunityNameNormalizer.Normalize(trimmedName);

        var nameExists = await db.Communities
            .AsNoTracking()
            .AnyAsync(c => c.NormalizedName == normalizedName && c.Id != communityId, ct);

        if (nameExists)
        {
            throw new ConflictException(ErrorCodes.CommunityNameExists, ErrorMessages.CommunityNameExists);
        }

        community.Name = trimmedName;
        community.NormalizedName = normalizedName;
        community.FoundedYear = request.FoundedYear!.Value;
        community.Description = request.Description!.Trim();
        community.AcademicAdvisor = request.AcademicAdvisor!.Trim();
        community.ContactInfo = request.ContactInfo!.Trim();
        community.UpdatedAt = now;

        auditLogger.Add(adminId, AuditActionType.CommunityUpdated, "Community", community.Id, details: community.Name);
        await db.SaveChangesAsync(ct);

        return await GetDetailAsync(community.Id, ct);
    }

    public async Task<AdminCommunityListDto> ListAllAsync(CommunityStatus? status = null, CancellationToken ct = default)
    {
        var total = await db.Communities.AsNoTracking().CountAsync(ct);
        var active = await db.Communities.AsNoTracking().CountAsync(c => c.Status == CommunityStatus.Active, ct);
        var passive = total - active;

        var query = db.Communities.AsNoTracking();
        if (status.HasValue)
        {
            query = query.Where(c => c.Status == status.Value);
        }

        var items = await ProjectCommunityListItemsAsync(query.OrderBy(c => c.Name), ct);

        return new AdminCommunityListDto(total, active, passive, items);
    }

    public async Task<AdminCommunityDetailDto> GetDetailAsync(int communityId, CancellationToken ct = default)
    {
        await eventService.MarkExpiredEventsCompletedAsync(ct);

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
                c.CreatedAt,
                c.UpdatedAt,
                ActiveMemberCount = c.Memberships.Count(m => m.Status == MembershipStatus.Active),
                PendingApplicationCount = c.Applications.Count(a => a.Status == ApplicationStatus.Pending),
                ActivePresident = c.PresidentAssignments
                    .Where(p => p.Status == AssignmentStatus.Active)
                    .Select(p => new PresidentInfoDto(
                        p.UserId,
                        p.User.FullName,
                        p.User.StudentNumber,
                        p.StartDate))
                    .FirstOrDefault()
            })
            .FirstOrDefaultAsync(ct);

        if (community is null)
        {
            throw new NotFoundException(ErrorCodes.CommunityNotFound, ErrorMessages.CommunityNotFound);
        }

        var history = await db.PresidentAssignments
            .AsNoTracking()
            .Where(p => p.CommunityId == communityId)
            .OrderByDescending(p => p.StartDate)
            .Select(p => new PresidentHistoryDto(
                p.UserId,
                p.User.FullName,
                p.StartDate,
                p.EndDate,
                p.Status))
            .ToListAsync(ct);

        var rawEvents = await db.Events
            .AsNoTracking()
            .Where(e => e.CommunityId == communityId)
            .OrderByDescending(e => e.StartTime)
            .Select(e => new
            {
                e.Id,
                e.CommunityId,
                CommunityName = community.Name,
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

        var events = rawEvents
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

        return new AdminCommunityDetailDto(
            community.Id,
            community.Name,
            community.FoundedYear,
            community.Description,
            community.AcademicAdvisor,
            community.ContactInfo,
            community.Status,
            StatusTexts.Get(community.Status),
            community.CreatedAt,
            community.UpdatedAt,
            community.ActivePresident,
            history,
            community.ActiveMemberCount,
            community.PendingApplicationCount,
            events);
    }

    public async Task<AdminDashboardDto> GetDashboardAsync(CancellationToken ct = default)
    {
        await eventService.MarkExpiredEventsCompletedAsync(ct);

        var totalCommunities = await db.Communities.AsNoTracking().CountAsync(ct);
        var activeCommunities = await db.Communities.AsNoTracking().CountAsync(c => c.Status == CommunityStatus.Active, ct);
        var passiveCommunities = totalCommunities - activeCommunities;

        var withPresident = await db.PresidentAssignments
            .AsNoTracking()
            .Where(p => p.Status == AssignmentStatus.Active)
            .Select(p => p.CommunityId)
            .Distinct()
            .CountAsync(ct);

        var withoutPresident = totalCommunities - withPresident;

        var pendingEventApprovals = await db.Events
            .AsNoTracking()
            .CountAsync(e => e.Status == EventStatus.PendingApproval, ct);

        var recentlyUpdated = await ProjectCommunityListItemsAsync(
            db.Communities.AsNoTracking().OrderByDescending(c => c.UpdatedAt).Take(5),
            ct);

        return new AdminDashboardDto(
            totalCommunities,
            activeCommunities,
            passiveCommunities,
            withPresident,
            withoutPresident,
            pendingEventApprovals,
            recentlyUpdated);
    }

    public async Task<IReadOnlyList<StudentOptionDto>> SearchStudentsAsync(
        string? search,
        CancellationToken ct = default)
    {
        var studentRoleId = await db.Roles
            .AsNoTracking()
            .Where(r => r.Name == AppRoles.Student)
            .Select(r => (int?)r.Id)
            .FirstOrDefaultAsync(ct);

        if (!studentRoleId.HasValue)
        {
            return [];
        }

        var studentUserIds = db.UserRoles
            .AsNoTracking()
            .Where(ur => ur.RoleId == studentRoleId.Value)
            .Select(ur => ur.UserId);

        var activePresidentUserIds = db.PresidentAssignments
            .AsNoTracking()
            .Where(p => p.Status == AssignmentStatus.Active)
            .Select(p => p.UserId);

        var query = db.Users
            .AsNoTracking()
            .Where(u =>
                u.AccountStatus == AccountStatus.Active &&
                studentUserIds.Contains(u.Id) &&
                !activePresidentUserIds.Contains(u.Id));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var pattern = $"%{term}%";
            query = query.Where(u =>
                EF.Functions.Like(u.FullName, pattern) ||
                (u.StudentNumber != null && EF.Functions.Like(u.StudentNumber, pattern)));
        }

        return await query
            .OrderBy(u => u.FullName)
            .Take(50)
            .Select(u => new StudentOptionDto(
                u.Id,
                u.FullName,
                u.StudentNumber,
                u.Department != null ? u.Department.Faculty.Name : null,
                u.Department != null ? u.Department.Name : null,
                false))
            .ToListAsync(ct);
    }

    private async Task<IReadOnlyList<AdminCommunityListItemDto>> ProjectCommunityListItemsAsync(
        IQueryable<Community> query,
        CancellationToken ct)
    {
        var raw = await query
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.FoundedYear,
                c.AcademicAdvisor,
                c.Status,
                President = c.PresidentAssignments
                    .Where(p => p.Status == AssignmentStatus.Active)
                    .Select(p => new PresidentInfoDto(
                        p.UserId,
                        p.User.FullName,
                        p.User.StudentNumber,
                        p.StartDate))
                    .FirstOrDefault(),
                EventCount = c.Events.Count(),
                ActiveMemberCount = c.Memberships.Count(m => m.Status == MembershipStatus.Active),
                PendingApplicationCount = c.Applications.Count(a => a.Status == ApplicationStatus.Pending),
                c.UpdatedAt
            })
            .ToListAsync(ct);

        return raw
            .Select(c => new AdminCommunityListItemDto(
                c.Id,
                c.Name,
                c.FoundedYear,
                c.AcademicAdvisor,
                c.Status,
                StatusTexts.Get(c.Status),
                c.President,
                c.EventCount,
                c.ActiveMemberCount,
                c.PendingApplicationCount,
                c.UpdatedAt))
            .ToList();
    }

    private async Task<AppUser> EnsureEligiblePresidentAsync(int userId, CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(userId.ToString(CultureInfo.InvariantCulture));
        if (user is null)
        {
            throw new NotFoundException(ErrorCodes.UserNotFound, ErrorMessages.UserNotFound);
        }

        if (user.AccountStatus != AccountStatus.Active || !await userManager.IsInRoleAsync(user, AppRoles.Student))
        {
            throw new ConflictException(ErrorCodes.PresidentNotEligible, ErrorMessages.PresidentNotEligible);
        }

        // AK-10: Bir öğrenci aynı anda yalnızca bir topluluğun aktif başkanı olabilir.
        var alreadyPresidentElsewhere = await db.PresidentAssignments
            .AsNoTracking()
            .AnyAsync(p => p.UserId == userId && p.Status == AssignmentStatus.Active, ct);

        if (alreadyPresidentElsewhere)
        {
            throw new ConflictException(ErrorCodes.PresidentAlreadyAssigned, ErrorMessages.PresidentAlreadyAssigned);
        }

        return user;
    }

    private static void ValidateCommunityFields(
        string? name,
        int? foundedYear,
        string? description,
        string? academicAdvisor,
        string? contactInfo,
        int currentYear)
    {
        var errors = new Dictionary<string, List<string>>();

        if (string.IsNullOrWhiteSpace(name))
        {
            AddError(errors, "name", "Topluluk adı zorunludur.");
        }
        else if (name.Trim().Length > 150)
        {
            AddError(errors, "name", "Topluluk adı en fazla 150 karakter olabilir.");
        }

        if (!foundedYear.HasValue)
        {
            AddError(errors, "foundedYear", "Kuruluş yılı zorunludur.");
        }
        else if (foundedYear.Value < 1900 || foundedYear.Value > currentYear)
        {
            AddError(errors, "foundedYear", $"Kuruluş yılı 1900 ile {currentYear} arasında olmalıdır.");
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            AddError(errors, "description", "Topluluk açıklaması zorunludur.");
        }

        if (string.IsNullOrWhiteSpace(academicAdvisor))
        {
            AddError(errors, "academicAdvisor", "Akademik danışman bilgisi zorunludur.");
        }
        else if (academicAdvisor.Trim().Length > 150)
        {
            AddError(errors, "academicAdvisor", "Akademik danışman bilgisi en fazla 150 karakter olabilir.");
        }

        if (string.IsNullOrWhiteSpace(contactInfo))
        {
            AddError(errors, "contactInfo", "İletişim bilgisi zorunludur.");
        }
        else if (contactInfo.Trim().Length > 250)
        {
            AddError(errors, "contactInfo", "İletişim bilgisi en fazla 250 karakter olabilir.");
        }

        if (errors.Count > 0)
        {
            throw new ValidationFailedException(errors.ToDictionary(k => k.Key, v => v.Value.ToArray()));
        }
    }

    private static void AddError(Dictionary<string, List<string>> errors, string key, string message)
    {
        if (!errors.TryGetValue(key, out var list))
        {
            list = [];
            errors[key] = list;
        }

        list.Add(message);
    }

    private static void EnsureIdentitySuccess(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            var msg = string.Join("; ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Identity rol işlemi başarısız: {msg}");
        }
    }
}

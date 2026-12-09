using System.Globalization;
using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Dtos.Admin;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public partial interface ICommunityAdminService
{
    Task<AdminCommunityDetailDto> AssignPresidentAsync(int adminId, int communityId, int userId, CancellationToken ct = default);
    Task<AdminCommunityDetailDto> RemovePresidentAsync(int adminId, int communityId, string? reason, CancellationToken ct = default);
    Task<IReadOnlyList<StudentOptionDto>> ListPresidentCandidatesAsync(int communityId, CancellationToken ct = default);
}

public sealed partial class CommunityAdminService
{
    public async Task<AdminCommunityDetailDto> AssignPresidentAsync(
        int adminId,
        int communityId,
        int userId,
        CancellationToken ct = default)
    {
        var community = await db.Communities.FirstOrDefaultAsync(c => c.Id == communityId, ct);
        if (community is null)
        {
            throw new NotFoundException(ErrorCodes.CommunityNotFound, ErrorMessages.CommunityNotFound);
        }

        if (community.Status == CommunityStatus.Passive)
        {
            throw new ConflictException(ErrorCodes.CommunityPassive, ErrorMessages.CommunityPassive);
        }

        var currentAssignment = await db.PresidentAssignments
            .FirstOrDefaultAsync(p => p.CommunityId == communityId && p.Status == AssignmentStatus.Active, ct);

        if (currentAssignment is not null && currentAssignment.UserId == userId)
        {
            throw new ConflictException(ErrorCodes.AlreadyPresident, ErrorMessages.AlreadyPresident);
        }

        var candidate = await EnsureEligiblePresidentAsync(userId, ct);

        var otherActiveMemberCount = await db.Memberships
            .AsNoTracking()
            .CountAsync(m =>
                m.CommunityId == communityId &&
                m.Status == MembershipStatus.Active &&
                (currentAssignment == null || m.UserId != currentAssignment.UserId), ct);

        var candidateIsMember = await db.Memberships
            .AsNoTracking()
            .AnyAsync(m =>
                m.CommunityId == communityId &&
                m.UserId == userId &&
                m.Status == MembershipStatus.Active, ct);

        if (otherActiveMemberCount > 0 && !candidateIsMember)
        {
            throw new ConflictException(ErrorCodes.PresidentNotMember, ErrorMessages.PresidentNotMember);
        }

        if (!candidateIsMember)
        {
            // BR-10: Mevcut başkan hariç aktif üye yoksa otomatik üyelik açılır (limit etkinse kontrol edilir).
            await settingsService.EnsureWithinApplicationLimitAsync(userId, ct);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        if (currentAssignment is not null)
        {
            // Önceki başkanın üyeliği sürer; yalnızca ataması sonlanır ve rolü kaldırılır.
            currentAssignment.Status = AssignmentStatus.Passive;
            currentAssignment.EndDate = now;
            currentAssignment.EndReason = "Yeni başkan atandı";

            auditLogger.Add(
                adminId,
                AuditActionType.PresidentRemoved,
                "PresidentAssignment",
                currentAssignment.Id,
                reason: currentAssignment.EndReason);

            await db.SaveChangesAsync(ct);

            var prevPresident = await userManager.FindByIdAsync(currentAssignment.UserId.ToString(CultureInfo.InvariantCulture));
            if (prevPresident is not null && await userManager.IsInRoleAsync(prevPresident, AppRoles.CommunityPresident))
            {
                var removeResult = await userManager.RemoveFromRoleAsync(prevPresident, AppRoles.CommunityPresident);
                EnsureIdentitySuccess(removeResult);
            }
        }

        var newAssignment = new PresidentAssignment
        {
            UserId = userId,
            CommunityId = communityId,
            AssignedById = adminId,
            StartDate = now,
            Status = AssignmentStatus.Active
        };
        db.PresidentAssignments.Add(newAssignment);
        community.UpdatedAt = now;
        await db.SaveChangesAsync(ct);

        if (!candidateIsMember)
        {
            var (termId, isFallback) = await termResolver.ResolveAsync(now, ct);
            db.Memberships.Add(new Membership
            {
                UserId = userId,
                CommunityId = communityId,
                AcademicTermId = termId,
                StartDate = now,
                Status = MembershipStatus.Active,
                SourcePresidentAssignmentId = newAssignment.Id
            });

            if (isFallback)
            {
                auditLogger.Add(
                    adminId,
                    AuditActionType.AcademicTermFallback,
                    "Membership",
                    communityId,
                    details: $"TermId={termId}",
                    result: "Uyari");
            }
        }

        auditLogger.Add(
            adminId,
            AuditActionType.PresidentAssigned,
            "PresidentAssignment",
            newAssignment.Id,
            details: $"CommunityId={communityId}, UserId={userId}");

        if (!await userManager.IsInRoleAsync(candidate, AppRoles.CommunityPresident))
        {
            var addResult = await userManager.AddToRoleAsync(candidate, AppRoles.CommunityPresident);
            EnsureIdentitySuccess(addResult);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return await GetDetailAsync(communityId, ct);
    }

    public async Task<AdminCommunityDetailDto> RemovePresidentAsync(
        int adminId,
        int communityId,
        string? reason,
        CancellationToken ct = default)
    {
        var community = await db.Communities.FirstOrDefaultAsync(c => c.Id == communityId, ct);
        if (community is null)
        {
            throw new NotFoundException(ErrorCodes.CommunityNotFound, ErrorMessages.CommunityNotFound);
        }

        var activeAssignment = await db.PresidentAssignments
            .FirstOrDefaultAsync(p => p.CommunityId == communityId && p.Status == AssignmentStatus.Active, ct);

        if (activeAssignment is null)
        {
            throw new ConflictException(ErrorCodes.NoActivePresident, ErrorMessages.NoActivePresident);
        }

        var trimmedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (trimmedReason is not null && trimmedReason.Length > 500)
        {
            throw new ValidationFailedException(
                "reason",
                "Gerekçe en fazla 500 karakter olabilir.",
                ErrorCodes.ValidationFailed,
                ErrorMessages.ValidationFailed);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        activeAssignment.Status = AssignmentStatus.Passive;
        activeAssignment.EndDate = now;
        activeAssignment.EndReason = trimmedReason;
        community.UpdatedAt = now;

        auditLogger.Add(
            adminId,
            AuditActionType.PresidentRemoved,
            "PresidentAssignment",
            activeAssignment.Id,
            reason: trimmedReason);

        var presidentUser = await userManager.FindByIdAsync(activeAssignment.UserId.ToString(CultureInfo.InvariantCulture));
        if (presidentUser is not null && await userManager.IsInRoleAsync(presidentUser, AppRoles.CommunityPresident))
        {
            var removeResult = await userManager.RemoveFromRoleAsync(presidentUser, AppRoles.CommunityPresident);
            EnsureIdentitySuccess(removeResult);
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return await GetDetailAsync(communityId, ct);
    }

    public async Task<IReadOnlyList<StudentOptionDto>> ListPresidentCandidatesAsync(
        int communityId,
        CancellationToken ct = default)
    {
        var exists = await db.Communities
            .AsNoTracking()
            .AnyAsync(c => c.Id == communityId, ct);

        if (!exists)
        {
            throw new NotFoundException(ErrorCodes.CommunityNotFound, ErrorMessages.CommunityNotFound);
        }

        var currentPresidentUserId = await db.PresidentAssignments
            .AsNoTracking()
            .Where(p => p.CommunityId == communityId && p.Status == AssignmentStatus.Active)
            .Select(p => (int?)p.UserId)
            .FirstOrDefaultAsync(ct);

        var activePresidentUserIds = db.PresidentAssignments
            .AsNoTracking()
            .Where(p => p.Status == AssignmentStatus.Active)
            .Select(p => p.UserId);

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

        var hasOtherActiveMembers = await db.Memberships
            .AsNoTracking()
            .AnyAsync(m =>
                m.CommunityId == communityId &&
                m.Status == MembershipStatus.Active &&
                (currentPresidentUserId == null || m.UserId != currentPresidentUserId.Value), ct);

        if (hasOtherActiveMembers)
        {
            return await db.Memberships
                .AsNoTracking()
                .Where(m =>
                    m.CommunityId == communityId &&
                    m.Status == MembershipStatus.Active &&
                    (currentPresidentUserId == null || m.UserId != currentPresidentUserId.Value) &&
                    m.User.AccountStatus == AccountStatus.Active &&
                    studentUserIds.Contains(m.UserId) &&
                    !activePresidentUserIds.Contains(m.UserId))
                .OrderBy(m => m.User.FullName)
                .Select(m => new StudentOptionDto(
                    m.UserId,
                    m.User.FullName,
                    m.User.StudentNumber,
                    m.User.Department != null ? m.User.Department.Faculty.Name : null,
                    m.User.Department != null ? m.User.Department.Name : null,
                    true))
                .ToListAsync(ct);
        }

        return await db.Users
            .AsNoTracking()
            .Where(u =>
                u.AccountStatus == AccountStatus.Active &&
                studentUserIds.Contains(u.Id) &&
                !activePresidentUserIds.Contains(u.Id))
            .OrderBy(u => u.FullName)
            .Select(u => new StudentOptionDto(
                u.Id,
                u.FullName,
                u.StudentNumber,
                u.Department != null ? u.Department.Faculty.Name : null,
                u.Department != null ? u.Department.Name : null,
                false))
            .ToListAsync(ct);
    }
}

using System.Globalization;
using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Dtos.Admin;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public partial interface ICommunityAdminService
{
    Task<AdminCommunityDetailDto> DeactivateAsync(int adminId, int communityId, string? reason, CancellationToken ct = default);
    Task<AdminCommunityDetailDto> ActivateAsync(int adminId, int communityId, CancellationToken ct = default);
}

public sealed partial class CommunityAdminService
{
    public async Task<AdminCommunityDetailDto> DeactivateAsync(
        int adminId,
        int communityId,
        string? reason,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ValidationFailedException(
                "reason",
                ErrorMessages.ReasonRequired,
                ErrorCodes.ReasonRequired,
                ErrorMessages.ReasonRequired);
        }

        var trimmedReason = reason.Trim();
        if (trimmedReason.Length > 500)
        {
            throw new ValidationFailedException(
                "reason",
                "Gerekçe en fazla 500 karakter olabilir.",
                ErrorCodes.ValidationFailed,
                ErrorMessages.ValidationFailed);
        }

        var community = await db.Communities.FirstOrDefaultAsync(c => c.Id == communityId, ct);
        if (community is null)
        {
            throw new NotFoundException(ErrorCodes.CommunityNotFound, ErrorMessages.CommunityNotFound);
        }

        if (community.Status == CommunityStatus.Passive)
        {
            throw new ConflictException(ErrorCodes.CommunityAlreadyPassive, ErrorMessages.CommunityAlreadyPassive);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // BR-06 & AK-11: Üyelik, etkinlik ve bekleyen başvuru durumları değiştirilmez.
        community.Status = CommunityStatus.Passive;
        community.UpdatedAt = now;

        auditLogger.Add(adminId, AuditActionType.CommunityPassivated, "Community", community.Id, reason: trimmedReason);

        var activeAssignment = await db.PresidentAssignments
            .FirstOrDefaultAsync(p => p.CommunityId == communityId && p.Status == AssignmentStatus.Active, ct);

        if (activeAssignment is not null)
        {
            // BR-11: Aktif başkanlık sonlandırılır ve rol kaldırılır.
            activeAssignment.Status = AssignmentStatus.Passive;
            activeAssignment.EndDate = now;
            activeAssignment.EndReason = "Topluluk pasife alındı";

            auditLogger.Add(
                adminId,
                AuditActionType.PresidentRemoved,
                "PresidentAssignment",
                activeAssignment.Id,
                reason: activeAssignment.EndReason);

            var presidentUser = await userManager.FindByIdAsync(activeAssignment.UserId.ToString(CultureInfo.InvariantCulture));
            if (presidentUser is not null && await userManager.IsInRoleAsync(presidentUser, AppRoles.CommunityPresident))
            {
                var roleResult = await userManager.RemoveFromRoleAsync(presidentUser, AppRoles.CommunityPresident);
                EnsureIdentitySuccess(roleResult);
            }
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return await GetDetailAsync(community.Id, ct);
    }

    public async Task<AdminCommunityDetailDto> ActivateAsync(
        int adminId,
        int communityId,
        CancellationToken ct = default)
    {
        var community = await db.Communities.FirstOrDefaultAsync(c => c.Id == communityId, ct);
        if (community is null)
        {
            throw new NotFoundException(ErrorCodes.CommunityNotFound, ErrorMessages.CommunityNotFound);
        }

        if (community.Status == CommunityStatus.Active)
        {
            throw new ConflictException(ErrorCodes.CommunityAlreadyActive, ErrorMessages.CommunityAlreadyActive);
        }

        // BR-11: Başkan otomatik geri gelmez.
        community.Status = CommunityStatus.Active;
        community.UpdatedAt = timeProvider.GetUtcNow().UtcDateTime;

        auditLogger.Add(adminId, AuditActionType.CommunityActivated, "Community", community.Id);
        await db.SaveChangesAsync(ct);

        return await GetDetailAsync(community.Id, ct);
    }
}

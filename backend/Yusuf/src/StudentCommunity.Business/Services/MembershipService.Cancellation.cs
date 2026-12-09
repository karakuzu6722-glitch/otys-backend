using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Dtos.Memberships;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public partial interface IMembershipService
{
    Task<MemberDto> CancelMembershipAsync(int adminId, int membershipId, string? reason, CancellationToken ct = default);
}

public sealed partial class MembershipService
{
    public async Task<MemberDto> CancelMembershipAsync(
        int adminId,
        int membershipId,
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

        var membership = await db.Memberships
            .Include(m => m.User)
                .ThenInclude(u => u.Department)
                    .ThenInclude(d => d!.Faculty)
            .Include(m => m.ManagementRoles)
            .FirstOrDefaultAsync(m => m.Id == membershipId, ct);

        if (membership is null)
        {
            throw new NotFoundException(ErrorCodes.MembershipNotFound, ErrorMessages.MembershipNotFound);
        }

        if (membership.Status != MembershipStatus.Active)
        {
            throw new ConflictException(ErrorCodes.MembershipNotActive, ErrorMessages.MembershipNotActive);
        }

        var isActivePresident = await db.PresidentAssignments
            .AsNoTracking()
            .AnyAsync(p =>
                p.CommunityId == membership.CommunityId &&
                p.UserId == membership.UserId &&
                p.Status == AssignmentStatus.Active, ct);

        if (isActivePresident)
        {
            throw new ConflictException(ErrorCodes.MembershipIsPresident, ErrorMessages.MembershipIsPresident);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        membership.Status = MembershipStatus.Cancelled;
        membership.EndDate = now;

        foreach (var activeRole in membership.ManagementRoles.Where(r => r.Status == AssignmentStatus.Active))
        {
            activeRole.Status = AssignmentStatus.Passive;
            activeRole.EndDate = now;
        }

        auditLogger.Add(
            adminId,
            AuditActionType.MembershipCancelled,
            "Membership",
            membership.Id,
            reason: trimmedReason,
            details: $"UserId={membership.UserId}, CommunityId={membership.CommunityId}");

        await db.SaveChangesAsync(ct);

        return new MemberDto(
            membership.Id,
            membership.UserId,
            membership.User.FullName,
            membership.User.StudentNumber,
            membership.User.Department?.Faculty.Name,
            membership.User.Department?.Name,
            membership.StartDate,
            false,
            null);
    }
}

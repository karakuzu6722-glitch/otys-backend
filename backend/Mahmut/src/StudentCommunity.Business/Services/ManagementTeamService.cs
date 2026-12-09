using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Dtos.Memberships;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public interface IManagementTeamService
{
    Task<ManagementTeamDto> ListAsync(int presidentId, int communityId, CancellationToken ct = default);
    Task<TeamRoleDto> AddAsync(int presidentId, int communityId, int membershipId, string? title, CancellationToken ct = default);
    Task<TeamRoleDto> EndAsync(int presidentId, int communityId, int roleId, CancellationToken ct = default);
}

public sealed class ManagementTeamService(
    AppDbContext db,
    IPresidentAccessService presidentAccessService,
    IAuditLogger auditLogger,
    TimeProvider timeProvider) : IManagementTeamService
{
    public async Task<ManagementTeamDto> ListAsync(int presidentId, int communityId, CancellationToken ct = default)
    {
        await presidentAccessService.EnsureActivePresidentAsync(presidentId, communityId, ct);

        var roles = await db.ManagementTeamRoles
            .AsNoTracking()
            .Where(r => r.Membership.CommunityId == communityId)
            .Select(r => new TeamRoleDto(
                r.Id,
                r.MembershipId,
                r.Membership.UserId,
                r.Membership.User.FullName,
                r.Title,
                r.StartDate,
                r.EndDate,
                r.Status))
            .ToListAsync(ct);

        var active = roles
            .Where(r => r.Status == AssignmentStatus.Active)
            .OrderBy(r => r.FullName)
            .ToList();

        var history = roles
            .Where(r => r.Status == AssignmentStatus.Passive)
            .OrderByDescending(r => r.EndDate)
            .ToList();

        return new ManagementTeamDto(active, history);
    }

    public async Task<TeamRoleDto> AddAsync(
        int presidentId,
        int communityId,
        int membershipId,
        string? title,
        CancellationToken ct = default)
    {
        await presidentAccessService.EnsureActivePresidentAsync(presidentId, communityId, ct);

        var communityStatus = await db.Communities
            .AsNoTracking()
            .Where(c => c.Id == communityId)
            .Select(c => (CommunityStatus?)c.Status)
            .FirstOrDefaultAsync(ct);

        if (communityStatus == CommunityStatus.Passive)
        {
            throw new ConflictException(ErrorCodes.CommunityPassive, ErrorMessages.CommunityPassive);
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ValidationFailedException(
                "title",
                ErrorMessages.TitleRequired,
                ErrorCodes.TitleRequired,
                ErrorMessages.TitleRequired);
        }

        var trimmedTitle = title.Trim();
        if (trimmedTitle.Length > 100)
        {
            throw new ValidationFailedException(
                "title",
                "Görev unvanı en fazla 100 karakter olabilir.",
                ErrorCodes.ValidationFailed,
                ErrorMessages.ValidationFailed);
        }

        var membership = await db.Memberships
            .AsNoTracking()
            .Where(m => m.Id == membershipId && m.CommunityId == communityId && m.Status == MembershipStatus.Active)
            .Select(m => new { m.Id, m.UserId, m.User.FullName })
            .FirstOrDefaultAsync(ct);

        if (membership is null)
        {
            throw new ConflictException(ErrorCodes.OnlyActiveMembers, ErrorMessages.OnlyActiveMembers);
        }

        var alreadyInTeam = await db.ManagementTeamRoles
            .AsNoTracking()
            .AnyAsync(r => r.MembershipId == membershipId && r.Status == AssignmentStatus.Active, ct);

        if (alreadyInTeam)
        {
            throw new ConflictException(ErrorCodes.AlreadyInTeam, ErrorMessages.AlreadyInTeam);
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var role = new ManagementTeamRole
        {
            MembershipId = membershipId,
            Title = trimmedTitle,
            StartDate = now,
            Status = AssignmentStatus.Active
        };
        db.ManagementTeamRoles.Add(role);
        await db.SaveChangesAsync(ct);

        auditLogger.Add(
            presidentId,
            AuditActionType.ManagementTeamMemberAdded,
            "ManagementTeamRole",
            role.Id,
            details: $"MembershipId={membershipId}, Title={trimmedTitle}");

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new TeamRoleDto(
            role.Id,
            role.MembershipId,
            membership.UserId,
            membership.FullName,
            role.Title,
            role.StartDate,
            role.EndDate,
            role.Status);
    }

    public async Task<TeamRoleDto> EndAsync(
        int presidentId,
        int communityId,
        int roleId,
        CancellationToken ct = default)
    {
        await presidentAccessService.EnsureActivePresidentAsync(presidentId, communityId, ct);

        var role = await db.ManagementTeamRoles
            .Include(r => r.Membership)
                .ThenInclude(m => m.User)
            .FirstOrDefaultAsync(r => r.Id == roleId && r.Membership.CommunityId == communityId, ct);

        if (role is null)
        {
            throw new NotFoundException(ErrorCodes.TeamRoleNotFound, ErrorMessages.TeamRoleNotFound);
        }

        if (role.Status == AssignmentStatus.Passive)
        {
            throw new ConflictException(ErrorCodes.TeamRoleAlreadyEnded, ErrorMessages.TeamRoleAlreadyEnded);
        }

        // Üyelik aktif kalmaya devam eder; yalnızca yönetim ekibi görevi sonlanır.
        var now = timeProvider.GetUtcNow().UtcDateTime;
        role.Status = AssignmentStatus.Passive;
        role.EndDate = now;

        auditLogger.Add(
            presidentId,
            AuditActionType.ManagementTeamMemberRemoved,
            "ManagementTeamRole",
            role.Id,
            details: $"MembershipId={role.MembershipId}, Title={role.Title}");

        await db.SaveChangesAsync(ct);

        return new TeamRoleDto(
            role.Id,
            role.MembershipId,
            role.Membership.UserId,
            role.Membership.User.FullName,
            role.Title,
            role.StartDate,
            role.EndDate,
            role.Status);
    }
}

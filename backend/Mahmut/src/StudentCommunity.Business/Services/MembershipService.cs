using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Dtos.Memberships;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public partial interface IMembershipService
{
    Task<IReadOnlyList<MemberDto>> ListActiveMembersAsync(int presidentId, int communityId, CancellationToken ct = default);
    Task<IReadOnlyList<MemberDto>> AdminListActiveMembersAsync(int communityId, CancellationToken ct = default);
}

public sealed partial class MembershipService(
    AppDbContext db,
    IPresidentAccessService presidentAccessService,
    IAuditLogger auditLogger,
    TimeProvider timeProvider) : IMembershipService
{
    public async Task<IReadOnlyList<MemberDto>> ListActiveMembersAsync(
        int presidentId,
        int communityId,
        CancellationToken ct = default)
    {
        await presidentAccessService.EnsureActivePresidentAsync(presidentId, communityId, ct);
        return await ListActiveMembersCoreAsync(communityId, ct);
    }

    public async Task<IReadOnlyList<MemberDto>> AdminListActiveMembersAsync(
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

        return await ListActiveMembersCoreAsync(communityId, ct);
    }

    private async Task<IReadOnlyList<MemberDto>> ListActiveMembersCoreAsync(int communityId, CancellationToken ct)
    {
        var activePresidentUserId = await db.PresidentAssignments
            .AsNoTracking()
            .Where(p => p.CommunityId == communityId && p.Status == AssignmentStatus.Active)
            .Select(p => (int?)p.UserId)
            .FirstOrDefaultAsync(ct);

        var members = await db.Memberships
            .AsNoTracking()
            .Where(m => m.CommunityId == communityId && m.Status == MembershipStatus.Active)
            .OrderBy(m => m.User.FullName)
            .Select(m => new
            {
                m.Id,
                m.UserId,
                m.User.FullName,
                m.User.StudentNumber,
                FacultyName = m.User.Department != null ? m.User.Department.Faculty.Name : null,
                DepartmentName = m.User.Department != null ? m.User.Department.Name : null,
                m.StartDate,
                ManagementTitle = m.ManagementRoles
                    .Where(r => r.Status == AssignmentStatus.Active)
                    .Select(r => r.Title)
                    .FirstOrDefault()
            })
            .ToListAsync(ct);

        return members
            .Select(m => new MemberDto(
                m.Id,
                m.UserId,
                m.FullName,
                m.StudentNumber,
                m.FacultyName,
                m.DepartmentName,
                m.StartDate,
                activePresidentUserId.HasValue && m.UserId == activePresidentUserId.Value,
                m.ManagementTitle))
            .ToList();
    }
}

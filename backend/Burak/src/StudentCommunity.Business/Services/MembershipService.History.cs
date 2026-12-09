using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Dtos.Memberships;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public partial interface IMembershipService
{
    Task<MyMembershipsDto> GetMyMembershipsAsync(int studentId, CancellationToken ct = default);
}

public sealed partial class MembershipService
{
    public async Task<MyMembershipsDto> GetMyMembershipsAsync(int studentId, CancellationToken ct = default)
    {
        var activePresidencyCommunityIds = await db.PresidentAssignments
            .AsNoTracking()
            .Where(p => p.UserId == studentId && p.Status == AssignmentStatus.Active)
            .Select(p => p.CommunityId)
            .ToListAsync(ct);

        var presidencySet = activePresidencyCommunityIds.ToHashSet();

        var activeRaw = await db.Memberships
            .AsNoTracking()
            .Where(m => m.UserId == studentId && m.Status == MembershipStatus.Active)
            .OrderBy(m => m.Community.Name)
            .Select(m => new
            {
                m.Id,
                m.CommunityId,
                CommunityName = m.Community.Name,
                TermName = m.AcademicTerm.Name,
                m.StartDate,
                ActiveManagementTitles = m.ManagementRoles
                    .Where(r => r.Status == AssignmentStatus.Active)
                    .Select(r => r.Title)
                    .ToList()
            })
            .ToListAsync(ct);

        var active = activeRaw
            .Select(m =>
            {
                var roles = new List<string>();
                if (presidencySet.Contains(m.CommunityId))
                {
                    roles.Add("Topluluk Başkanı");
                }

                roles.AddRange(m.ActiveManagementTitles);

                return new ActiveMembershipDto(
                    m.Id,
                    m.CommunityId,
                    m.CommunityName,
                    m.TermName,
                    m.StartDate,
                    roles);
            })
            .ToList();

        // FR-06: Geçmiş = Passive üyelikler (Cancelled hariç) + Passive başkanlıklar + Passive yönetim görevleri.
        var passiveMemberships = await db.Memberships
            .AsNoTracking()
            .Where(m => m.UserId == studentId && m.Status == MembershipStatus.Passive)
            .Select(m => new MembershipHistoryItemDto(
                "Membership",
                m.CommunityId,
                m.Community.Name,
                null,
                m.StartDate,
                m.EndDate ?? m.StartDate))
            .ToListAsync(ct);

        var passivePresidencies = await db.PresidentAssignments
            .AsNoTracking()
            .Where(p => p.UserId == studentId && p.Status == AssignmentStatus.Passive)
            .Select(p => new MembershipHistoryItemDto(
                "Presidency",
                p.CommunityId,
                p.Community.Name,
                "Topluluk Başkanı",
                p.StartDate,
                p.EndDate ?? p.StartDate))
            .ToListAsync(ct);

        var passiveRoles = await db.ManagementTeamRoles
            .AsNoTracking()
            .Where(r => r.Membership.UserId == studentId && r.Status == AssignmentStatus.Passive)
            .Select(r => new MembershipHistoryItemDto(
                "ManagementRole",
                r.Membership.CommunityId,
                r.Membership.Community.Name,
                r.Title,
                r.StartDate,
                r.EndDate ?? r.StartDate))
            .ToListAsync(ct);

        var history = passiveMemberships
            .Concat(passivePresidencies)
            .Concat(passiveRoles)
            .OrderByDescending(h => h.EndDate)
            .ToList();

        return new MyMembershipsDto(active, history);
    }
}

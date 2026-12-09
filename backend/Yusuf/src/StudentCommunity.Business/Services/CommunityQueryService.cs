using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Dtos.Communities;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public interface ICommunityQueryService
{
    Task<IReadOnlyList<CommunityListItemDto>> ListActiveAsync(CancellationToken ct = default);
}

public sealed class CommunityQueryService(AppDbContext db) : ICommunityQueryService
{
    public async Task<IReadOnlyList<CommunityListItemDto>> ListActiveAsync(CancellationToken ct = default)
    {
        var items = await db.Communities
            .AsNoTracking()
            .Where(c => c.Status == CommunityStatus.Active)
            .OrderBy(c => c.Name)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Description,
                c.FoundedYear,
                ActiveMemberCount = c.Memberships.Count(m => m.Status == MembershipStatus.Active)
            })
            .ToListAsync(ct);

        return items
            .Select(c => new CommunityListItemDto(
                c.Id,
                c.Name,
                TruncateDescription(c.Description),
                c.FoundedYear,
                c.ActiveMemberCount))
            .ToList();
    }

    private static string TruncateDescription(string description)
    {
        if (description.Length <= 200)
        {
            return description;
        }

        return description[..197] + "...";
    }
}

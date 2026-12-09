using Microsoft.EntityFrameworkCore;
using StudentCommunity.Business.Dtos.Common;
using StudentCommunity.Business.Exceptions;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public interface IPresidentAccessService
{
    Task EnsureActivePresidentAsync(int userId, int communityId, CancellationToken ct = default);
    Task<ManagedCommunityDto?> GetManagedCommunityAsync(int userId, CancellationToken ct = default);
}

public sealed class PresidentAccessService(AppDbContext db) : IPresidentAccessService
{
    public async Task EnsureActivePresidentAsync(int userId, int communityId, CancellationToken ct = default)
    {
        // BR-09, NFR-03: Yalnızca rol claim'ine değil aktif başkanlık atamasına bakılır.
        var isActivePresident = await db.PresidentAssignments
            .AsNoTracking()
            .AnyAsync(p =>
                p.UserId == userId &&
                p.CommunityId == communityId &&
                p.Status == AssignmentStatus.Active, ct);

        if (!isActivePresident)
        {
            throw new ForbiddenException();
        }
    }

    public async Task<ManagedCommunityDto?> GetManagedCommunityAsync(int userId, CancellationToken ct = default)
    {
        return await db.PresidentAssignments
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.Status == AssignmentStatus.Active)
            .Select(p => new ManagedCommunityDto(p.CommunityId, p.Community.Name))
            .FirstOrDefaultAsync(ct);
    }
}

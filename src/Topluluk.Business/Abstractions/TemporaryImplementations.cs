using Microsoft.EntityFrameworkCore;
using Topluluk.Business.Common;
using Topluluk.DataAccess;
using Topluluk.Entities.Shared;

namespace Topluluk.Business.Abstractions;

/// <summary>GEÇİCİ — Abidin'in uygulaması gelince silinir (DI kaydı TryAdd ile yapıldığından onunki önceliklidir).</summary>
public sealed class TemporaryCommunityAccessGuard(AppDbContext db, ICurrentUser currentUser) : ICommunityAccessGuard
{
    public async Task<bool> IsActivePresidentAsync(int communityId, CancellationToken ct = default)
    {
        if (currentUser.UserId is not int userId || !currentUser.IsInRole(Roles.President))
            return false;

        return await db.PresidentAssignments.AsNoTracking()
            .AnyAsync(a => a.UserId == userId && a.CommunityId == communityId && a.Status == "Aktif", ct);
    }
}

/// <summary>GEÇİCİ — Abidin'in AuditLogger'ı gelince silinir.</summary>
public sealed class TemporaryAuditLogger(AppDbContext db, TimeProvider time) : IAuditLogger
{
    public void Add(int userId, string action, string targetEntity, int targetId, string result, string? reason = null) =>
        db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Action = action,
            TargetEntity = targetEntity,
            TargetId = targetId,
            Timestamp = time.GetUtcNow().UtcDateTime,
            Result = result,
            Reason = reason,
        });
}

/// <summary>FR-21 kapsam dışı: hiçbir başvuruyu engellemez.</summary>
public sealed class NoApplicationLimitPolicy : IApplicationLimitPolicy
{
    public Task EnsureCanApplyAsync(int userId, CancellationToken ct = default) => Task.CompletedTask;
}

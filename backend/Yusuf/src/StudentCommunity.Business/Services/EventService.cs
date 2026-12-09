using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StudentCommunity.Business.Options;
using StudentCommunity.DataAccess;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public partial interface IEventService
{
    Task<int> MarkExpiredEventsCompletedAsync(CancellationToken ct = default);
}

public sealed partial class EventService(
    AppDbContext db,
    IPresidentAccessService presidentAccessService,
    IAuditLogger auditLogger,
    IOptions<FeatureOptions> featureOptions,
    TimeProvider timeProvider) : IEventService
{
    public async Task<int> MarkExpiredEventsCompletedAsync(CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var newStamp = Guid.NewGuid();

        // BR-08: Onay kuralından bağımsız olarak bitiş zamanı geçen yayımlanmış etkinlikler tamamlandı olur.
        var updated = await db.Events
            .Where(e => e.Status == EventStatus.Published && e.EndTime <= now)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(e => e.Status, EventStatus.Completed)
                .SetProperty(e => e.UpdatedAt, now)
                .SetProperty(e => e.ConcurrencyStamp, newStamp),
                ct);

        if (updated > 0)
        {
            foreach (var entry in db.ChangeTracker.Entries<Event>())
            {
                if (entry.State == EntityState.Unchanged &&
                    entry.Entity.Status == EventStatus.Published &&
                    entry.Entity.EndTime <= now)
                {
                    entry.Entity.Status = EventStatus.Completed;
                    entry.Entity.UpdatedAt = now;
                    entry.Entity.ConcurrencyStamp = newStamp;
                    entry.OriginalValues.SetValues(entry.CurrentValues);
                }
            }
        }

        return updated;
    }
}

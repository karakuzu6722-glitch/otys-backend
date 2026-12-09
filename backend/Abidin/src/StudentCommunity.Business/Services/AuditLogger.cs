using StudentCommunity.DataAccess;
using StudentCommunity.Entities;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Services;

public interface IAuditLogger
{
    void Add(
        int actorUserId,
        AuditActionType type,
        string targetEntity,
        int targetId,
        string? reason = null,
        string? details = null,
        string result = "Basarili");
}

public sealed class AuditLogger(AppDbContext db, TimeProvider timeProvider) : IAuditLogger
{
    public void Add(
        int actorUserId,
        AuditActionType type,
        string targetEntity,
        int targetId,
        string? reason = null,
        string? details = null,
        string result = "Basarili")
    {
        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = actorUserId,
            ActionType = type,
            TargetEntity = targetEntity,
            TargetId = targetId,
            Timestamp = timeProvider.GetUtcNow().UtcDateTime,
            Result = result,
            Reason = reason,
            Details = details
        });
    }
}

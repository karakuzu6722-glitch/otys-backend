using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Entities;

public class AuditLog
{
    public int Id { get; set; }
    public int ActorUserId { get; set; }
    public AppUser ActorUser { get; set; } = null!;
    public AuditActionType ActionType { get; set; }
    public string TargetEntity { get; set; } = string.Empty;
    public int TargetId { get; set; }
    public DateTime Timestamp { get; set; }
    public string Result { get; set; } = "Basarili";
    public string? Reason { get; set; }
    public string? Details { get; set; }
}

using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Entities;

public class PresidentAssignment
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public int CommunityId { get; set; }
    public Community Community { get; set; } = null!;
    public int AssignedById { get; set; }
    public AppUser AssignedBy { get; set; } = null!;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public AssignmentStatus Status { get; set; } = AssignmentStatus.Active;
    public string? EndReason { get; set; }
}

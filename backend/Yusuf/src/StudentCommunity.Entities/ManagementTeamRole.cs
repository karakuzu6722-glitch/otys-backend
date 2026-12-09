using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Entities;

public class ManagementTeamRole
{
    public int Id { get; set; }
    public int MembershipId { get; set; }
    public Membership Membership { get; set; } = null!;
    public string Title { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public AssignmentStatus Status { get; set; } = AssignmentStatus.Active;
}

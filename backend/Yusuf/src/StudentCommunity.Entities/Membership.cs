using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Entities;

public class Membership
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public AppUser User { get; set; } = null!;
    public int CommunityId { get; set; }
    public Community Community { get; set; } = null!;
    public int AcademicTermId { get; set; }
    public AcademicTerm AcademicTerm { get; set; } = null!;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public MembershipStatus Status { get; set; } = MembershipStatus.Active;
    public int? SourceApplicationId { get; set; }
    public MembershipApplication? SourceApplication { get; set; }
    public int? SourcePresidentAssignmentId { get; set; }
    public PresidentAssignment? SourcePresidentAssignment { get; set; }

    public ICollection<ManagementTeamRole> ManagementRoles { get; set; } = new List<ManagementTeamRole>();
}

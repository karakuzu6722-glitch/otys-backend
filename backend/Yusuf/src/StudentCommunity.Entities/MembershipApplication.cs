using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Entities;

public class MembershipApplication
{
    public int Id { get; set; }
    public int ApplicantId { get; set; }
    public AppUser Applicant { get; set; } = null!;
    public int CommunityId { get; set; }
    public Community Community { get; set; } = null!;
    public DateTime AppliedAt { get; set; }
    public ApplicationStatus Status { get; set; } = ApplicationStatus.Pending;
    public int? DecidedById { get; set; }
    public AppUser? DecidedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? RejectionReason { get; set; }
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}

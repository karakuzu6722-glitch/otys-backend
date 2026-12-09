using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Entities;

public class Community
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public int FoundedYear { get; set; }
    public string Description { get; set; } = string.Empty;
    public string AcademicAdvisor { get; set; } = string.Empty;
    public string ContactInfo { get; set; } = string.Empty;
    public CommunityStatus Status { get; set; } = CommunityStatus.Active;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();

    public ICollection<Membership> Memberships { get; set; } = new List<Membership>();
    public ICollection<MembershipApplication> Applications { get; set; } = new List<MembershipApplication>();
    public ICollection<PresidentAssignment> PresidentAssignments { get; set; } = new List<PresidentAssignment>();
    public ICollection<Event> Events { get; set; } = new List<Event>();
    public ICollection<Announcement> Announcements { get; set; } = new List<Announcement>();
}

using Topluluk.Entities.Shared;

namespace Topluluk.Entities.Membership;

/// <summary>DR-03 Üyelik başvurusu.</summary>
public class MembershipApplication
{
    public int Id { get; set; }

    public int ApplicantId { get; set; }
    public AppUser Applicant { get; set; } = null!;

    public int CommunityId { get; set; }
    public Community Community { get; set; } = null!;

    public DateTime AppliedAt { get; set; }

    /// <summary><see cref="ApplicationStatus"/> değerlerinden biri.</summary>
    public string Status { get; set; } = ApplicationStatus.Pending;

    public int? DecidedById { get; set; }
    public AppUser? DecidedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? RejectionReason { get; set; }

    /// <summary>SQL Server rowversion; eş zamanlı kararları engeller.</summary>
    public byte[]? RowVersion { get; set; }
}

public static class ApplicationStatus
{
    public const string Pending = "Beklemede";
    public const string Approved = "Onaylandı";
    public const string Rejected = "Reddedildi";
}

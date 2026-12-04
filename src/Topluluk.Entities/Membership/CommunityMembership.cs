using Topluluk.Entities.Shared;

namespace Topluluk.Entities.Membership;

/// <summary>DR-04 Üyelik. (Sınıf adı, isim alanıyla çakışmasın diye CommunityMembership.)</summary>
public class CommunityMembership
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

    /// <summary><see cref="MembershipStatus"/> değerlerinden biri.</summary>
    public string Status { get; set; } = MembershipStatus.Active;

    /// <summary>Başkan atamasıyla oluşan üyelikte boştur.</summary>
    public int? ApplicationId { get; set; }
    public MembershipApplication? Application { get; set; }
}

public static class MembershipStatus
{
    public const string Active = "Aktif";
    public const string Passive = "Pasif";
    public const string Cancelled = "İptal Edildi";
}

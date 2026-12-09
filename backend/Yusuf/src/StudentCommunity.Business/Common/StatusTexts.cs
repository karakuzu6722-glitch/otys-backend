using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Common;

public static class StatusTexts
{
    public static string Get(ApplicationStatus status) => status switch
    {
        ApplicationStatus.Pending => "Beklemede",
        ApplicationStatus.Approved => "Onaylandı",
        ApplicationStatus.Rejected => "Reddedildi",
        _ => status.ToString()
    };

    public static string Get(EventStatus status) => status switch
    {
        EventStatus.PendingApproval => "Onay Bekliyor",
        EventStatus.Published => "Yayımlandı",
        EventStatus.Rejected => "Reddedildi",
        EventStatus.Completed => "Tamamlandı",
        EventStatus.Cancelled => "İptal Edildi",
        _ => status.ToString()
    };

    public static string Get(CommunityStatus status) => status switch
    {
        CommunityStatus.Active => "Aktif",
        CommunityStatus.Passive => "Pasif",
        _ => status.ToString()
    };

    public static string Get(AccountStatus status) => status switch
    {
        AccountStatus.Active => "Aktif",
        AccountStatus.Passive => "Pasif",
        _ => status.ToString()
    };

    public static string Get(AssignmentStatus status) => status switch
    {
        AssignmentStatus.Active => "Aktif",
        AssignmentStatus.Passive => "Pasif",
        _ => status.ToString()
    };

    public static string Get(MembershipStatus status) => status switch
    {
        MembershipStatus.Active => "Aktif",
        MembershipStatus.Passive => "Pasif",
        MembershipStatus.Cancelled => "İptal Edildi",
        _ => status.ToString()
    };
}

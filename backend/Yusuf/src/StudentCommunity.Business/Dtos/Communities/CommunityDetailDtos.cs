using StudentCommunity.Business.Dtos.Announcements;
using StudentCommunity.Business.Dtos.Events;

namespace StudentCommunity.Business.Dtos.Communities;

public enum CurrentUserCommunityStatus
{
    None,
    PendingApplication,
    Member
}

public sealed record CommunityDetailDto(
    int Id,
    string Name,
    int FoundedYear,
    string Description,
    string AcademicAdvisor,
    string ContactInfo,
    int ActiveMemberCount,
    string? PresidentName,
    CurrentUserCommunityStatus CurrentUserStatus,
    IReadOnlyList<EventSummaryDto> Events,
    IReadOnlyList<AnnouncementDto> Announcements);

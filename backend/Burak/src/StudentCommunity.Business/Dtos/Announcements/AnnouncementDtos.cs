namespace StudentCommunity.Business.Dtos.Announcements;

public sealed record PresidentAnnouncementDto(
    int Id,
    int CommunityId,
    string CommunityName,
    string Title,
    string Content,
    DateTime PublishStart,
    DateTime PublishEnd,
    bool IsActive);

public sealed record AnnouncementCreateRequest(
    string? Title,
    string? Content,
    DateTime? PublishStart,
    DateTime? PublishEnd);

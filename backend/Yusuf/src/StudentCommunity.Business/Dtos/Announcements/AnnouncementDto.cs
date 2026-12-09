namespace StudentCommunity.Business.Dtos.Announcements;

public sealed record AnnouncementDto(
    int Id,
    int CommunityId,
    string CommunityName,
    string Title,
    string Content,
    DateTime PublishStart,
    DateTime PublishEnd);

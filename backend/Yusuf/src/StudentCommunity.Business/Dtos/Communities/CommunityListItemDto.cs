namespace StudentCommunity.Business.Dtos.Communities;

public sealed record CommunityListItemDto(
    int Id,
    string Name,
    string ShortDescription,
    int FoundedYear,
    int ActiveMemberCount);

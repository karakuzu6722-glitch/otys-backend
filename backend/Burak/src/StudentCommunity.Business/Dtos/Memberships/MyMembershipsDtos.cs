namespace StudentCommunity.Business.Dtos.Memberships;

public sealed record ActiveMembershipDto(
    int MembershipId,
    int CommunityId,
    string CommunityName,
    string TermName,
    DateTime StartDate,
    IReadOnlyList<string> Roles);

public sealed record MembershipHistoryItemDto(
    string Type,
    int CommunityId,
    string CommunityName,
    string? Title,
    DateTime StartDate,
    DateTime EndDate);

public sealed record MyMembershipsDto(
    IReadOnlyList<ActiveMembershipDto> Active,
    IReadOnlyList<MembershipHistoryItemDto> History);

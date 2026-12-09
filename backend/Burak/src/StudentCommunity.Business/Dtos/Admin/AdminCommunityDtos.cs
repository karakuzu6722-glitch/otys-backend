using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Dtos.Admin;

public sealed record PresidentInfoDto(
    int UserId,
    string FullName,
    string? StudentNumber,
    DateTime Since);

public sealed record PresidentHistoryDto(
    int UserId,
    string FullName,
    DateTime StartDate,
    DateTime? EndDate,
    AssignmentStatus Status);

public sealed record AdminCommunityListItemDto(
    int Id,
    string Name,
    int FoundedYear,
    string AcademicAdvisor,
    CommunityStatus Status,
    string StatusText,
    PresidentInfoDto? President,
    int EventCount,
    int ActiveMemberCount,
    int PendingApplicationCount,
    DateTime UpdatedAt);

public sealed record AdminCommunityListDto(
    int Total,
    int Active,
    int Passive,
    IReadOnlyList<AdminCommunityListItemDto> Items);

public sealed record AdminCommunityDetailDto(
    int Id,
    string Name,
    int FoundedYear,
    string Description,
    string AcademicAdvisor,
    string ContactInfo,
    CommunityStatus Status,
    string StatusText,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    PresidentInfoDto? President,
    IReadOnlyList<PresidentHistoryDto> PresidentHistory,
    int ActiveMemberCount,
    int PendingApplicationCount,
    IReadOnlyList<AdminEventDto> Events);

public sealed record AdminDashboardDto(
    int TotalCommunities,
    int ActiveCommunities,
    int PassiveCommunities,
    int WithPresident,
    int WithoutPresident,
    int PendingEventApprovals,
    IReadOnlyList<AdminCommunityListItemDto> RecentlyUpdated);

public sealed record StudentOptionDto(
    int UserId,
    string FullName,
    string? StudentNumber,
    string? FacultyName,
    string? DepartmentName,
    bool IsMember);

public sealed record CommunityUpsertRequest(
    string? Name,
    int? FoundedYear,
    string? Description,
    string? AcademicAdvisor,
    string? ContactInfo);

public sealed record CommunityCreateRequest(
    string? Name,
    int? FoundedYear,
    string? Description,
    string? AcademicAdvisor,
    string? ContactInfo,
    int? PresidentUserId = null);

using StudentCommunity.Business.Dtos.Applications;
using StudentCommunity.Business.Dtos.Events;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Dtos.President;

public sealed record PresidentEventCountsDto(
    int PendingApproval,
    int Published,
    int Rejected,
    int Completed,
    int Cancelled);

public sealed record PresidentDashboardDto(
    int CommunityId,
    string CommunityName,
    int FoundedYear,
    string AcademicAdvisor,
    string ContactInfo,
    CommunityStatus Status,
    DateTime PresidentSince,
    int PendingApplicationCount,
    DateTime? OldestPendingAppliedAt,
    int ActiveMemberCount,
    PresidentEventCountsDto EventCounts,
    IReadOnlyList<ApplicationReviewDto> RecentPendingApplications,
    IReadOnlyList<PresidentEventDto> RecentEvents);

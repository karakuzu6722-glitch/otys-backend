using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Dtos.Applications;

public sealed record MyApplicationDto(
    int Id,
    int CommunityId,
    string CommunityName,
    DateTime AppliedAt,
    ApplicationStatus Status,
    string StatusText,
    DateTime? DecidedAt,
    string? RejectionReason);

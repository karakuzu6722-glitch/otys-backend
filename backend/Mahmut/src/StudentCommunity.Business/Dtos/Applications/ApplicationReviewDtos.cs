using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Dtos.Applications;

public sealed record ApplicationReviewDto(
    int Id,
    int ApplicantUserId,
    string ApplicantName,
    string? StudentNumber,
    string? FacultyName,
    string? DepartmentName,
    DateTime AppliedAt,
    ApplicationStatus Status,
    string StatusText,
    DateTime? DecidedAt,
    string? RejectionReason);

public sealed record ApplicationCountsDto(
    int Pending,
    int Approved,
    int Rejected);

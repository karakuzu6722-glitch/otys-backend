using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Dtos.Events;

public sealed record AdminEventDto(
    int Id,
    int CommunityId,
    string CommunityName,
    string Name,
    string Description,
    string Location,
    DateTime StartTime,
    DateTime EndTime,
    EventStatus Status,
    string StatusText,
    DateTime CreatedAt,
    DateTime? DecidedAt,
    string? RejectionReason);

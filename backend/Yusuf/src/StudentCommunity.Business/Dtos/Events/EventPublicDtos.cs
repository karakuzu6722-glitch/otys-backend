using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Dtos.Events;

public sealed record EventResultDto(
    DateTime HeldOn,
    int ParticipantCount,
    string Summary);

public sealed record EventSummaryDto(
    int Id,
    int CommunityId,
    string CommunityName,
    string Name,
    string Location,
    DateTime StartTime,
    DateTime EndTime,
    EventStatus Status,
    string StatusText);

public sealed record EventDetailDto(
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
    EventResultDto? Result);

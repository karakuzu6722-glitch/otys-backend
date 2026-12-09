using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Dtos.Events;

public sealed record PresidentEventDto(
    int Id,
    string Name,
    string Description,
    string Location,
    DateTime StartTime,
    DateTime EndTime,
    EventStatus Status,
    string StatusText,
    DateTime CreatedAt,
    DateTime? DecidedAt,
    string? RejectionReason,
    EventResultDto? Result);

public sealed record EventUpsertRequest(
    string? Name,
    string? Description,
    string? Location,
    DateTime? StartTime,
    DateTime? EndTime);

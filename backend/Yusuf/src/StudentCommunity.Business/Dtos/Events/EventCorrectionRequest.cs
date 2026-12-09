namespace StudentCommunity.Business.Dtos.Events;

public sealed record EventCorrectionRequest(
    string? Name,
    string? Description,
    string? Location,
    DateTime? StartTime,
    DateTime? EndTime,
    string? Reason);

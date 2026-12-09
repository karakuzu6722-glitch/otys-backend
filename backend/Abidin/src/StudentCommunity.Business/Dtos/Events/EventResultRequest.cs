namespace StudentCommunity.Business.Dtos.Events;

public sealed record EventResultRequest(
    DateTime? HeldOn,
    int? ParticipantCount,
    string? Summary);

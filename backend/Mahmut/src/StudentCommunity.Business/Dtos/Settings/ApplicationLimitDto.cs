namespace StudentCommunity.Business.Dtos.Settings;

public sealed record ApplicationLimitDto(
    bool Enabled,
    int? Value,
    DateTime? UpdatedAt);

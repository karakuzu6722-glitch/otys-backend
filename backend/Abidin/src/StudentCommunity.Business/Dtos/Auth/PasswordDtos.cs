namespace StudentCommunity.Business.Dtos.Auth;

public sealed record ChangePasswordRequest(
    string? CurrentPassword,
    string? NewPassword,
    string? ConfirmNewPassword);

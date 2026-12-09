using StudentCommunity.Business.Dtos.Common;

namespace StudentCommunity.Business.Dtos.Auth;

public enum LoginStatus
{
    Succeeded,
    KvkkConsentRequired
}

public sealed record KvkkInfoDto(
    string Version,
    string Text);

public sealed record LoginRequest(
    string? Identifier,
    string? Password,
    bool? KvkkAccepted = null,
    string? KvkkVersion = null);

public sealed record MeDto(
    int Id,
    string FullName,
    string Email,
    string? StudentNumber,
    string? FacultyName,
    string? DepartmentName,
    IReadOnlyList<string> Roles,
    ManagedCommunityDto? ManagedCommunity);

public sealed record LoginResult(
    LoginStatus Status,
    int? UserId = null,
    MeDto? User = null,
    KvkkInfoDto? Kvkk = null);

public sealed record LoginResponse(
    LoginStatus Status,
    MeDto? User = null,
    KvkkInfoDto? Kvkk = null);

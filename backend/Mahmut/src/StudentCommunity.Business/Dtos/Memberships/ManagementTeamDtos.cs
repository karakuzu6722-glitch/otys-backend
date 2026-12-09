using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Business.Dtos.Memberships;

public sealed record TeamRoleDto(
    int RoleId,
    int MembershipId,
    int UserId,
    string FullName,
    string Title,
    DateTime StartDate,
    DateTime? EndDate,
    AssignmentStatus Status);

public sealed record ManagementTeamDto(
    IReadOnlyList<TeamRoleDto> Active,
    IReadOnlyList<TeamRoleDto> History);

public sealed record AddTeamRoleRequest(
    int MembershipId,
    string? Title);

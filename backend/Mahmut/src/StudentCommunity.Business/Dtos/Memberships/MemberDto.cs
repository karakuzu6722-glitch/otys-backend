namespace StudentCommunity.Business.Dtos.Memberships;

public sealed record MemberDto(
    int MembershipId,
    int UserId,
    string FullName,
    string? StudentNumber,
    string? FacultyName,
    string? DepartmentName,
    DateTime StartDate,
    bool IsPresident,
    string? ManagementTitle);

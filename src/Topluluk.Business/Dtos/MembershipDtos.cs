namespace Topluluk.Business.Dtos;

/// <summary>Liste yanıtı: boş listede Message doludur, ön yüz onu gösterir.</summary>
public record ListResult<T>(IReadOnlyList<T> Items, string? Message);

// FR-04
public record ApplicationCreatedDto(int Id, int CommunityId, string Status, DateTime AppliedAt, string Message);

// FR-05 — DecidedAt ve RejectionReason yalnızca "Reddedildi" durumunda dolu (BR-04).
public record MyApplicationDto(
    int Id, int CommunityId, string CommunityName, DateTime AppliedAt, string Status,
    DateTime? DecidedAt, string? RejectionReason);

// FR-10 — AK-09 geçici varsayımı: yalnızca ad soyad, öğrenci no, fakülte/bölüm.
public record PendingApplicationDto(
    int Id, string FullName, string? StudentNumber, string? Faculty, string? Department, DateTime AppliedAt);

// FR-11
public record RejectRequest(string? Reason);

public record DecisionResultDto(int Id, string Status, DateTime DecidedAt, string Message);

// FR-12
public record MemberDto(
    int MembershipId, int UserId, string FullName, string? StudentNumber, string? Faculty, string? Department,
    DateTime StartDate);

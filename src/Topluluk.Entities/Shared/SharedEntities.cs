using Microsoft.AspNetCore.Identity;

// GEÇİCİ: Bu dosyadaki varlıklar ekip arkadaşlarına aittir (User/Faculty/Department/AcademicTerm/AuditLog: Elif & Ahmet,
// Community/PresidentAssignment: Burak). Yalnızca üyelik modülünün derlenip test edilebilmesi için asgari alanlarla yazıldı.
// Gerçek sınıflar geldiğinde bu dosya silinir ve isim alanı güncellenir.
namespace Topluluk.Entities.Shared;

/// <summary>GEÇİCİ — DR-01 Kullanıcı.</summary>
public class AppUser : IdentityUser<int>
{
    public string FullName { get; set; } = "";
    public string? StudentNumber { get; set; }
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
}

/// <summary>GEÇİCİ — DR-09.</summary>
public class Faculty
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

/// <summary>GEÇİCİ — DR-09.</summary>
public class Department
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int FacultyId { get; set; }
    public Faculty Faculty { get; set; } = null!;
}

/// <summary>GEÇİCİ — DR-02 Topluluk (Burak).</summary>
public class Community
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Status { get; set; } = CommunityStatus.Active;
}

public static class CommunityStatus
{
    public const string Active = "Aktif";
    public const string Passive = "Pasif";
}

/// <summary>GEÇİCİ — DR-11 Başkan ataması (Burak).</summary>
public class PresidentAssignment
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int CommunityId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string Status { get; set; } = "Aktif";
}

/// <summary>GEÇİCİ — DR-10 Akademik dönem.</summary>
public class AcademicTerm
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
}

/// <summary>GEÇİCİ — DR-08 İşlem günlüğü (Abidin / Elif & Ahmet).</summary>
public class AuditLog
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Action { get; set; } = "";
    public string TargetEntity { get; set; } = "";
    public int TargetId { get; set; }
    public DateTime Timestamp { get; set; }
    public string Result { get; set; } = "";
    public string? Reason { get; set; }
}

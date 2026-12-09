using Microsoft.AspNetCore.Identity;
using StudentCommunity.Entities.Enums;

namespace StudentCommunity.Entities;

public class AppUser : IdentityUser<int>
{
    public string FullName { get; set; } = string.Empty;
    public string? StudentNumber { get; set; }
    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }
    public AccountStatus AccountStatus { get; set; } = AccountStatus.Active;
    public DateTime? KvkkConsentAt { get; set; }
    public string? KvkkTextVersion { get; set; }
    public DateTime CreatedAt { get; set; }
}

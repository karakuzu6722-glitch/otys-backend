using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Topluluk.Entities.Membership;
using Topluluk.Entities.Shared;

namespace Topluluk.DataAccess;

/// <summary>
/// GEÇİCİ — Ortak DbContext Elif & Ahmet'e aittir. Onların bağlamına yalnızca iki DbSet ve
/// <see cref="MembershipModelConfiguration.Apply"/> çağrısı eklenir; bu sınıf silinir.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<int>, int>(options)
{
    // Üyelik modülü
    public DbSet<MembershipApplication> MembershipApplications => Set<MembershipApplication>();
    public DbSet<CommunityMembership> Memberships => Set<CommunityMembership>();

    // GEÇİCİ ortak varlıklar
    public DbSet<Faculty> Faculties => Set<Faculty>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Community> Communities => Set<Community>();
    public DbSet<PresidentAssignment> PresidentAssignments => Set<PresidentAssignment>();
    public DbSet<AcademicTerm> AcademicTerms => Set<AcademicTerm>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        MembershipModelConfiguration.Apply(modelBuilder, Database.ProviderName);
    }
}

using Microsoft.EntityFrameworkCore;
using Topluluk.Entities.Membership;

namespace Topluluk.DataAccess;

/// <summary>
/// Üyelik modülünün tabloları (DR-03, DR-04). Ortak DbContext'in OnModelCreating'inde çağrılır:
/// <c>MembershipModelConfiguration.Apply(modelBuilder, Database.ProviderName);</c>
/// </summary>
public static class MembershipModelConfiguration
{
    public static void Apply(ModelBuilder modelBuilder, string? providerName = null)
    {
        // SQL Server'da Türkçe karakterli sabitler N'' ister; SQLite (testler) N önekini tanımaz.
        var n = providerName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true ? "" : "N";
        string S(string value) => $"{n}'{value}'";

        modelBuilder.Entity<MembershipApplication>(e =>
        {
            e.ToTable("MembershipApplications", t =>
            {
                // Durum değerleri + karar alanlarının duruma göre zorunluluğu (DR-03, BR-04).
                t.HasCheckConstraint("CK_MembershipApplications_Decision",
                    $"([Status] = {S(ApplicationStatus.Pending)} AND [DecidedById] IS NULL AND [DecidedAt] IS NULL AND [RejectionReason] IS NULL)" +
                    $" OR ([Status] = {S(ApplicationStatus.Approved)} AND [DecidedById] IS NOT NULL AND [DecidedAt] IS NOT NULL AND [RejectionReason] IS NULL)" +
                    $" OR ([Status] = {S(ApplicationStatus.Rejected)} AND [DecidedById] IS NOT NULL AND [DecidedAt] IS NOT NULL" +
                    " AND [RejectionReason] IS NOT NULL AND LTRIM(RTRIM([RejectionReason])) <> '')");
            });

            e.Property(x => x.Status).HasMaxLength(20).IsRequired()
                .IsConcurrencyToken(); // UPDATE ... WHERE Status = 'Beklemede': her sağlayıcıda çift kararı engeller
            e.Property(x => x.RejectionReason).HasMaxLength(500);
            e.Property(x => x.AppliedAt).HasColumnType("datetime2");
            e.Property(x => x.DecidedAt).HasColumnType("datetime2");
            e.Property(x => x.RowVersion).IsRowVersion();

            e.HasOne(x => x.Applicant).WithMany().HasForeignKey(x => x.ApplicantId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.DecidedBy).WithMany().HasForeignKey(x => x.DecidedById).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Community).WithMany().HasForeignKey(x => x.CommunityId).OnDelete(DeleteBehavior.Restrict);

            // BR-01 / DR-03: aynı öğrenci + topluluk için tek bekleyen başvuru.
            e.HasIndex(x => new { x.ApplicantId, x.CommunityId })
                .IsUnique()
                .HasFilter($"[Status] = '{ApplicationStatus.Pending}'")
                .HasDatabaseName("UX_MembershipApplications_SinglePending");
            e.HasIndex(x => new { x.CommunityId, x.Status, x.AppliedAt }); // FR-10 listesi
        });

        modelBuilder.Entity<CommunityMembership>(e =>
        {
            e.ToTable("Memberships", t => t.HasCheckConstraint("CK_Memberships_Status",
                $"[Status] IN ({S(MembershipStatus.Active)}, {S(MembershipStatus.Passive)}, {S(MembershipStatus.Cancelled)})"));

            e.Property(x => x.Status).HasMaxLength(20).IsRequired();
            e.Property(x => x.StartDate).HasColumnType("datetime2");
            e.Property(x => x.EndDate).HasColumnType("datetime2");

            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Community).WithMany().HasForeignKey(x => x.CommunityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AcademicTerm).WithMany().HasForeignKey(x => x.AcademicTermId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Application).WithMany().HasForeignKey(x => x.ApplicationId).OnDelete(DeleteBehavior.Restrict);

            // DR-04: aynı toplulukta tek aktif üyelik.
            e.HasIndex(x => new { x.UserId, x.CommunityId })
                .IsUnique()
                .HasFilter($"[Status] = '{MembershipStatus.Active}'")
                .HasDatabaseName("UX_Memberships_SingleActive");
            e.HasIndex(x => new { x.CommunityId, x.Status }); // FR-12 listesi
        });
    }
}

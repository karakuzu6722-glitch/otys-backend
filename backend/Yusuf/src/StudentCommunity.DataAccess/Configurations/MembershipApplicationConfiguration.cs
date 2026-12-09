using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentCommunity.Entities;

namespace StudentCommunity.DataAccess.Configurations;

public class MembershipApplicationConfiguration : IEntityTypeConfiguration<MembershipApplication>
{
    public void Configure(EntityTypeBuilder<MembershipApplication> builder)
    {
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.RejectionReason).HasMaxLength(500);
        builder.Property(x => x.ConcurrencyStamp).IsConcurrencyToken();

        builder.HasOne(x => x.Applicant)
            .WithMany()
            .HasForeignKey(x => x.ApplicantId);

        builder.HasOne(x => x.Community)
            .WithMany(x => x.Applications)
            .HasForeignKey(x => x.CommunityId);

        builder.HasOne(x => x.DecidedBy)
            .WithMany()
            .HasForeignKey(x => x.DecidedById);

        builder.HasIndex(x => new { x.ApplicantId, x.CommunityId })
            .IsUnique()
            .HasFilter("[Status] = 'Pending'");

        builder.HasIndex(x => new { x.CommunityId, x.Status, x.AppliedAt });
    }
}

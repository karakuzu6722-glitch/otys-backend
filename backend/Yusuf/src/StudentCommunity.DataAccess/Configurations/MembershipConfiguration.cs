using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentCommunity.Entities;

namespace StudentCommunity.DataAccess.Configurations;

public class MembershipConfiguration : IEntityTypeConfiguration<Membership>
{
    public void Configure(EntityTypeBuilder<Membership> builder)
    {
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId);

        builder.HasOne(x => x.Community)
            .WithMany(x => x.Memberships)
            .HasForeignKey(x => x.CommunityId);

        builder.HasOne(x => x.AcademicTerm)
            .WithMany()
            .HasForeignKey(x => x.AcademicTermId);

        builder.HasOne(x => x.SourceApplication)
            .WithMany()
            .HasForeignKey(x => x.SourceApplicationId);

        builder.HasOne(x => x.SourcePresidentAssignment)
            .WithMany()
            .HasForeignKey(x => x.SourcePresidentAssignmentId);

        builder.HasIndex(x => new { x.UserId, x.CommunityId })
            .IsUnique()
            .HasFilter("[Status] = 'Active'");
    }
}

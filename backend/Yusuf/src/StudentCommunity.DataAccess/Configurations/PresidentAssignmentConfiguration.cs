using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentCommunity.Entities;

namespace StudentCommunity.DataAccess.Configurations;

public class PresidentAssignmentConfiguration : IEntityTypeConfiguration<PresidentAssignment>
{
    public void Configure(EntityTypeBuilder<PresidentAssignment> builder)
    {
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.EndReason).HasMaxLength(500);

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId);

        builder.HasOne(x => x.Community)
            .WithMany(x => x.PresidentAssignments)
            .HasForeignKey(x => x.CommunityId);

        builder.HasOne(x => x.AssignedBy)
            .WithMany()
            .HasForeignKey(x => x.AssignedById);

        builder.HasIndex(x => x.CommunityId)
            .IsUnique()
            .HasFilter("[Status] = 'Active'");

        builder.HasIndex(x => x.UserId)
            .IsUnique()
            .HasFilter("[Status] = 'Active'");
    }
}

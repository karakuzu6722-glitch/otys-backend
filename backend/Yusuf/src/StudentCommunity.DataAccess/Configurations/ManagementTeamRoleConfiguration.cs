using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentCommunity.Entities;

namespace StudentCommunity.DataAccess.Configurations;

public class ManagementTeamRoleConfiguration : IEntityTypeConfiguration<ManagementTeamRole>
{
    public void Configure(EntityTypeBuilder<ManagementTeamRole> builder)
    {
        builder.Property(x => x.Title).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);

        builder.HasOne(x => x.Membership)
            .WithMany(x => x.ManagementRoles)
            .HasForeignKey(x => x.MembershipId);

        builder.HasIndex(x => x.MembershipId)
            .IsUnique()
            .HasFilter("[Status] = 'Active'");
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentCommunity.Entities;

namespace StudentCommunity.DataAccess.Configurations;

public class CommunityConfiguration : IEntityTypeConfiguration<Community>
{
    public void Configure(EntityTypeBuilder<Community> builder)
    {
        builder.Property(x => x.Name).IsRequired().HasMaxLength(150);
        builder.Property(x => x.NormalizedName).IsRequired().HasMaxLength(150);
        builder.Property(x => x.Description).IsRequired();
        builder.Property(x => x.AcademicAdvisor).IsRequired().HasMaxLength(150);
        builder.Property(x => x.ContactInfo).IsRequired().HasMaxLength(250);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.ConcurrencyStamp).IsConcurrencyToken();

        builder.HasIndex(x => x.NormalizedName).IsUnique();
    }
}

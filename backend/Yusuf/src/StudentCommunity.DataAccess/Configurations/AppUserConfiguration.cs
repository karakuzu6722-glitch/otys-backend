using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentCommunity.Entities;

namespace StudentCommunity.DataAccess.Configurations;

public class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.Property(x => x.FullName).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Email).HasMaxLength(150);
        builder.Property(x => x.StudentNumber).HasMaxLength(20);
        builder.Property(x => x.AccountStatus).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.KvkkTextVersion).HasMaxLength(20);

        builder.HasOne(x => x.Department)
            .WithMany()
            .HasForeignKey(x => x.DepartmentId);

        builder.HasIndex(x => x.StudentNumber)
            .IsUnique()
            .HasFilter("[StudentNumber] IS NOT NULL");
    }
}

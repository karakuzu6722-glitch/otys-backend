using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentCommunity.Entities;

namespace StudentCommunity.DataAccess.Configurations;

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.Property(x => x.ActionType).HasConversion<string>().HasMaxLength(50);
        builder.Property(x => x.TargetEntity).IsRequired().HasMaxLength(50);
        builder.Property(x => x.Result).IsRequired().HasMaxLength(30);
        builder.Property(x => x.Reason).HasMaxLength(500);
        builder.Property(x => x.Details).HasMaxLength(1000);

        builder.HasOne(x => x.ActorUser)
            .WithMany()
            .HasForeignKey(x => x.ActorUserId);

        builder.HasIndex(x => new { x.TargetEntity, x.TargetId });
        builder.HasIndex(x => x.Timestamp);
    }
}

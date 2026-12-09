using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentCommunity.Entities;

namespace StudentCommunity.DataAccess.Configurations;

public class EventConfiguration : IEntityTypeConfiguration<Event>
{
    public void Configure(EntityTypeBuilder<Event> builder)
    {
        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Description).IsRequired();
        builder.Property(x => x.Location).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.RejectionReason).HasMaxLength(500);
        builder.Property(x => x.ConcurrencyStamp).IsConcurrencyToken();

        builder.HasOne(x => x.Community)
            .WithMany(x => x.Events)
            .HasForeignKey(x => x.CommunityId);

        builder.HasOne(x => x.CreatedBy)
            .WithMany()
            .HasForeignKey(x => x.CreatedById);

        builder.HasOne(x => x.DecidedBy)
            .WithMany()
            .HasForeignKey(x => x.DecidedById);

        builder.HasOne(x => x.ResultRecordedBy)
            .WithMany()
            .HasForeignKey(x => x.ResultRecordedById);

        builder.HasIndex(x => new { x.CommunityId, x.Status, x.StartTime });
    }
}

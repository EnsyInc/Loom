using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.DataAccess.EntityFramework.Configuration;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnsyInc.Loom.DataAccess.Configuration;

internal static class SprintWorkItemConfig
{
    public static void Configure(this EntityTypeBuilder<SprintWorkItemEntity> builder)
    {
        builder.ConfigureBaseProperties();

        builder.Property(e => e.ExitReason)
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.HasOne<SprintEntity>()
            .WithMany()
            .HasForeignKey(e => e.SprintId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<WorkItemEntity>()
            .WithMany()
            .HasForeignKey(e => e.WorkItemId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<SprintEntity>()
            .WithMany()
            .HasForeignKey(e => e.CarriedOverFromSprintId)
            .OnDelete(DeleteBehavior.Restrict);

        // At most one open stint per item.
        builder.HasIndex(e => e.WorkItemId)
            .IsUnique()
            .HasFilter("[LeftAt] IS NULL AND [DeletedAt] IS NULL");

        builder.HasIndex(e => e.SprintId);
    }
}

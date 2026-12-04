using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.DataAccess.EntityFramework.Configuration;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnsyInc.Loom.DataAccess.Configuration;

internal static class WorkItemRevisionConfig
{
    public static void Configure(this EntityTypeBuilder<WorkItemRevisionEntity> builder)
    {
        builder.ConfigureBaseProperties();

        builder.Property(e => e.Kind)
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.HasOne<WorkItemEntity>()
            .WithMany()
            .HasForeignKey(e => e.WorkItemId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<UserEntity>()
            .WithMany()
            .HasForeignKey(e => e.ChangedById)
            .OnDelete(DeleteBehavior.Restrict);

        // An item's history is read oldest first.
        builder.HasIndex(e => new { e.WorkItemId, e.CreatedAt });
    }
}

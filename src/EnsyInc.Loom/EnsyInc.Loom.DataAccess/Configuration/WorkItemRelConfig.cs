using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.DataAccess.EntityFramework.Configuration;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnsyInc.Loom.DataAccess.Configuration;

internal static class WorkItemRelConfig
{
    public static void Configure(this EntityTypeBuilder<WorkItemRelEntity> builder)
    {
        builder.ConfigureBaseProperties();

        builder.HasOne<WorkItemRelTypeEntity>()
            .WithMany()
            .HasForeignKey(e => e.TypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<WorkItemEntity>()
            .WithMany()
            .HasForeignKey(e => e.SourceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<WorkItemEntity>()
            .WithMany()
            .HasForeignKey(e => e.TargetId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => new { e.TypeId, e.SourceId, e.TargetId })
            .IsUnique()
            .HasFilter("[DeletedAt] IS NULL");

        // An item's links are looked up from either end.
        builder.HasIndex(e => e.SourceId);
        builder.HasIndex(e => e.TargetId);

        builder.ToTable(t => t.HasCheckConstraint("CK_WorkItemRel_SourceTargetDifferent", "[SourceId] <> [TargetId]"));
    }
}

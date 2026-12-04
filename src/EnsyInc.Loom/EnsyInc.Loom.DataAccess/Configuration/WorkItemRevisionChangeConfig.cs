using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.DataAccess.EntityFramework.Configuration;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnsyInc.Loom.DataAccess.Configuration;

internal static class WorkItemRevisionChangeConfig
{
    public static void Configure(this EntityTypeBuilder<WorkItemRevisionChangeEntity> builder)
    {
        builder.ConfigureBaseProperties();

        builder.Property(e => e.Property)
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.HasOne<WorkItemRevisionEntity>()
            .WithMany()
            .HasForeignKey(e => e.RevisionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<TplWorkItemFieldEntity>()
            .WithMany()
            .HasForeignKey(e => e.FieldId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<WorkItemRelTypeEntity>()
            .WithMany()
            .HasForeignKey(e => e.RelTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        // OldRefId/NewRefId have no FK: they point at a different table depending on Property.
        builder.HasIndex(e => e.RevisionId);
    }
}

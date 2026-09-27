using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.DataAccess.EntityFramework.Configuration;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnsyInc.Loom.DataAccess.Configuration;

internal static class WorkItemFieldConfig
{
    public static void Configure(this EntityTypeBuilder<WorkItemFieldEntity> builder)
    {
        builder.ConfigureBaseProperties();

        builder.Property(e => e.ValueNumber)
            .HasPrecision(precision: 18, scale: 6);

        builder.HasOne<WorkItemEntity>()
            .WithMany()
            .HasForeignKey(e => e.WorkItemId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<TplWorkItemFieldEntity>()
            .WithMany()
            .HasForeignKey(e => e.FieldId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<TplWorkItemFieldOptionEntity>()
            .WithMany()
            .HasForeignKey(e => e.ValueOptionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<UserEntity>()
            .WithMany()
            .HasForeignKey(e => e.ValueUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // (WorkItemId, FieldId) covers every data type except MultiOption, which stores one row
        // per selected option instead of one row per field - see the index below.
        builder.HasIndex(e => new { e.WorkItemId, e.FieldId })
            .IsUnique()
            .HasFilter("[DeletedAt] IS NULL AND [ValueOptionId] IS NULL");

        builder.HasIndex(e => new { e.WorkItemId, e.FieldId, e.ValueOptionId })
            .IsUnique()
            .HasFilter("[DeletedAt] IS NULL AND [ValueOptionId] IS NOT NULL");

        builder.HasIndex(e => new { e.FieldId, e.ValueOptionId });
        builder.HasIndex(e => new { e.FieldId, e.ValueNumber });
        builder.HasIndex(e => new { e.FieldId, e.ValueDate });
        builder.HasIndex(e => new { e.FieldId, e.ValueUserId });

        builder.ToTable(t => t.HasCheckConstraint(
            "CK_WorkItemField_ExactlyOneValue",
            "(CASE WHEN [ValueText] IS NOT NULL THEN 1 ELSE 0 END + " +
            "CASE WHEN [ValueNumber] IS NOT NULL THEN 1 ELSE 0 END + " +
            "CASE WHEN [ValueDate] IS NOT NULL THEN 1 ELSE 0 END + " +
            "CASE WHEN [ValueBool] IS NOT NULL THEN 1 ELSE 0 END + " +
            "CASE WHEN [ValueOptionId] IS NOT NULL THEN 1 ELSE 0 END + " +
            "CASE WHEN [ValueUserId] IS NOT NULL THEN 1 ELSE 0 END) = 1"));
    }
}

using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.DataAccess.EntityFramework.Configuration;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnsyInc.Loom.DataAccess.Configuration;

internal static class SprintConfig
{
    public static void Configure(this EntityTypeBuilder<SprintEntity> builder)
    {
        builder.ConfigureBaseProperties();

        builder.Property(e => e.Name)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(e => e.StartDate)
            .HasColumnType("date");

        builder.Property(e => e.EndDate)
            .HasColumnType("date");

        builder.Property(e => e.Capacity)
            .HasPrecision(precision: 5, scale: 1);

        builder.Property(e => e.State)
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.HasOne<ProjectEntity>()
            .WithMany()
            .HasForeignKey(e => e.ProjectId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => new { e.ProjectId, e.Name })
            .IsUnique()
            .HasFilter("[DeletedAt] IS NULL");

        // At most one active sprint per project.
        builder.HasIndex(e => e.ProjectId)
            .IsUnique()
            .HasFilter("[State] = N'Active' AND [DeletedAt] IS NULL")
            .HasDatabaseName("IX_Sprints_ProjectId_Active");

        builder.ToTable(t => t.HasCheckConstraint("CK_Sprint_EndNotBeforeStart", "[EndDate] >= [StartDate]"));
    }
}

using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.DataAccess.EntityFramework.Configuration;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnsyInc.Loom.DataAccess.Configuration;

internal static class ProjectMemberConfig
{
    public static void Configure(this EntityTypeBuilder<ProjectMemberEntity> builder)
    {
        builder.ConfigureBaseProperties();

        builder.Property(e => e.Role)
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.HasOne<ProjectEntity>()
            .WithMany()
            .HasForeignKey(e => e.ProjectId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<UserEntity>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // At most one live membership per user per project.
        builder.HasIndex(e => new { e.ProjectId, e.UserId })
            .IsUnique()
            .HasFilter("[DeletedAt] IS NULL");

        // Looking up the projects a user can see.
        builder.HasIndex(e => e.UserId);
    }
}

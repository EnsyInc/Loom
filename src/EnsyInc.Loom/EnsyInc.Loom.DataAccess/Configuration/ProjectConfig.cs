using EnsyInc.Loom.DataAccess.Models;

using EnsyNet.DataAccess.EntityFramework.Configuration;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EnsyInc.Loom.DataAccess.Configuration;

internal static class ProjectConfig
{
    public static void Configure(this EntityTypeBuilder<ProjectEntity> builder)
    {
        builder.ConfigureBaseProperties();

        builder.Property(e => e.Name)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(e => e.Key)
            .IsRequired()
            .HasMaxLength(5);

        builder.HasIndex(e => e.Key)
            .IsUnique()
            .HasFilter("[DeletedAt] IS NULL");
    }
}

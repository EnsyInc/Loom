using EnsyInc.Loom.DataAccess.Configuration;
using EnsyInc.Loom.DataAccess.Models;

using Microsoft.EntityFrameworkCore;

namespace EnsyInc.Loom.DataAccess;

public sealed class LoomDbContext : DbContext
{
    public DbSet<ProjectEntity> Projects { get; init; }

    public DbSet<TplWorkItemStatusEntity> TplWorkItemStatuses { get; init; }

    public DbSet<TplWorkItemEntity> TplWorkItems { get; init; }

    public DbSet<TplWorkItemFieldEntity> TplWorkItemFields { get; init; }

    public DbSet<TplWorkItemFieldOptionEntity> TplWorkItemFieldOptions { get; init; }

    public DbSet<StatusTransitionEntity> StatusTransitions { get; init; }

    public DbSet<ProjectWorkItemTypeEntity> ProjectWorkItemTypes { get; init; }

    public DbSet<WorkItemTypeStatusEntity> WorkItemTypeStatuses { get; init; }

    public DbSet<UserEntity> Users { get; init; }

    public DbSet<WorkItemEntity> WorkItems { get; init; }

    public DbSet<WorkItemFieldEntity> WorkItemFields { get; init; }

    public DbSet<WorkItemRelTypeEntity> WorkItemRelTypes { get; init; }

    public DbSet<WorkItemRelEntity> WorkItemRels { get; init; }

    public DbSet<WorkItemRevisionEntity> WorkItemRevisions { get; init; }

    public DbSet<WorkItemRevisionChangeEntity> WorkItemRevisionChanges { get; init; }

    public DbSet<SprintEntity> Sprints { get; init; }

    public DbSet<SprintWorkItemEntity> SprintWorkItems { get; init; }

    public DbSet<SavedQueryEntity> SavedQueries { get; init; }

    public DbSet<ProjectMemberEntity> ProjectMembers { get; init; }

    public LoomDbContext(DbContextOptions<LoomDbContext> options) : base(options)
    {
        ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ProjectEntity>().Configure();
        modelBuilder.Entity<TplWorkItemStatusEntity>().Configure();
        modelBuilder.Entity<TplWorkItemEntity>().Configure();
        modelBuilder.Entity<TplWorkItemFieldEntity>().Configure();
        modelBuilder.Entity<TplWorkItemFieldOptionEntity>().Configure();
        modelBuilder.Entity<StatusTransitionEntity>().Configure();
        modelBuilder.Entity<ProjectWorkItemTypeEntity>().Configure();
        modelBuilder.Entity<WorkItemTypeStatusEntity>().Configure();
        modelBuilder.Entity<UserEntity>().Configure();
        modelBuilder.Entity<WorkItemEntity>().Configure();
        modelBuilder.Entity<WorkItemFieldEntity>().Configure();
        modelBuilder.Entity<WorkItemRelTypeEntity>().Configure();
        modelBuilder.Entity<WorkItemRelEntity>().Configure();
        modelBuilder.Entity<WorkItemRevisionEntity>().Configure();
        modelBuilder.Entity<WorkItemRevisionChangeEntity>().Configure();
        modelBuilder.Entity<SprintEntity>().Configure();
        modelBuilder.Entity<SprintWorkItemEntity>().Configure();
        modelBuilder.Entity<SavedQueryEntity>().Configure();
        modelBuilder.Entity<ProjectMemberEntity>().Configure();
    }
}

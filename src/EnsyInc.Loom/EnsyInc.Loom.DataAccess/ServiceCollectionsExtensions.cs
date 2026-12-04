using EnsyInc.Loom.Core.Config;
using EnsyInc.Loom.DataAccess.Abstractions;
using EnsyInc.Loom.DataAccess.Implementations;

using EnsyNet.Core.Configurations;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EnsyInc.Loom.DataAccess;

public static class ServiceCollectionsExtensions
{
    public static IServiceCollection AddDataAccess(this IServiceCollection services, IConfiguration config)
    {
        services.AddRequiredConfiguration<DbConfig>(config, out var dbConfig);
        var dbContextOptions = GetDbContextOptions(dbConfig);
        services.AddSingleton(dbContextOptions);

        services.AddDbContextFactory<LoomDbContext>();

        return services.AddRepos();
    }

    private static IServiceCollection AddRepos(this IServiceCollection services)
        => services
            .AddScoped<IUnitOfWork, UnitOfWork>()
            .AddScoped<IProjectRepo, ProjectRepo>()
            .AddScoped<ITplWorkItemStatusRepo, TplWorkItemStatusRepo>()
            .AddScoped<ITplWorkItemRepo, TplWorkItemRepo>()
            .AddScoped<ITplWorkItemFieldRepo, TplWorkItemFieldRepo>()
            .AddScoped<ITplWorkItemFieldOptionRepo, TplWorkItemFieldOptionRepo>()
            .AddScoped<IStatusTransitionRepo, StatusTransitionRepo>()
            .AddScoped<IProjectWorkItemTypeRepo, ProjectWorkItemTypeRepo>()
            .AddScoped<IWorkItemTypeStatusRepo, WorkItemTypeStatusRepo>()
            .AddScoped<IUserRepo, UserRepo>()
            .AddScoped<IWorkItemRepo, WorkItemRepo>()
            .AddScoped<IWorkItemFieldRepo, WorkItemFieldRepo>()
            .AddScoped<IWorkItemRelTypeRepo, WorkItemRelTypeRepo>()
            .AddScoped<IWorkItemRelRepo, WorkItemRelRepo>()
            .AddScoped<IWorkItemRevisionRepo, WorkItemRevisionRepo>()
            .AddScoped<IWorkItemRevisionChangeRepo, WorkItemRevisionChangeRepo>()
            .AddScoped<ISprintRepo, SprintRepo>()
            .AddScoped<ISprintWorkItemRepo, SprintWorkItemRepo>()
            .AddScoped<ISavedQueryRepo, SavedQueryRepo>()
            .AddScoped<IWorkItemQueryRepo, WorkItemQueryRepo>()
            .AddScoped<IProjectMemberRepo, ProjectMemberRepo>();

    private static DbContextOptions<LoomDbContext> GetDbContextOptions(DbConfig dbConfig)
        => new DbContextOptionsBuilder<LoomDbContext>()
            .UseSqlServer(dbConfig.ConnectionString, opts =>
            {
                opts.MigrationsAssembly("EnsyInc.Loom.Migrations")
                    .EnableRetryOnFailure();
            }).Options;
}

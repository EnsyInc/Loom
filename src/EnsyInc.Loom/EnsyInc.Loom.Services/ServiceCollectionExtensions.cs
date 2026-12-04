using EnsyInc.Loom.Services.Abstractions;
using EnsyInc.Loom.Services.Implementations;

using Microsoft.Extensions.DependencyInjection;

namespace EnsyInc.Loom.Services;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
        => services
            .AddScoped<IProjectsService, ProjectsService>()
            .AddScoped<ITplWorkItemStatusesService, TplWorkItemStatusesService>()
            .AddScoped<ITplWorkItemsService, TplWorkItemsService>()
            .AddScoped<IWorkItemTypeStatusesService, WorkItemTypeStatusesService>()
            .AddScoped<IStatusTransitionsService, StatusTransitionsService>()
            .AddScoped<ITplWorkItemFieldsService, TplWorkItemFieldsService>()
            .AddScoped<ITplWorkItemFieldOptionsService, TplWorkItemFieldOptionsService>()
            .AddScoped<IProjectWorkItemTypesService, ProjectWorkItemTypesService>()
            .AddScoped<IUsersService, UsersService>()
            .AddScoped<IWorkItemsService, WorkItemsService>()
            .AddScoped<IWorkItemFieldsService, WorkItemFieldsService>()
            .AddScoped<IWorkItemRelTypesService, WorkItemRelTypesService>()
            .AddScoped<IWorkItemLinksService, WorkItemLinksService>()
            .AddScoped<IWorkItemHistoryService, WorkItemHistoryService>()
            .AddScoped<ISprintsService, SprintsService>()
            .AddScoped<ISprintMembershipService, SprintMembershipService>()
            .AddScoped<IWorkItemQueriesService, WorkItemQueriesService>()
            .AddScoped<ISavedQueriesService, SavedQueriesService>()
            .AddScoped<IProjectMembersService, ProjectMembersService>()
            .AddScoped<WorkItemHistoryWriter>()
            .AddScoped<SprintMembershipWriter>()
            .AddScoped<ProjectAccess>();
}

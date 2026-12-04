namespace EnsyInc.Loom.Core.Models;

/// <summary>
/// How to order a work item query. <see cref="FieldId"/> is set only when sorting by
/// <see cref="WorkItemSortBy.Field"/>.
/// </summary>
public sealed record WorkItemSort(WorkItemSortBy By, Guid? FieldId, SortDirection Direction);

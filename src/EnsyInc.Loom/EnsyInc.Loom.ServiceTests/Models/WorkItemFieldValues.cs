namespace EnsyInc.Loom.ServiceTests.Models;

public sealed record SetWorkItemFieldValueRequest(
    string? ValueText,
    decimal? ValueNumber,
    DateTime? ValueDate,
    bool? ValueBool,
    Guid? ValueOptionId,
    Guid? ValueUserId);

public sealed record GetWorkItemFieldValueResponse(
    Guid Id,
    Guid WorkItemId,
    Guid FieldId,
    string? ValueText,
    decimal? ValueNumber,
    DateTime? ValueDate,
    bool? ValueBool,
    Guid? ValueOptionId,
    Guid? ValueUserId,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public sealed record GetWorkItemFieldValuesResponse(IEnumerable<GetWorkItemFieldValueResponse> FieldValues);

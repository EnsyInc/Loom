using JetBrains.Annotations;

namespace EnsyInc.Loom.Api.Models;

/// <summary>Fields for setting a work item's custom field value. Exactly one value must be set.</summary>
/// <param name="ValueText">The value, for a Text field.</param>
/// <param name="ValueNumber">The value, for a Number field.</param>
/// <param name="ValueDate">The value, for a Date or DateTime field.</param>
/// <param name="ValueBool">The value, for a Bool field.</param>
/// <param name="ValueOptionId">The selected option, for an Option field. MultiOption fields use the dedicated options endpoints instead.</param>
/// <param name="ValueUserId">The referenced user, for a User field.</param>
[PublicAPI]
public sealed record SetWorkItemFieldValueRequest(
    string? ValueText,
    decimal? ValueNumber,
    DateTime? ValueDate,
    bool? ValueBool,
    Guid? ValueOptionId,
    Guid? ValueUserId);

/// <summary>A single custom field value on a work item.</summary>
/// <param name="Id">The value row's unique identifier.</param>
/// <param name="WorkItemId">The work item this value belongs to.</param>
/// <param name="FieldId">The field this is a value of.</param>
/// <param name="ValueText">The value, for a Text field.</param>
/// <param name="ValueNumber">The value, for a Number field.</param>
/// <param name="ValueDate">The value, for a Date or DateTime field.</param>
/// <param name="ValueBool">The value, for a Bool field.</param>
/// <param name="ValueOptionId">The selected option, for an Option or MultiOption field.</param>
/// <param name="ValueUserId">The referenced user, for a User field.</param>
/// <param name="CreatedAt">When the value was set, in UTC.</param>
/// <param name="UpdatedAt">When the value was last updated, in UTC. Populated when the value is set.</param>
[PublicAPI]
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

/// <summary>A list of custom field values.</summary>
/// <param name="FieldValues">The field values.</param>
[PublicAPI]
public sealed record GetWorkItemFieldValuesResponse(IEnumerable<GetWorkItemFieldValueResponse> FieldValues);

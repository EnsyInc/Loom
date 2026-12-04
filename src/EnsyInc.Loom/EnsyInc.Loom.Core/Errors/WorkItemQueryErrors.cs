using EnsyNet.Core.Results;

namespace EnsyInc.Loom.Core.Errors;

/// <summary>
/// The query's filter or sort doesn't validate against the current field definitions.
/// <see cref="Errors"/> maps the offending part (e.g. <c>Filter.Fields[2].Values</c>) to what is wrong with it.
/// </summary>
public sealed record WorkItemQueryInvalidError(IReadOnlyDictionary<string, string> Errors) : Error(ErrorCodes.WorkItemQueryInvalidError, "The work item query is invalid.");

using EnsyInc.Loom.Api.Models;
using EnsyInc.Loom.Core.Models;

using FluentValidation;

namespace EnsyInc.Loom.Api.Validators;

// Only the request's shape is checked here. Whether its field conditions and sort fit the fields they
// name (op per data type, value formats, options, users) needs the field definitions, so the service
// checks that (see WorkItemFilterValidator).

public sealed class WorkItemFilterRequestValidator : AbstractValidator<WorkItemFilterRequest>
{
    public const int MaxFieldConditions = 20;

    private const string EmptyListMessage = "Must not be empty. Leave it out for no restriction.";

    public WorkItemFilterRequestValidator()
    {
        RuleFor(x => x.ProjectIds).NotEmpty().WithMessage(EmptyListMessage).When(x => x.ProjectIds is not null);
        RuleFor(x => x.TypeIds).NotEmpty().WithMessage(EmptyListMessage).When(x => x.TypeIds is not null);
        RuleFor(x => x.StatusIds).NotEmpty().WithMessage(EmptyListMessage).When(x => x.StatusIds is not null);
        RuleFor(x => x.StatusCategories).NotEmpty().WithMessage(EmptyListMessage).When(x => x.StatusCategories is not null);
        RuleFor(x => x.ParentIds).NotEmpty().WithMessage(EmptyListMessage).When(x => x.ParentIds is not null);

        RuleFor(x => x.Assignee!)
            .Must(a => a.UserIds is not null || a.Me == true || a.Unassigned == true)
            .WithMessage("Set at least one of userIds, me or unassigned, or leave assignee out.")
            .When(x => x.Assignee is not null);
        RuleFor(x => x.Assignee!.UserIds).NotEmpty().WithMessage(EmptyListMessage).When(x => x.Assignee?.UserIds is not null);

        RuleFor(x => x.Sprint!)
            .Must(s => s.SprintIds is not null || s.Active == true || s.Backlog == true)
            .WithMessage("Set at least one of sprintIds, active or backlog, or leave sprint out.")
            .When(x => x.Sprint is not null);
        RuleFor(x => x.Sprint!.SprintIds).NotEmpty().WithMessage(EmptyListMessage).When(x => x.Sprint?.SprintIds is not null);

        RuleFor(x => x.Fields)
            .NotEmpty().WithMessage(EmptyListMessage)
            .Must(f => f!.Count() <= MaxFieldConditions).WithMessage($"At most {MaxFieldConditions} field conditions are allowed.")
            .When(x => x.Fields is not null);
        RuleForEach(x => x.Fields).SetValidator(new FieldConditionRequestValidator());
    }
}

public sealed class FieldConditionRequestValidator : AbstractValidator<FieldConditionRequest>
{
    public FieldConditionRequestValidator()
    {
        RuleFor(x => x.FieldId).NotEqual(Guid.Empty);
        RuleFor(x => x.Op).IsInEnum();
    }
}

public sealed class WorkItemSortRequestValidator : AbstractValidator<WorkItemSortRequest>
{
    public WorkItemSortRequestValidator()
    {
        RuleFor(x => x.By).IsInEnum();
        RuleFor(x => x.Direction).IsInEnum().When(x => x.Direction is not null);
        RuleFor(x => x.FieldId)
            .NotNull().WithMessage("Required when sorting by Field.")
            .NotEqual(Guid.Empty)
            .When(x => x.By == WorkItemSortBy.Field);
        RuleFor(x => x.FieldId)
            .Null().WithMessage("Only allowed when sorting by Field.")
            .When(x => x.By != WorkItemSortBy.Field);
    }
}

public sealed class QueryWorkItemsRequestValidator : AbstractValidator<QueryWorkItemsRequest>
{
    public QueryWorkItemsRequestValidator()
    {
        RuleFor(x => x.Filter!).SetValidator(new WorkItemFilterRequestValidator()).When(x => x.Filter is not null);
        RuleFor(x => x.Sort!).SetValidator(new WorkItemSortRequestValidator()).When(x => x.Sort is not null);
    }
}

/// <summary>Checks the <c>offset</c>/<c>limit</c> query-string parameters of the query-running endpoints.</summary>
internal static class QueryPagingValidator
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 200;

    /// <summary>The validation errors, keyed by parameter name, or null when both are valid.</summary>
    public static Dictionary<string, string>? Validate(int offset, int limit)
    {
        var errors = new Dictionary<string, string>();
        if (offset < 0)
        {
            errors["offset"] = "Must be 0 or greater.";
        }

        if (limit is < 1 or > MaxLimit)
        {
            errors["limit"] = $"Must be between 1 and {MaxLimit}.";
        }

        return errors.Count > 0 ? errors : null;
    }
}

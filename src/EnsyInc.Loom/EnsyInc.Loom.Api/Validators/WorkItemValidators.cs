using EnsyInc.Loom.Api.Models;

using FluentValidation;

namespace EnsyInc.Loom.Api.Validators;

public sealed class WorkItemFieldValueRequestValidator : AbstractValidator<WorkItemFieldValueRequest>
{
    public WorkItemFieldValueRequestValidator()
    {
        RuleFor(x => x.FieldId).NotEqual(Guid.Empty);
        RuleFor(x => x.ValueNumber).PrecisionScale(18, 6, false).When(x => x.ValueNumber.HasValue);
        RuleFor(x => x).Must(HasExactlyOneValueSet).WithMessage("Exactly one value must be set.").WithName("FieldValues");
    }

    private static bool HasExactlyOneValueSet(WorkItemFieldValueRequest value)
    {
        var count = 0;

        if (value.ValueText is not null)
        {
            count++;
        }

        if (value.ValueNumber is not null)
        {
            count++;
        }

        if (value.ValueDate is not null)
        {
            count++;
        }

        if (value.ValueBool is not null)
        {
            count++;
        }

        if (value.ValueOptionId is not null)
        {
            count++;
        }

        if (value.ValueUserId is not null)
        {
            count++;
        }

        return count == 1;
    }
}

public sealed class CreateWorkItemRequestValidator : AbstractValidator<CreateWorkItemRequest>
{
    public CreateWorkItemRequestValidator()
    {
        RuleFor(x => x.ProjectId).NotEqual(Guid.Empty);
        RuleFor(x => x.TypeId).NotEqual(Guid.Empty);
        RuleFor(x => x.Title).NotEmpty().MaximumLength(512);
        RuleFor(x => x.Points).PrecisionScale(5, 1, false).GreaterThanOrEqualTo(0).When(x => x.Points.HasValue);
        RuleForEach(x => x.FieldValues).SetValidator(new WorkItemFieldValueRequestValidator());
    }
}

public sealed class UpdateWorkItemRequestValidator : AbstractValidator<UpdateWorkItemRequest>
{
    public UpdateWorkItemRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(512);
        RuleFor(x => x.Points).PrecisionScale(5, 1, false).GreaterThanOrEqualTo(0).When(x => x.Points.HasValue);
    }
}

public sealed class TransitionWorkItemStatusRequestValidator : AbstractValidator<TransitionWorkItemStatusRequest>
{
    public TransitionWorkItemStatusRequestValidator()
    {
        RuleFor(x => x.StatusId).NotEqual(Guid.Empty);
    }
}

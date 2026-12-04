using EnsyInc.Loom.Api.Models;

using FluentValidation;

namespace EnsyInc.Loom.Api.Validators;

public sealed class SetWorkItemFieldValueRequestValidator : AbstractValidator<SetWorkItemFieldValueRequest>
{
    public SetWorkItemFieldValueRequestValidator()
    {
        RuleFor(x => x.ValueNumber).PrecisionScale(18, 6, false).When(x => x.ValueNumber.HasValue);
        RuleFor(x => x).Must(HasExactlyOneValueSet).WithMessage("Exactly one value must be set.").WithName("Value");
    }

    private static bool HasExactlyOneValueSet(SetWorkItemFieldValueRequest value)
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

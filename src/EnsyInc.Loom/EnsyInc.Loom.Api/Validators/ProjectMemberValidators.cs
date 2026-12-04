using EnsyInc.Loom.Api.Models;

using FluentValidation;

namespace EnsyInc.Loom.Api.Validators;

public sealed class SetProjectMemberRequestValidator : AbstractValidator<SetProjectMemberRequest>
{
    public SetProjectMemberRequestValidator()
    {
        RuleFor(x => x.Role).IsInEnum();
    }
}
